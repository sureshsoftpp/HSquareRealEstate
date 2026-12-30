using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace HSquare.Web.Controllers;

/// <summary>Layout Master (Admin only). Parent of Plot Master and every other layout-owned record. Also keeps the land details and land documents.</summary>
[Authorize(Roles = Roles.Admin)]
public class PropertyController : CrudController<PropertyLayout>
{
    private const string FileFolder = "land";
    private const long MaxFileBytes = 20L * 1024 * 1024;
    private const long MaxRequestBytes = 110_000_000;   // the page stops at 100 MB of files
    private const string FileField = "landFiles";
    private readonly IWebHostEnvironment _env;

    public PropertyController(AppDbContext db, IWebHostEnvironment env) : base(db) { _env = env; }

    protected override IQueryable<PropertyLayout> Query() => Set.AsNoTracking().Include(x => x.Plots).OrderBy(x => x.Name);

    // The form can carry land documents.
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public override Task<IActionResult> Create(PropertyLayout model) => base.Create(model);

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public override Task<IActionResult> Edit(int id, PropertyLayout model) => base.Edit(id, model);

    /// <summary>Preview on the form: what the pasted link, coordinates or address points to.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> MapPreview(string text)
    {
        var (place, error) = await GoogleMap.ResolveAsync(text?.Length > 4000 ? text[..4000] : text);
        return Json(new { place, error, embed = place == null ? null : GoogleMap.EmbedUrl(place), open = place == null ? null : GoogleMap.OpenUrl(place) });
    }

    private List<IFormFile> Chosen => Request.HasFormContentType ? Request.Form.Files.Where(f => f.Name == FileField).ToList() : new();

    protected override async Task<bool> Validate(PropertyLayout m)
    {
        if (string.IsNullOrEmpty(m.ProjectStage)) m.ProjectStage = Lists.Ongoing;
        if (!Lists.ProjectStages.Contains(m.ProjectStage)) ModelState.AddModelError(nameof(m.ProjectStage), "Select Ongoing, Upcoming or Completed.");
        var (place, error) = await GoogleMap.ResolveAsync(m.MapInput);
        if (error != null) ModelState.AddModelError(nameof(m.MapInput), error);
        m.MapLocation = place;
        if (m.PurchaseRegDate > DateTime.Today) ModelState.AddModelError(nameof(m.PurchaseRegDate), "The registration date cannot be in the future.");
        if (await FileProblem(Chosen) is { } problem) ModelState.AddModelError(FileField, problem);
        return ModelState.IsValid;
    }

    // Plan image / zones are maintained on the Layout Plan screens, not on this form: keep them.
    protected override async Task BeforeSave(PropertyLayout m)
    {
        // New land documents are saved together with the layout.
        m.LandFiles = await StoreFiles(Chosen);
        if (m.Id == 0) return;
        var old = await Set.AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.Id);
        if (old == null) return;
        m.PlanImagePath = old.PlanImagePath; m.PlanOriginalPath = old.PlanOriginalPath; m.PlanWidth = old.PlanWidth;
        m.PlanHeight = old.PlanHeight; m.PlanZones = old.PlanZones; m.PlanUpdatedOn = old.PlanUpdatedOn;
        m.OtherCosts = old.OtherCosts; m.AgreementValue = old.AgreementValue;   // no longer on the form
    }

    protected override Task SaveFailed(PropertyLayout m) { DeleteStored(m.LandFiles ?? new List<LandFile>()); return Task.CompletedTask; }

    protected override async Task LoadLookups(PropertyLayout m)
    {
        ViewBag.LandFiles = m.Id == 0 ? new List<LandFile>() : await Db.LandFiles.AsNoTracking().Where(f => f.LayoutId == m.Id).OrderBy(f => f.Id).ToListAsync();
        // A browser never keeps chosen files when the page comes back with an error.
        if (Request.Method == "POST" && Chosen.Count > 0 && ModelState[FileField]?.Errors.Count is null or 0) ModelState.AddModelError(FileField, "Choose the land documents again before saving.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public override async Task<IActionResult> Delete(int id)
    {
        if (await Db.Plots.AnyAsync(p => p.LayoutId == id))
        {
            TempData["Error"] = "This layout has plots. Delete or move its plots first, or mark the layout inactive.";
            return RedirectToAction(nameof(Index));
        }
        var files = await Db.LandFiles.Where(f => f.LayoutId == id).ToListAsync();
        Db.LandFiles.RemoveRange(files);
        var result = await base.Delete(id);
        if (TempData.Peek("Message") is "Deleted.") DeleteStored(files);
        return result;
    }

    // ---------------------------------------------------------------- land documents

    /// <summary>Opens a land document in the browser (Admin only).</summary>
    [HttpGet]
    public async Task<IActionResult> LandFile(int id)
    {
        var f = await Db.LandFiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        var full = UploadedFiles.Find(_env, FileFolder, f?.StoredPath);
        if (full == null) return NotFound();
        var show = new ContentDispositionHeaderValue("inline");
        show.SetHttpFileName(f.FileName);
        Response.Headers.ContentDisposition = show.ToString();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(full, UploadedFiles.ContentType(full));
    }

    /// <summary>The Remove button is inside the layout form, so the whole form (maybe with chosen files) comes here; only fileId is used.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<IActionResult> RemoveLandFile(int fileId)
    {
        var f = await Db.LandFiles.FirstOrDefaultAsync(x => x.Id == fileId);
        if (f == null) return NotFound();
        Db.LandFiles.Remove(f);
        await Db.SaveChangesAsync();
        DeleteStored(new[] { f });
        TempData["Message"] = $"Land document {f.FileName} removed.";
        return RedirectToAction(nameof(Edit), null, new { id = f.LayoutId }, "land");
    }

    /// <summary>Why these files cannot be uploaded, or null when they can.</summary>
    private static async Task<string> FileProblem(List<IFormFile> files)
    {
        foreach (var f in files)
        {
            var name = Path.GetFileName(f.FileName);
            if (f.Length == 0) return $"The file '{name}' is empty.";
            if (f.Length > MaxFileBytes) return $"The file '{name}' is too large (max 20 MB).";
            if (await UploadedFiles.DetectAsync(f) == null) return $"The file '{name}' is not a PDF, JPG, PNG or WEBP file.";
        }
        return null;
    }

    private async Task<List<LandFile>> StoreFiles(List<IFormFile> files)
    {
        var stored = new List<LandFile>();
        foreach (var f in files)
        {
            var ext = await UploadedFiles.DetectAsync(f);
            var name = Path.GetFileNameWithoutExtension(f.FileName).Trim();
            if (name.Length == 0) name = "land document";
            var rel = FormattableString.Invariant($"{FileFolder}/{Guid.NewGuid():N}{ext}");
            await UploadedFiles.SaveAsync(_env, rel, f);
            stored.Add(new LandFile { FileName = (name.Length > 190 ? name[..190] : name) + ext, StoredPath = rel, SizeBytes = f.Length, UploadedBy = User.Identity?.Name });
        }
        return stored;
    }

    private void DeleteStored(IEnumerable<LandFile> files)
    {
        foreach (var f in files) UploadedFiles.Delete(_env, FileFolder, f.StoredPath);
    }
}
