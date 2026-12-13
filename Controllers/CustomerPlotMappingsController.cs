using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Net.Http.Headers;

namespace HSquare.Web.Controllers;

/// <summary>Customer and Plot Mapping: allots one or more plots of the selected layout to a customer (header + detail).</summary>
[Authorize(Roles = Roles.Finance)]
public class CustomerPlotMappingsController : LayoutController
{
    private const string FileFolder = "agreements";
    private const long MaxFileBytes = 20L * 1024 * 1024;
    private const long MaxRequestBytes = 110_000_000;   // the page stops at 100 MB of files
    private readonly IWebHostEnvironment _env;

    public CustomerPlotMappingsController(AppDbContext db, IWebHostEnvironment env) : base(db) => _env = env;

    private IQueryable<CustomerPlotMapping> Mappings => Db.CustomerPlotMappings.Where(m => m.LayoutId == LayoutId);

    public async Task<IActionResult> Index()
    {
        var lines = (await SalesLedger.LinesAsync(Db, LayoutId)).ToLookup(l => l.MappingId);
        var mappings = await Mappings.AsNoTracking().Include(m => m.Customer).Include(m => m.Files).OrderByDescending(m => m.MappingDate).ThenByDescending(m => m.Id).ToListAsync();
        var dues = (await DueLedger.PlotsAsync(Db, LayoutId)).ToLookup(d => d.Line.MappingId);
        return View(mappings.Select(m => new MappingRow { Mapping = m, Totals = new SaleTotals(lines[m.Id]), Dues = dues[m.Id].ToList() }).ToList());
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? customerId, int? plotId)
    {
        var form = new MappingForm { CustomerId = customerId ?? 0 };
        if (plotId.HasValue) form.Lines.Add(new MappingLine { PlotId = plotId.Value, CalculationType = PlotSale.CentBased });
        return await Form(form, null);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public Task<IActionResult> Create(MappingForm form)
    {
        form.Id = 0;
        return Save(form, new CustomerPlotMapping { LayoutId = LayoutId, CustomerId = form.CustomerId, CreatedBy = User.Identity?.Name, CreatedOn = DateTime.Now });
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var m = await Mappings.AsNoTracking().Include(x => x.Sales).FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) return NotFound();
        return await Form(new MappingForm
        {
            Id = id, CustomerId = m.CustomerId, MappingDate = m.MappingDate, AgreementStart = m.AgreementStart, AgreementEnd = m.AgreementEnd, Remarks = m.Remarks,
            Lines = m.Sales.Where(s => s.Status != SalesLedger.Cancelled).OrderBy(s => s.Id)
                .Select(s => new MappingLine { PlotId = s.PlotId, CalculationType = s.CalculationType, RatePerCent = s.RatePerCent, Amount = s.NegotiatedPrice }).ToList()
        }, m);
    }

    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<IActionResult> Edit(int id, MappingForm form)
    {
        var m = await Mappings.Include(x => x.Sales).FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) return NotFound();
        form.Id = id;
        form.CustomerId = m.CustomerId;   // the customer is fixed once saved
        return await Save(form, m);
    }

    private async Task<IActionResult> Save(MappingForm form, CustomerPlotMapping m)
    {
        form.Lines ??= new();
        if (!await Db.Customers.AnyAsync(c => c.Id == form.CustomerId)) ModelState.AddModelError("", "Select a customer.");
        if (form.Lines.Count == 0) ModelState.AddModelError("", m.Id == 0 ? "Add at least one plot." : "A mapping needs at least one plot. To release all plots, cancel the allotment or delete the mapping.");
        if (form.AgreementEnd < form.AgreementStart) ModelState.AddModelError("", "The agreement end date is before its start date.");
        if (new[] { form.AgreementStart, form.AgreementEnd }.Any(d => d?.Year is < 2000 or > 2100)) ModelState.AddModelError("", "Please check the year of the agreement dates.");
        if (form.Lines.GroupBy(l => l.PlotId).Any(g => g.Count() > 1))ModelState.AddModelError("", "The same plot is listed twice.");

        var plotIds = form.Lines.Select(l => l.PlotId).ToList();
        var plots = await Db.Plots.AsNoTracking().Where(p => p.LayoutId == LayoutId && plotIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        var current = m.Sales.Where(s => s.Status != SalesLedger.Cancelled).ToList();
        var takenBy = (await Db.PlotSales.AsNoTracking().Where(s => plotIds.Contains(s.PlotId) && s.Status != SalesLedger.Cancelled && (m.Id == 0 || s.MappingId != m.Id))
            .Select(s => new { s.PlotId, s.Customer.Name }).ToListAsync()).ToLookup(x => x.PlotId, x => x.Name);

        foreach (var line in form.Lines)
        {
            if (!plots.TryGetValue(line.PlotId, out var plot)) { ModelState.AddModelError("", "A selected plot does not belong to the current layout."); continue; }
            if (takenBy.Contains(plot.Id)) { ModelState.AddModelError("", $"Plot {plot.Label} is already allotted to {takenBy[plot.Id].First()}."); continue; }
            var sale = current.FirstOrDefault(s => s.PlotId == plot.Id);
            if (sale == null && Lists.BlockedPlotStatuses.Contains(plot.Status)) { ModelState.AddModelError("", $"Plot {plot.Label} is '{plot.Status}' and cannot be allotted."); continue; }

            // The amount is always worked out here; the total shown in the browser is only a preview.
            decimal amount;
            if (line.CalculationType == PlotSale.CentBased)
            {
                if (!(plot.Cent > 0)) { ModelState.AddModelError("", $"Plot {plot.Label} has no Cent value. Enter it in Plot Master, or use Fixed Amount."); continue; }
                if (!(line.RatePerCent > 0)) { ModelState.AddModelError("", $"Enter the rate per cent for plot {plot.Label}."); continue; }
                amount = Math.Round(plot.Cent.Value * line.RatePerCent.Value, 2, MidpointRounding.AwayFromZero);
            }
            else
            {
                if (!(line.Amount > 0)) { ModelState.AddModelError("", $"Enter the sale amount for plot {plot.Label}."); continue; }
                amount = line.Amount.Value;
            }

            if (sale == null)
            {
                sale = new PlotSale { LayoutId = LayoutId, CustomerId = form.CustomerId, PlotId = plot.Id, ActivePlotId = plot.Id, Status = SalesLedger.InProgress };
                m.Sales.Add(sale);
            }
            sale.CalculationType = line.CalculationType == PlotSale.CentBased ? PlotSale.CentBased : PlotSale.FixedAmount;
            sale.Cent = plot.Cent;
            sale.RatePerCent = line.CalculationType == PlotSale.CentBased ? line.RatePerCent : null;
            sale.NegotiatedPrice = amount;
            sale.SaleDate = form.MappingDate;
        }

        var removed = current.Where(s => !plotIds.Contains(s.PlotId)).ToList();
        if (await InUse(removed) is { } reason) ModelState.AddModelError("", reason);
        if (await FileProblem(form.Files) is { } problem) ModelState.AddModelError("", problem);

        if (ModelState.IsValid)
        {
            var added = await StoreFiles(form.Files);
            foreach (var f in added) m.Files.Add(f);
            m.MappingDate = form.MappingDate;
            m.AgreementStart = form.AgreementStart;
            m.AgreementEnd = form.AgreementEnd;
            m.Remarks = form.Remarks;
            await RemovePlans(removed);
            Db.PlotSales.RemoveRange(removed);
            if (m.Id == 0) Db.CustomerPlotMappings.Add(m);
            if (await Commit(plotIds.Concat(removed.Select(s => s.PlotId)), m.CustomerId))
            {
                TempData["Message"] = "Saved.";
                // A changed price or agreement period may no longer fit a payment plan made earlier.
                var check = (await DueLedger.PlotsAsync(Db, LayoutId, m.CustomerId)).Where(d => d.Line.MappingId == m.Id && d.Plan.Count > 0 && (d.PlanTooHigh || d.PlanOutsideAgreement)).Select(d => d.Line.PlotLabel).ToList();
                if (check.Count > 0) TempData["Error"] = $"Please check the payment plan of plot {string.Join(", ", check)}: it no longer matches the sale amount or the agreement dates.";
                return RedirectToAction(nameof(Index));
            }
            DeleteStored(added);
            ModelState.AddModelError("", "Could not save: one of these plots was just allotted to another customer, or a value is too large.");
        }
        if (form.Files?.Count > 0) ModelState.AddModelError("", "Choose the agreement files again before saving.");   // a browser never keeps chosen files
        Db.ChangeTracker.Clear();
        return await Form(form, form.Id == 0 ? null : await Mappings.AsNoTracking().Include(x => x.Sales).FirstOrDefaultAsync(x => x.Id == form.Id));
    }

    /// <summary>Cancels one allotment and releases the plot. Receipts are kept, so a refund can still be recorded.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelPlot(int saleId)
    {
        var sale = await Db.PlotSales.Include(s => s.Plot).FirstOrDefaultAsync(s => s.Id == saleId && s.LayoutId == LayoutId && s.Status != SalesLedger.Cancelled);
        if (sale == null) return NotFound();
        if (sale.RegistrationDate != null)
        {
            TempData["Error"] = RegisteredMessage(sale.Plot.Label);
            return RedirectToAction(nameof(Edit), new { id = sale.MappingId });
        }
        sale.Status = SalesLedger.Cancelled;
        sale.ActivePlotId = null;
        if (await Commit(new[] { sale.PlotId }, sale.CustomerId)) TempData["Message"] = $"Allotment of plot {sale.Plot.Label} cancelled.";
        else TempData["Error"] = "Could not cancel the allotment.";
        return RedirectToAction(nameof(Edit), new { id = sale.MappingId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var m = await Mappings.Include(x => x.Sales).Include(x => x.Files).FirstOrDefaultAsync(x => x.Id == id);
        if (m == null) return NotFound();
        if (await InUse(m.Sales) is { } reason) { TempData["Error"] = reason; return RedirectToAction(nameof(Index)); }
        var plotIds = m.Sales.Select(s => s.PlotId).ToList();
        var files = m.Files.ToList();
        Db.MappingFiles.RemoveRange(files);
        await RemovePlans(m.Sales);
        Db.PlotSales.RemoveRange(m.Sales);
        Db.CustomerPlotMappings.Remove(m);
        if (await Commit(plotIds, m.CustomerId)) { DeleteStored(files); TempData["Message"] = "Deleted."; }
        else TempData["Error"] = "This mapping is used by other records and cannot be deleted.";
        return RedirectToAction(nameof(Index));
    }

    // ---------------------------------------------------------------- agreement files

    /// <summary>Opens an agreement in the browser. Only for Admin / Accountant, and only in the layout it belongs to.</summary>
    [HttpGet]
    public async Task<IActionResult> Agreement(int id)
    {
        var f = await Db.MappingFiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Mapping.LayoutId == LayoutId);
        var full = UploadedFiles.Find(_env, FileFolder, f?.StoredPath);
        if (full == null) return NotFound();
        var show = new ContentDispositionHeaderValue("inline");
        show.SetHttpFileName(f.FileName);
        Response.Headers.ContentDisposition = show.ToString();
        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return PhysicalFile(full, UploadedFiles.ContentType(full));
    }

    /// <summary>Adds agreement files only, without saving (or checking) the plots of the mapping.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxRequestBytes), RequestFormLimits(MultipartBodyLengthLimit = MaxRequestBytes)]
    public async Task<IActionResult> AddFiles(int id, List<IFormFile> files)
    {
        if (!await Mappings.AnyAsync(x => x.Id == id)) return NotFound();
        if (files == null || files.Count == 0) TempData["Error"] = "Choose the agreement file first.";
        else if (await FileProblem(files) is { } problem) TempData["Error"] = problem;
        else
        {
            var added = await StoreFiles(files);
            foreach (var f in added) f.MappingId = id;
            Db.MappingFiles.AddRange(added);
            try { await Db.SaveChangesAsync(); TempData["Message"] = "Agreement uploaded."; }
            catch (DbUpdateException) { DeleteStored(added); TempData["Error"] = "Could not save the agreement."; }
        }
        return RedirectToAction(nameof(Edit), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveFile(int fileId)
    {
        var f = await Db.MappingFiles.FirstOrDefaultAsync(x => x.Id == fileId && x.Mapping.LayoutId == LayoutId);
        if (f == null) return NotFound();
        Db.MappingFiles.Remove(f);
        await Db.SaveChangesAsync();
        DeleteStored(new[] { f });
        TempData["Message"] = "Agreement file removed.";
        return RedirectToAction(nameof(Edit), new { id = f.MappingId });
    }

    /// <summary>Why these files cannot be uploaded, or null when they can.</summary>
    private static async Task<string> FileProblem(List<IFormFile> files)
    {
        foreach (var f in files ?? new())
        {
            var name = Path.GetFileName(f.FileName);
            if (f.Length == 0) return $"The file '{name}' is empty.";
            if (f.Length > MaxFileBytes) return $"The file '{name}' is too large (max 20 MB).";
            if (await UploadedFiles.DetectAsync(f) == null) return $"The file '{name}' is not a PDF, JPG, PNG or WEBP file.";
        }
        return null;
    }

    private async Task<List<MappingFile>> StoreFiles(List<IFormFile> files)
    {
        var stored = new List<MappingFile>();
        foreach (var f in files ?? new())
        {
            var ext = await UploadedFiles.DetectAsync(f);
            var name = Path.GetFileNameWithoutExtension(f.FileName).Trim();
            if (name.Length == 0) name = "agreement";
            var rel = FormattableString.Invariant($"{FileFolder}/{LayoutId}/{Guid.NewGuid():N}{ext}");
            await UploadedFiles.SaveAsync(_env, rel, f);
            stored.Add(new MappingFile { FileName = (name.Length > 190 ? name[..190] : name) + ext, StoredPath = rel, SizeBytes = f.Length, UploadedBy = User.Identity?.Name });
        }
        return stored;
    }

    private void DeleteStored(IEnumerable<MappingFile> files)
    {
        foreach (var f in files) UploadedFiles.Delete(_env, FileFolder, f.StoredPath);
    }

    // ---------------------------------------------------------------- helpers

    /// <summary>Saves, then refreshes the plot statuses and the customer's broker commission, as one unit.</summary>
    private async Task<bool> Commit(IEnumerable<int> plotIds, int customerId)
    {
        var ids = plotIds.ToList();
        await using var tx = await Db.Database.BeginTransactionAsync();
        try
        {
            await Db.SaveChangesAsync();
            await SalesLedger.RefreshPlotsAsync(Db, ids);
            await CommissionLedger.RefreshAsync(Db, LayoutId, customerId);
            await tx.CommitAsync();
            return true;
        }
        catch (DbUpdateException) { return false; }
    }

    private static string RegisteredMessage(string plot) => $"Plot {plot} is registered to this customer, so it cannot be cancelled or removed. If that is wrong, remove its date on the Registration page first.";

    /// <summary>The payment plans go together with the allotments.</summary>
    private async Task RemovePlans(IEnumerable<PlotSale> sales)
    {
        var ids = sales.Select(s => s.Id).ToList();
        if (ids.Count > 0) Db.PlotInstallments.RemoveRange(await Db.PlotInstallments.Where(i => ids.Contains(i.PlotSaleId)).ToListAsync());
    }

    /// <summary>Why these allotments cannot be removed, or null when they can.</summary>
    private async Task<string> InUse(IEnumerable<PlotSale> sales)
    {
        foreach (var s in sales)
        {
            var label = await Db.Plots.Where(p => p.Id == s.PlotId).Select(p => p.PlotNo == null || p.PlotNo == "" ? p.PlotCode : p.PlotNo).FirstAsync();
            if (s.RegistrationDate != null && s.Status != SalesLedger.Cancelled) return RegisteredMessage(label);
            if (await Db.CustomerTransactions.AnyAsync(t => t.PlotId == s.PlotId && t.CustomerId == s.CustomerId))
                return $"Plot {label} has receipts, so it cannot be removed. Use Cancel allotment instead.";
            if (await Db.BrokerCommissions.AnyAsync(c => c.PlotSaleId == s.Id))
                return $"Plot {label} has an agent commission, so it cannot be removed. Use Cancel allotment instead.";
        }
        return null;
    }

    private async Task<IActionResult> Form(MappingForm form, CustomerPlotMapping saved)
    {
        var lines = await SalesLedger.LinesAsync(Db, LayoutId);
        var own = saved == null ? new() : lines.Where(l => l.MappingId == saved.Id).ToList();
        var taken = lines.Where(l => l.Active && (saved == null || l.MappingId != saved.Id)).Select(l => l.PlotId).ToHashSet();

        // Free plots of the selected layout + the plots already on this mapping.
        ViewBag.Plots = (await Db.Plots.AsNoTracking().Where(p => p.LayoutId == LayoutId).ToListAsync())
            .Select(p => (Plot: p, Line: own.FirstOrDefault(l => l.Active && l.PlotId == p.Id)))
            .Where(x => x.Line != null || (!taken.Contains(x.Plot.Id) && !Lists.BlockedPlotStatuses.Contains(x.Plot.Status)))
            .OrderBy(x => PlanData.NaturalKey(x.Plot.Label))
            .Select(x => new MappingPlot
            {
                Id = x.Plot.Id, Label = x.Plot.Label, Name = x.Plot.PlotName, Cent = x.Plot.Cent, Rate = x.Plot.RatePerCent,
                SaleId = x.Line?.SaleId, Paid = x.Line?.Paid ?? 0, Status = x.Line?.Status
            }).ToList();
        ViewBag.Cancelled = own.Where(l => !l.Active).ToList();
        ViewBag.Files = saved == null ? new List<MappingFile>() : await Db.MappingFiles.AsNoTracking().Where(f => f.MappingId == saved.Id).OrderBy(f => f.Id).ToListAsync();
        ViewBag.LayoutName = await Db.PropertyLayouts.Where(l => l.Id == LayoutId).Select(l => l.Name).FirstOrDefaultAsync();
        ViewBag.Customers = new SelectList(await Db.Customers.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new { c.Id, Text = c.Name + " - " + (c.Mobile ?? c.CustomerCode ?? "") }).ToListAsync(), "Id", "Text");
        return View("Edit", form);
    }
}
