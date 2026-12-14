using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Xml;
using System.Xml.Linq;

namespace HSquare.Web.Data;

/// <summary>Reads the cells of an Excel (.xlsx) or CSV file as text, and writes a plain .xlsx. An .xlsx file is a zip with XML files, so no library is needed.</summary>
public static class Sheet
{
    public const int MaxRows = 20000, MaxColumns = 200;
    private const long MaxPartBytes = 100L * 1024 * 1024;   // unpacked; a small zip can hold a huge file

    public record Row(int Number, string[] Cells);

    /// <summary>All sheets of the file, or an error for the user. Hidden sheets are included.</summary>
    public static (List<List<Row>> Sheets, string Error) Read(byte[] file)
    {
        if (file.Length > 4 && file[0] == 0xD0 && file[1] == 0xCF) return (null, "This is an old or password-protected Excel file. Open it in Excel, remove the password if it has one, choose Save As → Excel Workbook (.xlsx) and upload that file.");
        try
        {
            if (file.Length > 4 && file[0] == 'P' && file[1] == 'K') return (ReadXlsx(file), null);
            if (file.Contains((byte)0)) return (null, "This file cannot be read. Upload an Excel (.xlsx) or CSV file.");
            return (new() { ReadCsv(file) }, null);
        }
        catch (Exception e) when (e is InvalidDataException or XmlException or FormatException or OverflowException or NotSupportedException)
        {
            return (null, "This file cannot be read. Open it in Excel, choose Save As → Excel Workbook (.xlsx) and upload that file.");
        }
    }

    // ---------------------------------------------------------------- xlsx

    private static List<List<Row>> ReadXlsx(byte[] file)
    {
        using var zip = new ZipArchive(new MemoryStream(file), ZipArchiveMode.Read);
        var shared = zip.GetEntry("xl/sharedStrings.xml") is { } s ? Load(s).Root.Elements().Select(Text).ToList() : new();
        var book = zip.GetEntry("xl/workbook.xml") ?? throw new InvalidDataException();
        var targets = Load(zip.GetEntry("xl/_rels/workbook.xml.rels") ?? throw new InvalidDataException()).Root.Elements()
            .ToDictionary(r => (string)r.Attribute("Id") ?? "", r => ((string)r.Attribute("Target") ?? "").TrimStart('/'));
        var sheets = new List<List<Row>>();
        foreach (var sheet in Load(book).Descendants().Where(e => e.Name.LocalName == "sheet"))
        {
            var rel = sheet.Attributes().FirstOrDefault(a => a.Name.LocalName == "id" && a.Name.NamespaceName != "")?.Value ?? "";
            if (!targets.TryGetValue(rel, out var path)) continue;
            var entry = zip.GetEntry(path.StartsWith("xl/") ? path : "xl/" + path);
            if (entry != null) sheets.Add(ReadSheet(Load(entry), shared));
        }
        return sheets;
    }

