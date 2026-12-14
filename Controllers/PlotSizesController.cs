using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Plot Master ▸ Import sizes: fills the cent and sq.ft of many plots from an Excel or CSV file. Nothing is saved before the user has seen the preview. Plots are never added.</summary>
[Authorize(Roles = Roles.Finance)]
public class PlotSizesController : LayoutController
{
    private const decimal SqFtPerCent = 435.6m;
    private const decimal MaxCent = 1000000m;   // as on the plot form
    private const long MaxBytes = 5 * 1024 * 1024;
    public PlotSizesController(AppDbContext db) : base(db) { }

    [HttpGet]
    public IActionResult Index() => View(new PlotSizesVm());

    /// <summary>The plots of the layout with their present cent, to fill in and upload.</summary>
    [HttpGet]
    public async Task<IActionResult> Template()
    {
        var plots = await Plots();
        var blocks = plots.Any(p => !string.IsNullOrWhiteSpace(p.Block));
        object Number(string s) => Regex.IsMatch(s, @"^[1-9]\d{0,8}$") ? int.Parse(s) : s;
        var rows = plots.Select(p => blocks ? new[] { Number(p.Label), p.Block, (object)p.Cent } : new[] { Number(p.Label), (object)p.Cent })
            .Prepend(blocks ? new object[] { "Plot No.", "Block", "Cent" } : new object[] { "Plot No.", "Cent" });
        return File(Sheet.Write("Plots", rows), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "plot-sizes.xlsx");
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(6 * 1024 * 1024)]
    public async Task<IActionResult> Preview(IFormFile file)
    {
        IActionResult Refuse(string error) { ModelState.AddModelError("", error); return View("Index", new PlotSizesVm()); }
        if (file == null || file.Length == 0) return Refuse("Choose the Excel or CSV file first.");
        if (file.Length > MaxBytes) return Refuse("The file is too large (max 5 MB).");
        using var copy = new MemoryStream();
        await file.CopyToAsync(copy);
        var (sheets, error) = Sheet.Read(copy.ToArray());
        if (error != null) return Refuse(error);

        foreach (var sheet in sheets)
            if (Columns(sheet) is { } columns) return View("Index", await Check(sheet, columns));
        return Refuse("The headings were not found. The file needs a heading row with “Plot No.” and “Cent” (or “Sq.Ft.”). You can download the plot list below and fill it in.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(string rows)
    {
        List<PlotSize> sizes = null;
        try { sizes = JsonSerializer.Deserialize<List<PlotSize>>(rows ?? ""); } catch (JsonException) { }
        if (sizes == null || sizes.Count == 0) return RedirectToAction(nameof(Index));

        // Checked again: a plot may have been sold or changed since the preview.
        var plots = await Db.Plots.Where(p => p.LayoutId == LayoutId).ToDictionaryAsync(p => p.Id);
        var sales = await Sales();
        var refused = new List<string>();
        var saved = 0;
        foreach (var size in sizes.DistinctBy(s => s.PlotId))
        {
            if (!plots.TryGetValue(size.PlotId, out var plot)) continue;
            if (!(size.Cent > 0 && size.Cent <= MaxCent && size.Area > 0) || Problem(plot, sales.GetValueOrDefault(plot.Id), size.Cent, size.Area) != null) { refused.Add(plot.Label); continue; }
            plot.Cent = size.Cent; plot.AreaSqFt = size.Area;
            saved++;
        }
        try { await Db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            TempData["Error"] = "The sizes could not be saved. Please try again.";
            return RedirectToAction(nameof(Index));
        }
        TempData["Message"] = $"The size of {saved} plot{(saved == 1 ? "" : "s")} is saved.";
        if (refused.Count > 0) TempData["Error"] = "Not changed, because these plots were sold or changed in the meantime: " + string.Join(", ", refused.Take(30)) + (refused.Count > 30 ? " …" : "");
        return RedirectToAction("Index", "Plots");
    }

    // ---------------------------------------------------------------- reading

    private record ColumnSet(int Row, int Plot, int Block, int Cent, int Area);

    /// <summary>Finds the heading row in the first 30 rows.</summary>
    private static ColumnSet Columns(List<Sheet.Row> sheet)
    {
        for (var i = 0; i < Math.Min(30, sheet.Count); i++)
        {
            var heads = sheet[i].Cells.Select(c => Regex.Replace(c.ToLowerInvariant(), @"\s+", " ").Trim()).ToArray();
            int Find(Func<string, bool> f) => Array.FindIndex(heads, h => h.Length is > 0 and < 60 && f(h));
            bool Money(string h) => Regex.IsMatch(h, @"rate|price|cost|amount|value|₹|\brs\b|\bper\b|percent|%");
            bool Cent(string h) => Regex.IsMatch(h, @"\bcents?\b") && !Money(h);
            // "Area" alone is not enough: it could be cent, sq.m or sq.ft.
            bool Area(string h) => Regex.IsMatch(h, @"sq\W*(ft|feet|foot)|square (ft|feet|foot)|\bsft\b") && !Cent(h) && !Money(h);
            bool Block(string h) => Regex.IsMatch(h, @"\b(block|phase)\b");
            var plot = Find(h => Regex.IsMatch(h, @"^plots?\W*(no|nos|number|num|id)?\W*$"));
            var columns = new ColumnSet(i, plot, Find(Block), Find(Cent), Find(Area));
            if (plot >= 0 && (columns.Cent >= 0 || columns.Area >= 0)) return columns;
        }
        return null;
    }

    private async Task<PlotSizesVm> Check(List<Sheet.Row> sheet, ColumnSet columns)
    {
        var plots = await Plots();
        var sales = await Sales();
        var byNumber = plots.ToLookup(p => Key(p.Label), StringComparer.OrdinalIgnoreCase);
        var vm = new PlotSizesVm { Rows = new() };
        var seen = new Dictionary<int, int>();   // plot -> row of the file
        foreach (var row in sheet.Skip(columns.Row + 1))
        {
            string Cell(int i) => i >= 0 && i < row.Cells.Length ? row.Cells[i] : "";
            var number = Cell(columns.Plot);
            if (number == "" || number.StartsWith("total", StringComparison.OrdinalIgnoreCase)) continue;
            var block = Cell(columns.Block);
            string centText = Cell(columns.Cent), areaText = Cell(columns.Area);
            if (IsEmpty(centText) && IsEmpty(areaText)) { vm.Empty++; continue; }

            var line = new PlotSizeRow { FileRow = row.Number, Label = number, Block = block };
            vm.Rows.Add(line);
            var found = byNumber[Key(number)].Where(p => block == "" || Same(p.Block, block)).ToList();
            if (found.Count != 1)
            {
                line.Problem = found.Count > 1 ? "This number is in several blocks. Add a Block column to the file." : "There is no such plot in this layout.";
                continue;
            }
            var plot = found[0];
            line.PlotId = plot.Id; line.Label = plot.Label; line.Block = plot.Block; line.OldCent = plot.Cent; line.OldArea = plot.AreaSqFt;

            decimal? cent = Number(centText), area = Number(areaText);
            if ((!IsEmpty(centText) && !(cent > 0)) || (!IsEmpty(areaText) && !(area > 0)) || cent > MaxCent || area > MaxCent * SqFtPerCent)
            {
                line.Problem = $"“{(IsEmpty(centText) || cent > 0 && cent <= MaxCent ? areaText : centText)}” is not a correct size.";
                continue;
            }
            if (cent > 0 && area > 0 && Math.Abs(cent.Value * SqFtPerCent - area.Value) > area * 0.02m)
            {
                line.Problem = $"{Fmt.Cent(cent)} cent is {Fmt.Num(cent * SqFtPerCent)} sq.ft, but the file has {Fmt.Num(area)} sq.ft.";
                continue;
            }
            line.Cent = Math.Round(cent ?? area.Value / SqFtPerCent, 3, MidpointRounding.AwayFromZero);
            // The same cent as before: keep the saved area, it may be more exact.
            line.Area = area is { } a ? Math.Round(a, 2, MidpointRounding.AwayFromZero)
                : plot.Cent == line.Cent && plot.AreaSqFt > 0 ? plot.AreaSqFt : Math.Round(line.Cent.Value * SqFtPerCent, 2, MidpointRounding.AwayFromZero);
            if (!(line.Cent > 0) || !(line.Area > 0)) line.Problem = "The size is too small.";
            else if (!seen.TryAdd(plot.Id, row.Number))
            {
                line.Problem = $"This plot is already in row {seen[plot.Id]} of the file.";
                // Which of the two is right is not known, so neither is saved.
                var first = vm.Rows.First(r => r.PlotId == plot.Id);
                if (first.Cent != line.Cent || first.Area != line.Area) first.Problem ??= $"This plot is also in row {row.Number} with another size.";
            }
            else line.Problem = Problem(plot, sales.GetValueOrDefault(plot.Id), line.Cent.Value, line.Area.Value);
        }
        var fresh = vm.Rows.Where(r => r.Ok).ToDictionary(r => r.PlotId, r => r.Cent);
        vm.Missing = plots.Where(p => !(p.Cent > 0) && !fresh.ContainsKey(p.Id)).Select(p => p.Label).ToList();
        vm.TotalAfter = plots.Sum(p => fresh.GetValueOrDefault(p.Id, p.Cent) ?? 0);
        vm.LandCent = await Db.PropertyLayouts.Where(l => l.Id == LayoutId).Select(l => l.TotalLandArea).FirstOrDefaultAsync();
        vm.RowsJson = JsonSerializer.Serialize(vm.Rows.Where(r => r.Ok).Select(r => new PlotSize(r.PlotId, r.Cent.Value, r.Area.Value)));
        return vm;
    }

    /// <summary>Why the size of this plot must stay as it is. Null = it may be changed. Empty values may always be filled in.</summary>
    private static string Problem(Plot plot, PlotSale sale, decimal cent, decimal area)
    {
        if (sale == null || (plot.Cent == cent && plot.AreaSqFt == area)) return null;
        if (sale.Locked && ((plot.Cent > 0 && plot.Cent != cent) || (plot.AreaSqFt > 0 && plot.AreaSqFt != area))) return "Sold or registered: the size cannot be changed.";
        if (sale.CalculationType == PlotSale.CentBased && plot.Cent > 0 && plot.Cent != cent) return "Booked with a price per cent. Change the cent in Plot Master, and then check the price in Customer and Plot Mapping.";
        return null;
    }

    // ---------------------------------------------------------------- helpers

    private async Task<List<Plot>> Plots() => (await Db.Plots.AsNoTracking().Where(p => p.LayoutId == LayoutId).ToListAsync())
        .OrderBy(p => p.Block).ThenBy(p => PlanData.NaturalKey(p.Label)).ToList();

    private async Task<Dictionary<int, PlotSale>> Sales() => (await Db.PlotSales.AsNoTracking().Where(s => s.LayoutId == LayoutId && s.Status != SalesLedger.Cancelled).ToListAsync())
        .GroupBy(s => s.PlotId).ToDictionary(g => g.Key, g => g.MaxBy(s => s.Id));

    /// <summary>"Plot No. 05" and "5" are the same plot.</summary>
    private static string Key(string number)
    {
        var s = Regex.Replace(number.Trim(), @"^plot\s*(no\b|number\b)?[\s.:\-#]*", "", RegexOptions.IgnoreCase);
        return Regex.Replace(s, @"^0+(?=\d)", "");
    }

    private static bool Same(string a, string b)
    {
        static string Clean(string s) => Regex.Replace((s ?? "").Trim(), @"^(block|phase)\s*[\-:]?\s*", "", RegexOptions.IgnoreCase);
        return string.Equals(Clean(a), Clean(b), StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsEmpty(string s) => s is "" or "-" || Number(s) == 0;

    /// <summary>Also "2,178" and "5.25 cent".</summary>
    private static decimal? Number(string s)
    {
        s = Regex.Replace(s, @"\s*(cents?|sq\.?\s*(ft|feet)\.?|sft)\s*$", "", RegexOptions.IgnoreCase);
        return decimal.TryParse(s, NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowThousands | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite, CultureInfo.InvariantCulture, out var d) ? d : null;
    }
}
