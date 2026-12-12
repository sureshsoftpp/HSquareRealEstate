using System.Globalization;
using System.Text;
using System.Text.Json;
using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>
/// Layout plan: upload the plan (image, or PDF rendered to PNG in the browser), mark each plot's outline on it
/// (Plan Mapper) and serve the plan image. Files are kept in App_Data and only served through Image / Original.
/// </summary>
public class LayoutPlanController : Controller
{
    private const long MaxImageBytes = 40L * 1024 * 1024;
    private const long MaxOriginalBytes = 60L * 1024 * 1024;
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;

    public LayoutPlanController(AppDbContext db, IWebHostEnvironment env) { _db = db; _env = env; }

    private int? SessionLayoutId => int.TryParse(HttpContext.Session.GetString("LayoutId"), out var id) ? id : null;
    private string PlanRoot => Path.Combine(_env.ContentRootPath, "App_Data");

    // ---------------------------------------------------------------- upload

    [Authorize(Roles = Roles.Admin), HttpGet]
    public async Task<IActionResult> Upload(int? id)
    {
        var layout = await _db.PropertyLayouts.AsNoTracking().FirstOrDefaultAsync(l => l.Id == (id ?? SessionLayoutId));
        if (layout == null) return RedirectToAction("Select", "Layouts");
        ViewBag.MappedCount = await _db.Plots.CountAsync(p => p.LayoutId == layout.Id && p.PlanShape != null);
        return View(layout);
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(110_000_000), RequestFormLimits(MultipartBodyLengthLimit = 110_000_000)]
    public async Task<IActionResult> Upload(int id, IFormFile image, IFormFile original, int width, int height, bool clearShapes)
    {
        var layout = await _db.PropertyLayouts.FirstOrDefaultAsync(l => l.Id == id);
        if (layout == null) return NotFound(new { error = "Layout not found." });
        if (image == null || image.Length == 0) return BadRequest(new { error = "Choose a plan file." });
        if (image.Length > MaxImageBytes) return BadRequest(new { error = "The plan image is too large (max 40 MB)." });
        if (width < 50 || height < 50 || width > 12000 || height > 12000) return BadRequest(new { error = "Could not read the plan size." });

        var imageExt = await DetectImage(image);
        if (imageExt == null) return BadRequest(new { error = "Only PDF, PNG, JPG or WEBP plans can be uploaded." });
        string originalExt = null;
        if (original != null && original.Length > 0)
        {
            if (original.Length > MaxOriginalBytes) return BadRequest(new { error = "The original file is too large (max 60 MB)." });
            originalExt = await IsPdf(original) ? ".pdf" : await DetectImage(original);
            if (originalExt == null) return BadRequest(new { error = "Only PDF, PNG, JPG or WEBP plans can be uploaded." });
        }

        var dir = Path.Combine(PlanRoot, "plans", layout.Id.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(dir);
        var stamp = Guid.NewGuid().ToString("N");
        var imageRel = $"plans/{layout.Id.ToString(CultureInfo.InvariantCulture)}/plan-{stamp}{imageExt}";
        await using (var fs = System.IO.File.Create(Path.Combine(PlanRoot, imageRel))) await image.CopyToAsync(fs);
        string originalRel = null;
        if (originalExt != null)
        {
            originalRel = $"plans/{layout.Id.ToString(CultureInfo.InvariantCulture)}/original-{stamp}{originalExt}";
            await using var fs = System.IO.File.Create(Path.Combine(PlanRoot, originalRel));
            await original.CopyToAsync(fs);
        }

        var oldFiles = new[] { layout.PlanImagePath, layout.PlanOriginalPath };
        layout.PlanImagePath = imageRel;
        layout.PlanOriginalPath = originalRel;
        layout.PlanWidth = width;
        layout.PlanHeight = height;
        layout.PlanUpdatedOn = DateTime.Now;
        if (clearShapes)
        {
            layout.PlanZones = null;
            await _db.Plots.Where(p => p.LayoutId == layout.Id && p.PlanShape != null).ExecuteUpdateAsync(s => s.SetProperty(p => p.PlanShape, (string)null));
        }
        await _db.SaveChangesAsync();
        foreach (var f in oldFiles) DeleteFile(f);

        TempData["Message"] = "Layout plan uploaded. Now mark the plots on it.";
        return Json(new { ok = true, redirect = Url.Action(nameof(Map), new { id = layout.Id }) });
    }

    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Remove(int id)
    {
        var layout = await _db.PropertyLayouts.FirstOrDefaultAsync(l => l.Id == id);
        if (layout == null) return NotFound();
        var oldFiles = new[] { layout.PlanImagePath, layout.PlanOriginalPath };
        layout.PlanImagePath = layout.PlanOriginalPath = layout.PlanZones = null;
        layout.PlanWidth = layout.PlanHeight = null;
        layout.PlanUpdatedOn = DateTime.Now;
        await _db.Plots.Where(p => p.LayoutId == id && p.PlanShape != null).ExecuteUpdateAsync(s => s.SetProperty(p => p.PlanShape, (string)null));
        await _db.SaveChangesAsync();
        foreach (var f in oldFiles) DeleteFile(f);
        TempData["Message"] = "Layout plan removed. The dashboard shows the plot grid again.";
        return RedirectToAction(nameof(Upload), new { id });
    }

    // ---------------------------------------------------------------- files

    /// <summary>The plan image: for everyone when the layout is on the public website, otherwise for signed-in users only.</summary>
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Image(int id)
    {
        if (!await CanView(id)) return NotFound();
        var path = await _db.PropertyLayouts.Where(l => l.Id == id).Select(l => l.PlanImagePath).FirstOrDefaultAsync();
        var full = SafeFullPath(path);
        if (full == null || !System.IO.File.Exists(full)) return NotFound();
        Response.Headers.CacheControl = "private, max-age=86400";
        return PhysicalFile(full, ContentType(full));
    }

    [Authorize(Roles = Roles.Finance), HttpGet]
    public async Task<IActionResult> Original(int id)
    {
        var layout = await _db.PropertyLayouts.AsNoTracking().FirstOrDefaultAsync(l => l.Id == id);
        var full = SafeFullPath(layout?.PlanOriginalPath ?? layout?.PlanImagePath);
        if (full == null || !System.IO.File.Exists(full)) return NotFound();
        return PhysicalFile(full, ContentType(full), $"{FileSafe(layout.Name)}-plan{Path.GetExtension(full)}");
    }

    // ---------------------------------------------------------------- mapper

    [Authorize(Roles = Roles.Admin), HttpGet]
    public async Task<IActionResult> Map(int? id)
    {
        var layout = await _db.PropertyLayouts.AsNoTracking().FirstOrDefaultAsync(l => l.Id == (id ?? SessionLayoutId));
        if (layout == null) return RedirectToAction("Select", "Layouts");
        if (!layout.HasPlan) return RedirectToAction(nameof(Upload), new { id = layout.Id });
        var plots = await _db.Plots.AsNoTracking().Where(p => p.LayoutId == layout.Id).ToListAsync();
        ViewBag.PlotsJson = JsonSerializer.Serialize(plots
            .OrderBy(p => PlanData.NaturalKey(p.Label))
            .Select(p => new { id = p.Id, label = p.Label, status = string.IsNullOrEmpty(p.Status) ? "Available" : p.Status, group = Lists.PlotGroup(p.Status), shape = p.PlanShape }));
        ViewBag.ImageUrl = Url.Action(nameof(Image), new { id = layout.Id, v = layout.PlanUpdatedOn?.Ticks });
        return View(layout);
    }

    public class ShapeIn { public string Label { get; set; } public double[][] Points { get; set; } }
    public class SaveIn { public List<ShapeIn> Shapes { get; set; } public List<ShapeIn> Zones { get; set; } }

    /// <summary>Saves all plot outlines and zones. Each label is linked to the plot with that Plot No. (or Plot ID); missing plots are created.</summary>
    [Authorize(Roles = Roles.Admin), HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> Save(int id, [FromBody] SaveIn input)
    {
        var layout = await _db.PropertyLayouts.FirstOrDefaultAsync(l => l.Id == id);
        if (layout == null) return NotFound(new { error = "Layout not found." });
        if (input?.Shapes == null) return BadRequest(new { error = "Nothing to save." });
        if (input.Shapes.Count > 5000 || (input.Zones?.Count ?? 0) > 500) return BadRequest(new { error = "Too many shapes." });

        var shapes = new List<(string Label, string Json)>();
        foreach (var s in input.Shapes)
        {
            var label = (s.Label ?? "").Trim();
            if (label.Length == 0) return BadRequest(new { error = "Every plot outline needs a plot number." });
            if (label.Length > 100) return BadRequest(new { error = $"Plot number '{label[..20]}…' is too long." });
            var json = PointsJson(s.Points);
            if (json == null) return BadRequest(new { error = $"The outline of plot {label} is not valid. Redraw it." });
            shapes.Add((label, json));
        }
        var dup = shapes.GroupBy(s => s.Label, StringComparer.OrdinalIgnoreCase).FirstOrDefault(g => g.Count() > 1);
        if (dup != null) return BadRequest(new { error = $"Plot number {dup.Key} is used on {dup.Count()} outlines. Each plot can be marked once." });

        var zones = new List<object>();
        foreach (var z in input.Zones ?? new List<ShapeIn>())
        {
            var json = PointsJson(z.Points);
            if (json == null) continue;
            zones.Add(new { label = (z.Label ?? "").Trim() is var l && l.Length > 100 ? l[..100] : (z.Label ?? "").Trim(), points = JsonSerializer.Deserialize<double[][]>(json) });
        }

        var plots = await _db.Plots.Where(p => p.LayoutId == id).ToListAsync();
        var byNo = plots.Where(p => !string.IsNullOrWhiteSpace(p.PlotNo)).GroupBy(p => p.PlotNo.Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var byCode = plots.GroupBy(p => p.PlotCode.Trim(), StringComparer.OrdinalIgnoreCase).ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        var assigned = new Dictionary<Plot, string>();
        var created = 0;
        foreach (var (label, json) in shapes)
        {
            if (!byNo.TryGetValue(label, out var plot) && !byCode.TryGetValue(label, out plot))
            {
                plot = new Plot { LayoutId = id, PlotCode = label, PlotNo = label, Status = "Available", AreaSqFt = 0 };
                _db.Plots.Add(plot);
                byCode[label] = plot;
                created++;
            }
            if (assigned.ContainsKey(plot)) return BadRequest(new { error = $"Plot number {label} points to a plot that is already marked." });
            assigned[plot] = json;
        }
        foreach (var p in plots) p.PlanShape = assigned.TryGetValue(p, out var j) ? j : null;
        foreach (var kv in assigned.Where(kv => kv.Key.Id == 0)) kv.Key.PlanShape = kv.Value;

        layout.PlanZones = JsonSerializer.Serialize(zones);
        layout.PlanUpdatedOn = DateTime.Now;
        await _db.SaveChangesAsync();
        return Json(new { ok = true, mapped = assigned.Count, created, zones = zones.Count });
    }

    // ---------------------------------------------------------------- helpers

    private async Task<bool> CanView(int layoutId)
    {
        if (User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Accountant)) return true;
        if (User.IsInRole(Roles.Broker)) return await _db.PropertyLayouts.AnyAsync(l => l.Id == layoutId && l.IsActive);   // brokers work across all active layouts
        return await SiteData.Visible(_db).AnyAsync(l => l.Id == layoutId);
    }

    /// <summary>Validated outline as compact JSON with fractions rounded to 5 decimals, or null when invalid.</summary>
    private static string PointsJson(double[][] points)
    {
        if (points == null || points.Length < 3 || points.Length > 400) return null;
        var sb = new StringBuilder("[");
        for (var i = 0; i < points.Length; i++)
        {
            var p = points[i];
            if (p == null || p.Length != 2 || !double.IsFinite(p[0]) || !double.IsFinite(p[1]) || p[0] < -0.05 || p[0] > 1.05 || p[1] < -0.05 || p[1] > 1.05) return null;
            if (i > 0) sb.Append(',');
            sb.Append('[').Append(Math.Round(Math.Clamp(p[0], 0, 1), 5).ToString(CultureInfo.InvariantCulture))
              .Append(',').Append(Math.Round(Math.Clamp(p[1], 0, 1), 5).ToString(CultureInfo.InvariantCulture)).Append(']');
        }
        return sb.Append(']').ToString();
    }

    private static async Task<byte[]> Head(IFormFile f, int n)
    {
        var buf = new byte[n];
        await using var s = f.OpenReadStream();
        var read = await s.ReadAsync(buf.AsMemory(0, n));
        return read == n ? buf : buf[..read];
    }

    private static async Task<string> DetectImage(IFormFile f)
    {
        var h = await Head(f, 12);
        if (h.Length >= 8 && h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return ".png";
        if (h.Length >= 3 && h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return ".jpg";
        if (h.Length >= 12 && Encoding.ASCII.GetString(h, 0, 4) == "RIFF" && Encoding.ASCII.GetString(h, 8, 4) == "WEBP") return ".webp";
        return null;
    }

    private static async Task<bool> IsPdf(IFormFile f) => Encoding.ASCII.GetString(await Head(f, 5)) == "%PDF-";

    private string SafeFullPath(string rel)
    {
        if (string.IsNullOrEmpty(rel)) return null;
        var root = Path.GetFullPath(Path.Combine(PlanRoot, "plans")) + Path.DirectorySeparatorChar;
        var full = Path.GetFullPath(Path.Combine(PlanRoot, rel));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    private void DeleteFile(string rel)
    {
        var full = SafeFullPath(rel);
        try { if (full != null && System.IO.File.Exists(full)) System.IO.File.Delete(full); } catch (IOException) { /* in use: leave it */ }
    }

    private static string ContentType(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".png" => "image/png", ".jpg" => "image/jpeg", ".webp" => "image/webp", ".pdf" => "application/pdf", _ => "application/octet-stream"
    };

    private static string FileSafe(string s) => string.Concat((s ?? "layout").Select(c => char.IsLetterOrDigit(c) ? c : '-')).Trim('-');
}