    private static List<Row> ReadSheet(XDocument doc, List<string> shared)
    {
        var rows = new List<Row>();
        var number = 0;
        foreach (var row in doc.Descendants().Where(e => e.Name.LocalName == "row"))
        {
            number = (int?)row.Attribute("r") ?? number + 1;
            var cells = new List<string>();
            foreach (var c in row.Elements().Where(e => e.Name.LocalName == "c"))
            {
                var column = Column((string)c.Attribute("r")) ?? cells.Count;
                if (column >= MaxColumns) break;
                while (cells.Count <= column) cells.Add("");
                var v = c.Elements().FirstOrDefault(e => e.Name.LocalName == "v")?.Value ?? "";
                cells[column] = ((string)c.Attribute("t") switch
                {
                    "s" => int.TryParse(v, out var i) && i >= 0 && i < shared.Count ? shared[i] : "",
                    "inlineStr" => c.Elements().Where(e => e.Name.LocalName == "is").Select(Text).FirstOrDefault() ?? "",
                    null or "n" => double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var d) ? d.ToString("0.########", CultureInfo.InvariantCulture) : v,   // 5.2 is stored as 5.2000000000000002
                    _ => v
                }).Trim();
            }
            if (cells.Any(x => x != "")) rows.Add(new Row(number, cells.ToArray()));
            if (rows.Count >= MaxRows) break;
        }
        return rows;
    }

    /// <summary>Text of a string item. Phonetic hints (rPh) are not part of it.</summary>
    private static string Text(XElement item) =>
        string.Concat(item.Descendants().Where(t => t.Name.LocalName == "t" && t.Parent.Name.LocalName != "rPh").Select(t => t.Value));

    /// <summary>"B7" = 1.</summary>
    private static int? Column(string cell)
    {
        var n = 0;
        foreach (var ch in cell ?? "")
        {
            if (ch is < 'A' or > 'Z') break;
            n = n * 26 + ch - 'A' + 1;
            if (n > 20000) break;
        }
        return n == 0 ? null : n - 1;
    }

    private static XDocument Load(ZipArchiveEntry entry)
    {
        if (entry.Length > MaxPartBytes) throw new InvalidDataException();
        using var stream = entry.Open();
        using var reader = XmlReader.Create(stream, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = MaxPartBytes });
        return XDocument.Load(reader);
    }

    // ---------------------------------------------------------------- csv

    private static List<Row> ReadCsv(byte[] file)
    {
        using var reader = new StreamReader(new MemoryStream(file), Encoding.UTF8, true);
        var text = reader.ReadToEnd();
        var first = text.Split('\n')[0];
        var separator = new[] { ',', ';', '\t' }.MaxBy(c => first.Count(x => x == c));
        var rows = new List<Row>();
        var cells = new List<string>();
        var cell = new StringBuilder();
        var quoted = false;
        void EndRow()
        {
            cells.Add(cell.ToString().Trim()); cell.Clear();
            rows.Add(new Row(rows.Count + 1, cells.Take(MaxColumns).ToArray())); cells.Clear();
        }
        for (var i = 0; i < text.Length && rows.Count < MaxRows; i++)
        {
            var c = text[i];
            if (quoted)
            {
                if (c != '"') cell.Append(c);
                else if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                else quoted = false;
            }
            else if (c == '"') quoted = true;
            else if (c == separator) { cells.Add(cell.ToString().Trim()); cell.Clear(); }
            else if (c == '\n') EndRow();
            else cell.Append(c);
        }
        if (cell.Length > 0 || cells.Count > 0) EndRow();
        return rows.Where(r => r.Cells.Any(x => x != "")).ToList();
    }

    // ---------------------------------------------------------------- write

    /// <summary>One sheet. Cells are string, a number or null.</summary>
    public static byte[] Write(string name, IEnumerable<object[]> rows)
    {
        XNamespace m = "http://schemas.openxmlformats.org/spreadsheetml/2006/main", r = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
        XNamespace types = "http://schemas.openxmlformats.org/package/2006/content-types", rels = "http://schemas.openxmlformats.org/package/2006/relationships";
        XElement Cell(object v) => v switch
        {
            null => new XElement(m + "c"),
            string s => new XElement(m + "c", new XAttribute("t", "inlineStr"), new XElement(m + "is", new XElement(m + "t", new XAttribute(XNamespace.Xml + "space", "preserve"), s))),
            _ => new XElement(m + "c", new XElement(m + "v", Convert.ToString(v, CultureInfo.InvariantCulture)))
        };
        using var stream = new MemoryStream();
        using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
        {
            void Part(string path, XElement root) { using var s = zip.CreateEntry(path).Open(); new XDocument(new XDeclaration("1.0", "UTF-8", "yes"), root).Save(s); }
            Part("[Content_Types].xml", new XElement(types + "Types",
                new XElement(types + "Default", new XAttribute("Extension", "rels"), new XAttribute("ContentType", "application/vnd.openxmlformats-package.relationships+xml")),
                new XElement(types + "Override", new XAttribute("PartName", "/xl/workbook.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml")),
                new XElement(types + "Override", new XAttribute("PartName", "/xl/worksheets/sheet1.xml"), new XAttribute("ContentType", "application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml"))));
            Part("_rels/.rels", new XElement(rels + "Relationships", new XElement(rels + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", r.NamespaceName + "/officeDocument"), new XAttribute("Target", "xl/workbook.xml"))));
            Part("xl/workbook.xml", new XElement(m + "workbook", new XAttribute(XNamespace.Xmlns + "r", r.NamespaceName),
                new XElement(m + "sheets", new XElement(m + "sheet", new XAttribute("name", name), new XAttribute("sheetId", 1), new XAttribute(r + "id", "rId1")))));
            Part("xl/_rels/workbook.xml.rels", new XElement(rels + "Relationships", new XElement(rels + "Relationship", new XAttribute("Id", "rId1"), new XAttribute("Type", r.NamespaceName + "/worksheet"), new XAttribute("Target", "worksheets/sheet1.xml"))));
            Part("xl/worksheets/sheet1.xml", new XElement(m + "worksheet", new XElement(m + "sheetData", rows.Select(row => new XElement(m + "row", row.Select(Cell))))));
        }
        return stream.ToArray();
    }
}
