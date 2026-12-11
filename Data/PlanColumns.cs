using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>Adds the layout-plan columns to databases created before the plan feature (idempotent, both providers).</summary>
public static class PlanColumns
{
    private static readonly (string Table, string Column, string SqlServer, string MySql)[] Columns =
    {
        ("PropertyLayout", "PlanImagePath",    "NVARCHAR(300) NULL", "varchar(300) NULL"),
        ("PropertyLayout", "PlanOriginalPath", "NVARCHAR(300) NULL", "varchar(300) NULL"),
        ("PropertyLayout", "PlanWidth",        "INT NULL",           "int NULL"),
        ("PropertyLayout", "PlanHeight",       "INT NULL",           "int NULL"),
        ("PropertyLayout", "PlanZones",        "NVARCHAR(MAX) NULL", "longtext NULL"),
        ("PropertyLayout", "PlanUpdatedOn",    "DATETIME2 NULL",     "datetime(6) NULL"),
        ("Plot",           "PlanShape",        "NVARCHAR(MAX) NULL", "longtext NULL"),
    };

    public static void EnsureSqlServer(AppDbContext db)
    {
        foreach (var c in Columns)
            db.Database.ExecuteSqlRaw($"IF COL_LENGTH('dbo.{c.Table}','{c.Column}') IS NULL ALTER TABLE dbo.{c.Table} ADD {c.Column} {c.SqlServer};");
    }

    public static void EnsureMySql(AppDbContext db)
    {
        foreach (var c in Columns)
        {
            var exists = db.Database.SqlQueryRaw<int>(
                "SELECT COUNT(*) AS Value FROM information_schema.COLUMNS WHERE TABLE_SCHEMA = DATABASE() AND LOWER(TABLE_NAME) = LOWER({0}) AND COLUMN_NAME = {1}",
                c.Table, c.Column).AsEnumerable().First() > 0;
            if (!exists) db.Database.ExecuteSqlRaw($"ALTER TABLE `{c.Table}` ADD COLUMN `{c.Column}` {c.MySql}");
        }
    }
}
