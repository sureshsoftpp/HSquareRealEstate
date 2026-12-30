using System.Data;
using System.Data.Common;
using System.Globalization;
using System.IO.Compression;
using System.Text;
using HSquare.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>
/// One zip with the whole database and every uploaded file (App_Data):
///  - MySQL / MariaDB: database.sql, written here, so mysqldump is not needed on the server;
///  - SQL Server: database.bak, made by BACKUP DATABASE (the SQL Server service must be on this computer);
///  - App_Data/...: agreement files, land documents and layout plans;
///  - HOW TO RESTORE.txt.
/// Passwords of appsettings.json are not included.
/// </summary>
public class BackupService
{
    private const string LastFile = "last-backup.txt";
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    public BackupService(AppDbContext db, IWebHostEnvironment env) { _db = db; _env = env; }

    private string Root => UploadedFiles.Root(_env);

    /// <summary>The uploaded files, as paths below App_Data with "/".</summary>
    public List<(string Path, long Size)> Files() => !Directory.Exists(Root) ? new() : new DirectoryInfo(Root).EnumerateFiles("*", SearchOption.AllDirectories)
        .Select(f => (Path.GetRelativePath(Root, f.FullName).Replace('\\', '/'), f.Length)).Where(f => f.Item1 != LastFile).OrderBy(f => f.Item1).ToList();

    /// <summary>Files known to the database that are not in App_Data any more.</summary>
    public async Task<List<string>> MissingAsync()
    {
        var known = await _db.MappingFiles.AsNoTracking().Select(f => new { Name = "Agreement " + f.FileName + " (" + f.Mapping.Customer.Name + ")", Path = f.StoredPath }).ToListAsync();
        known.AddRange(await _db.LandFiles.AsNoTracking().Select(f => new { Name = "Land document " + f.FileName + " (" + f.Layout.Name + ")", Path = f.StoredPath }).ToListAsync());
        foreach (var l in await _db.PropertyLayouts.AsNoTracking().Select(l => new { l.Name, l.PlanImagePath, l.PlanOriginalPath }).ToListAsync())
        {
            known.Add(new { Name = "Layout plan of " + l.Name, Path = l.PlanImagePath });
            known.Add(new { Name = "Layout plan of " + l.Name, Path = l.PlanOriginalPath });
        }
        return known.Where(k => !string.IsNullOrEmpty(k.Path) && !File.Exists(Path.Combine(Root, k.Path))).Select(k => k.Name).Distinct().ToList();
    }

    /// <summary>When and by whom the last backup was made, or null.</summary>
    public (DateTime When, string By)? Last()
    {
        try
        {
            var parts = File.ReadAllText(Path.Combine(Root, LastFile)).Split('|', 2);
            return DateTime.TryParseExact(parts[0], "s", CultureInfo.InvariantCulture, DateTimeStyles.None, out var when) ? (when, parts.Length > 1 ? parts[1] : "") : null;
        }
        catch (IOException) { return null; }
    }

    /// <summary>Makes the zip in a temporary file that disappears when the returned stream is closed.</summary>
    public async Task<Stream> CreateAsync(string userName, CancellationToken ct)
    {
        var missing = await MissingAsync();
        var files = Files();
        var stream = new FileStream(Path.Combine(Path.GetTempPath(), $"hsquare-{Guid.NewGuid():N}.zip"), FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None, 81920, FileOptions.DeleteOnClose | FileOptions.Asynchronous);
        try
        {
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
            {
                var mySql = _db.Database.IsMySql();
                var contents = mySql ? await MySqlAsync(zip, ct) : await SqlServerAsync(zip, ct);
                foreach (var f in files)
                {
                    await using var from = new FileStream(Path.Combine(Root, f.Path), FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                    await using var to = zip.CreateEntry("App_Data/" + f.Path, CompressionLevel.Fastest).Open();
                    await from.CopyToAsync(to, ct);
                }
                await using var text = new StreamWriter(zip.CreateEntry("HOW TO RESTORE.txt").Open(), new UTF8Encoding(true));
                await text.WriteAsync(Instructions(mySql, contents, files.Count, missing).ReplaceLineEndings("\r\n"));
            }
            await stream.FlushAsync(ct);
            stream.Position = 0;
        }
        catch { await stream.DisposeAsync(); throw; }

        try { Directory.CreateDirectory(Root); await File.WriteAllTextAsync(Path.Combine(Root, LastFile), DateTime.Now.ToString("s", CultureInfo.InvariantCulture) + "|" + userName, ct); }
        catch (IOException) { /* only the "last backup" note */ }
        return stream;
    }

    // ---------------------------------------------------------------- SQL Server

    private async Task<string> SqlServerAsync(ZipArchive zip, CancellationToken ct)
    {
        var name = _db.Database.GetDbConnection().Database;
        var file = Path.Combine(Path.GetTempPath(), $"hsquare-{Guid.NewGuid():N}.bak");
        try
        {
            _db.Database.SetCommandTimeout(600);
            await _db.Database.ExecuteSqlRawAsync("DECLARE @n sysname = {0}, @f nvarchar(400) = {1}; BACKUP DATABASE @n TO DISK = @f WITH COPY_ONLY, INIT, CHECKSUM", new object[] { name, file }, ct);
            await using var from = File.OpenRead(file);
            await using var to = zip.CreateEntry("database.bak", CompressionLevel.Fastest).Open();
            await from.CopyToAsync(to, ct);
        }
        finally { try { File.Delete(file); } catch (Exception e) when (e is IOException or UnauthorizedAccessException) { } }
        return $"Database: {name} (SQL Server)\n";
    }

    // ---------------------------------------------------------------- MySQL / MariaDB

    private async Task<string> MySqlAsync(ZipArchive zip, CancellationToken ct)
    {
        await _db.Database.OpenConnectionAsync(ct);
        try
        {
            var con = _db.Database.GetDbConnection();
            // One transaction, so that all tables are from the same moment even if somebody is saving now.
            await using var tx = await con.BeginTransactionAsync(IsolationLevel.RepeatableRead, ct);
            var tables = await ListAsync(con, tx, "SHOW FULL TABLES WHERE Table_type = 'BASE TABLE'", 0, ct);
            var summary = new StringBuilder($"Database: {con.Database} (MySQL / MariaDB)\n");

            await using var w = new StreamWriter(zip.CreateEntry("database.sql").Open(), new UTF8Encoding(false), 65536);
            await w.WriteAsync("-- H Square backup. Import into a new, empty database (see HOW TO RESTORE.txt).\nSET NAMES utf8mb4;\nSET @old_mode = @@SESSION.sql_mode, @old_fk = @@SESSION.foreign_key_checks, @old_unique = @@SESSION.unique_checks;\nSET SESSION sql_mode = 'NO_AUTO_VALUE_ON_ZERO', foreign_key_checks = 0, unique_checks = 0;\n");
            foreach (var table in tables)
            {
                var create = (await ListAsync(con, tx, $"SHOW CREATE TABLE {Name(table)}", 1, ct))[0];
                await w.WriteAsync($"\nDROP TABLE IF EXISTS {Name(table)};\n{create};\n");
                summary.Append($"  {table}: {await RowsAsync(con, tx, table, w, ct)} records\n");
            }
            await w.WriteAsync("\nSET SESSION sql_mode = @old_mode, foreign_key_checks = @old_fk, unique_checks = @old_unique;\n-- End of backup\n");
            await tx.CommitAsync(ct);
            return summary.ToString();
        }
        finally { await _db.Database.CloseConnectionAsync(); }
    }

    private static string Name(string identifier) => "`" + identifier.Replace("`", "``") + "`";

    private static DbCommand Command(DbConnection con, DbTransaction tx, string sql)
    {
        var c = con.CreateCommand();
        c.Transaction = tx; c.CommandText = sql; c.CommandTimeout = 600;
        return c;
    }

    private static async Task<List<string>> ListAsync(DbConnection con, DbTransaction tx, string sql, int column, CancellationToken ct)
    {
        await using var c = Command(con, tx, sql);
        await using var r = await c.ExecuteReaderAsync(ct);
        var list = new List<string>();
        while (await r.ReadAsync(ct)) list.Add(r.GetString(column));
        return list;
    }

    private static async Task<int> RowsAsync(DbConnection con, DbTransaction tx, string table, TextWriter w, CancellationToken ct)
    {
        await using var c = Command(con, tx, $"SELECT * FROM {Name(table)}");
        await using var r = await c.ExecuteReaderAsync(ct);
        var insert = $"INSERT INTO {Name(table)} ({string.Join(", ", Enumerable.Range(0, r.FieldCount).Select(i => Name(r.GetName(i))))}) VALUES\n";
        var rows = 0;
        var size = 0;    // characters in the current INSERT; kept well below the smallest usual max_allowed_packet (1 MB)
        while (await r.ReadAsync(ct))
        {
            var row = "(" + string.Join(", ", Enumerable.Range(0, r.FieldCount).Select(i => Literal(r.GetValue(i)))) + ")";
            await w.WriteAsync(size == 0 ? insert : ",\n");
            await w.WriteAsync(row);
            size += row.Length;
            rows++;
            if (size > 100_000) { await w.WriteAsync(";\n"); size = 0; }
        }
        if (size > 0) await w.WriteAsync(";\n");
        return rows;
    }

    private static string Literal(object v) => v switch
    {
        null or DBNull => "NULL",
        bool b => b ? "1" : "0",
        DateTime d => "'" + d.ToString("yyyy-MM-dd HH:mm:ss.ffffff", CultureInfo.InvariantCulture) + "'",
        TimeSpan t => "'" + (t < TimeSpan.Zero ? "-" : "") + ((int)Math.Abs(t.TotalHours)).ToString("00", CultureInfo.InvariantCulture) + t.ToString(@"\:mm\:ss\.ffffff", CultureInfo.InvariantCulture) + "'",
        byte[] x => x.Length == 0 ? "''" : "0x" + Convert.ToHexString(x),
        float or double or decimal or sbyte or byte or short or ushort or int or uint or long or ulong => ((IFormattable)v).ToString(v is float or double ? "R" : null, CultureInfo.InvariantCulture),
        string or Guid or char => Quote(v.ToString()),
        _ => throw new NotSupportedException($"The backup cannot write a value of type {v.GetType().Name}.")   // never a silently wrong backup
    };

    private static string Quote(string s)
    {
        var b = new StringBuilder(s.Length + 2).Append('\'');
        foreach (var ch in s)
            switch (ch)
            {
                case '\\': b.Append("\\\\"); break;
                case '\'': b.Append("\\'"); break;
                case '\0': b.Append("\\0"); break;
                case '\n': b.Append("\\n"); break;
                case '\r': b.Append("\\r"); break;
                case '\x1a': b.Append("\\Z"); break;
                default: b.Append(ch); break;
            }
        return b.Append('\'').ToString();
    }

    // ---------------------------------------------------------------- instructions

    private static string Instructions(bool mySql, string contents, int files, List<string> missing) => $@"H SQUARE BACKUP
Made on {Fmt.Date(DateTime.Now)} {DateTime.Now:HH:mm}

This backup has customer details and agreements. Keep it private.

CONTENTS
{contents}Uploaded files: {files}
{(missing.Count == 0 ? "" : "These files were already missing when the backup was made:\n  " + string.Join("\n  ", missing) + "\n")}
HOW TO RESTORE
The steps use a new database, so nothing that you have now is deleted.
1. Stop the application and extract this zip file.
{(mySql
? @"2. Open MySQL Workbench and connect. Choose Server > Data Import.
3. Choose ""Import from Self-Contained File"" and select database.sql.
4. At ""Default Target Schema"" click New... and type hsquare_restored. Then click Start Import.
5. In appsettings.json, in the MySql connection string, change the database name to hsquare_restored."
: @"2. Open SQL Server Management Studio and connect. Right-click Databases > Restore Database.
3. Choose Device and select database.bak.
4. At Destination, Database, type HSquareRestored. Then click OK.
5. In appsettings.json, in the SqlServer connection string, change the database name to HSquareRestored.")}
6. Copy the App_Data folder of this backup into the application folder (where appsettings.json is).
   Let Windows replace the files with the same name.
7. Start the application and check your customers and agreements.

The user names and passwords are those of the day of the backup.
";
}
