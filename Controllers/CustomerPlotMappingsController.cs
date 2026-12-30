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
    /// <param name="newCustomer">Starts with "New customer" chosen: the customer is added with the booking (Plan / Grid View).</param>
    public async Task<IActionResult> Create(int? customerId, int? plotId, int? enquiryId, bool newCustomer = false)
    {
        var form = new MappingForm { CustomerId = newCustomer ? 0 : customerId ?? -1 };   // -1: nothing chosen yet
        if (enquiryId != null)
        {
            var e = await Db.Enquiries.AsNoTracking().FirstOrDefaultAsync(x => x.Id == enquiryId);
            if (e == null) return NotFound();
            if (e.Status == Enquiry.Booked) return AlreadyBooked(e);
            form.EnquiryId = e.Id;
            form.CustomerId = UniqueContact.SameMobile(await Contacts(), 0, e.Mobile)?.Id ?? 0;   // a known customer is not entered twice
            form.NewCustomer = new NewCustomer { Name = e.Name, Mobile = e.Mobile };
            if (e.LayoutId == LayoutId) plotId ??= e.PlotId;
        }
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
        if (m.Id != 0) form.EnquiryId = null;
        var enquiry = form.EnquiryId == null ? null : await Db.Enquiries.FirstOrDefaultAsync(e => e.Id == form.EnquiryId);
        if (form.EnquiryId != null && enquiry == null) return NotFound();
        if (enquiry?.Status == Enquiry.Booked) return AlreadyBooked(enquiry);
        Customer created = null;
        if (m.Id == 0 && form.CustomerId == 0) created = await NewCustomerFrom(form.NewCustomer ??= new(), enquiry);
        else if (!await Db.Customers.AnyAsync(c => c.Id == form.CustomerId)) ModelState.AddModelError("", "Select a customer.");
        if (form.Lines.Count == 0) ModelState.AddModelError("", m.Id == 0 ? "Add at least one plot." : "A booking needs at least one plot. To release all plots, cancel or delete the booking.");
        if (form.AgreementEnd < form.AgreementStart) ModelState.AddModelError("", "The agreement end date is before its start date.");
        if (new[] { form.AgreementStart, form.AgreementEnd }.Any(d => d?.Year is < 2000 or > 2100)) ModelState.AddModelError("", "Please check the year of the agreement dates.");
        if (form.Lines.GroupBy(l => l.PlotId).Any(g => g.Count() > 1))ModelState.AddModelError("", "The same plot is listed twice.");

        // Sold or registered plot on this mapping: what is agreed stays. Only agreement dates that are still empty may be filled in.
        if (m.Sales.Any(s => s.Locked))
        {
            if (form.MappingDate != m.MappingDate || (m.AgreementStart != null && form.AgreementStart != m.AgreementStart) || (m.AgreementEnd != null && form.AgreementEnd != m.AgreementEnd))
                ModelState.AddModelError("", "This booking has a sold or registered plot, so its booking date and agreement dates cannot be changed.");
            form.MappingDate = m.MappingDate; form.AgreementStart = m.AgreementStart ?? form.AgreementStart; form.AgreementEnd = m.AgreementEnd ?? form.AgreementEnd;
            foreach (var field in new[] { nameof(form.MappingDate), nameof(form.AgreementStart), nameof(form.AgreementEnd) }) ModelState.Remove(field);   // show the saved values again
        }

        var plotIds = form.Lines.Select(l => l.PlotId).ToList();
        var plots = await Db.Plots.AsNoTracking().Where(p => p.LayoutId == LayoutId && plotIds.Contains(p.Id)).ToDictionaryAsync(p => p.Id);
        var current = m.Sales.Where(s => s.Status != SalesLedger.Cancelled).ToList();
        var takenBy = (await Db.PlotSales.AsNoTracking().Where(s => plotIds.Contains(s.PlotId) && s.Status != SalesLedger.Cancelled && (m.Id == 0 || s.MappingId != m.Id))
            .Select(s => new { s.PlotId, s.Customer.Name }).ToListAsync()).ToLookup(x => x.PlotId, x => x.Name);

        foreach (var line in form.Lines)
        {
            if (!plots.TryGetValue(line.PlotId, out var plot)) { ModelState.AddModelError("", "A selected plot does not belong to the current layout."); continue; }
            if (takenBy.Contains(plot.Id)) { ModelState.AddModelError("", $"Plot {plot.Label} is already booked by {takenBy[plot.Id].First()}."); continue; }
            var sale = current.FirstOrDefault(s => s.PlotId == plot.Id);
            if (sale == null && Lists.BlockedPlotStatuses.Contains(plot.Status)) { ModelState.AddModelError("", $"Plot {plot.Label} is '{plot.Status}' and cannot be booked."); continue; }

            if (sale is { Locked: true, NegotiatedPrice: > 0 })
            {
                // The page sends no price for a locked plot. A page opened before the plot was sold may send one.
                var type = sale.CalculationType == PlotSale.CentBased ? PlotSale.CentBased : PlotSale.FixedAmount;
                if (line.CalculationType != null && (line.CalculationType != type || (type == PlotSale.CentBased ? line.RatePerCent != sale.RatePerCent : line.Amount != sale.NegotiatedPrice)))
                    ModelState.AddModelError("", $"Plot {plot.Label} is {(sale.RegistrationDate != null ? "registered" : "sold")}, so its price cannot be changed.");
                continue;
            }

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
            // Saved in one go: new customer, booking and enquiry, or nothing at all.
            if (enquiry != null)
            {
                m.EnquiryId = enquiry.Id;
                enquiry.Status = Enquiry.Booked;
            }
            if (created != null)
            {
                m.Customer = created;
                foreach (var s in m.Sales) s.Customer = created;
            }
            if (m.Id == 0) Db.CustomerPlotMappings.Add(m);
            // Nothing changed for a locked plot, so its status stays too (an old sale may be marked Sold without receipts).
            var unchanged = current.Where(s => s is { Locked: true, NegotiatedPrice: > 0 }).Select(s => s.PlotId).ToList();
            if (await Commit(plotIds.Except(unchanged).Concat(removed.Select(s => s.PlotId)), m.CustomerId))
            {
                if (enquiry != null || created != null)
                {
                    TempData["Message"] = $"Plot {string.Join(", ", plotIds.Select(p => plots[p].Label))} booked{(created == null ? "" : $" and customer {created.Name} added")}. If an advance was paid, press Record receipt.";
                    return RedirectToAction("Details", "Customers", new { id = m.CustomerId });
                }
                TempData["Message"] = "Saved.";
                // A changed price or agreement period may no longer fit a payment plan made earlier.
                var check = (await DueLedger.PlotsAsync(Db, LayoutId, m.CustomerId)).Where(d => d.Line.MappingId == m.Id && d.Plan.Count > 0 && (d.PlanTooHigh || d.PlanOutsideAgreement)).Select(d => d.Line.PlotLabel).ToList();
                if (check.Count > 0) TempData["Error"] = $"Please check the payment plan of plot {string.Join(", ", check)}: it no longer matches the sale amount or the agreement dates.";
                return RedirectToAction(nameof(Index));
            }
            DeleteStored(added);
            if (enquiry != null && await Db.Enquiries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == enquiry.Id) is { Status: Enquiry.Booked } taken) return AlreadyBooked(taken);
            // Two people saved the same plot at the same moment: the unique index on ActivePlotId let only the first one through.
            var lost = await Db.PlotSales.AsNoTracking().Where(s => plotIds.Contains(s.PlotId) && s.Status != SalesLedger.Cancelled && (form.Id == 0 || s.MappingId != form.Id))
                .Select(s => new { s.PlotId, s.Customer.Name }).ToListAsync();
            foreach (var x in lost) ModelState.AddModelError("", $"Plot {plots[x.PlotId].Label} was just booked by {x.Name}. Nothing was saved. Please choose another plot.");
            if (lost.Count == 0) ModelState.AddModelError("", "Could not save. Somebody else may be saving the same plots now, or a value is too large. Please check and try again.");
        }
        if (form.Files?.Count > 0) ModelState.AddModelError("", "Choose the agreement files again before saving.");   // a browser never keeps chosen files
        Db.ChangeTracker.Clear();
        return await Form(form, form.Id == 0 ? null : await Mappings.AsNoTracking().Include(x => x.Sales).FirstOrDefaultAsync(x => x.Id == form.Id));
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
        // The enquiry can be converted again. The customer stays.
        if (m.EnquiryId != null && await Db.Enquiries.FirstOrDefaultAsync(e => e.Id == m.EnquiryId) is { Status: Enquiry.Booked } enquiry) enquiry.Status = Enquiry.Contacted;
        if (await Commit(plotIds, m.CustomerId)) { DeleteStored(files); TempData["Message"] = "Deleted."; }
        else TempData["Error"] = "This booking is used by other records and cannot be deleted.";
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
        if ((await Db.PlotSales.AsNoTracking().Where(s => s.MappingId == f.MappingId).ToListAsync()).Any(s => s.Locked))
        {
            TempData["Error"] = "This booking has a sold or registered plot, so its agreement files cannot be removed. You can add another file.";
            return RedirectToAction(nameof(Edit), new { id = f.MappingId });
        }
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

    // ---------------------------------------------------------------- website enquiry

    private async Task<List<Contact>> Contacts() => await Db.Customers.AsNoTracking().OrderBy(c => c.Id).Select(c => new Contact(c.Id, c.Name, c.Mobile)).ToListAsync();

    private IActionResult AlreadyBooked(Enquiry e)
    {
        TempData["Error"] = $"The enquiry from {e.Name} is already a booking.";
        return RedirectToAction("Index", "Enquiries", new { status = Enquiry.Booked });
    }

    /// <summary>The customer to add with the booking, from a website enquiry or typed on the booking page.
    /// Same rules as Customer Master: name and mobile number are mandatory and unique; a customer of an agent has no lead source.</summary>
    private async Task<Customer> NewCustomerFrom(NewCustomer n, Enquiry e)
    {
        var all = await Contacts();
        if (string.IsNullOrWhiteSpace(n.Name)) ModelState.AddModelError("", "Enter the customer name.");
        else if (UniqueContact.SameName(all, 0, n.Name) is { } name) ModelState.AddModelError("", $"The customer name {name.Name} already exists. Select that customer in the list, or add an initial or place to the name.");
        if (string.IsNullOrWhiteSpace(n.Mobile)) ModelState.AddModelError("", "Enter the mobile number.");
        else if (UniqueContact.SameMobile(all, 0, n.Mobile) is { } mobile) ModelState.AddModelError("", $"This mobile number is already used by customer {mobile.Name}. Select that customer in the list.");
        if (n.BrokerId != null && !await Db.Brokers.AnyAsync(b => b.Id == n.BrokerId)) ModelState.AddModelError("", "Select a valid agent, or leave it blank for a Direct Customer.");
        var source = e != null ? Lists.Website : Lists.LeadSources.FirstOrDefault(s => s == n.LeadSource);
        return new Customer
        {
            CustomerCode = $"CUST{(all.Count == 0 ? 0 : all.Max(c => c.Id)) + 1:000}", Name = n.Name?.Trim(), Mobile = n.Mobile?.Trim(), Address = n.Address?.Trim(), BrokerId = n.BrokerId,
            LeadSource = n.BrokerId == null ? source : null, Notes = string.IsNullOrWhiteSpace(e?.Email) ? null : "Email: " + e.Email.Trim(), CreatedBy = User.Identity?.Name, CreatedOn = DateTime.Now
        };
    }

    // ---------------------------------------------------------------- helpers

    private Task<bool> Commit(IEnumerable<int> plotIds, int customerId) => SalesLedger.CommitAsync(Db, LayoutId, plotIds, customerId);

    internal static string RegisteredMessage(string plot) => $"Plot {plot} is registered to this customer, so it cannot be cancelled or removed. If that is wrong, remove its date on the Registration page first.";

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
            if (s.SoldOn != null) return $"Plot {label} was sold on this booking, so its price and agreement must be kept and it cannot be removed.{(s.Status == SalesLedger.Cancelled ? "" : " Use Cancel booking instead.")}";
            if (await Db.CustomerTransactions.AnyAsync(t => t.PlotId == s.PlotId && t.CustomerId == s.CustomerId))
                return $"Plot {label} has receipts, so it cannot be removed. Use Cancel booking instead.";
            if (await Db.BrokerCommissions.AnyAsync(c => c.PlotSaleId == s.Id))
                return $"Plot {label} has an agent commission, so it cannot be removed. Use Cancel booking instead.";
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
                SaleId = x.Line?.SaleId, Paid = x.Line?.Paid ?? 0, Status = x.Line?.Status,
                Locked = x.Line?.PriceLocked == true, SaleType = x.Line?.CalculationType, SaleRate = x.Line?.RatePerCent, SaleAmount = x.Line?.Actual ?? 0
            }).ToList();
        foreach (var p in ((List<MappingPlot>)ViewBag.Plots).Where(p => p.Locked)) p.Cent = own.First(l => l.SaleId == p.SaleId).Cent;   // the cent it was sold with
        ViewBag.LockedPlots = own.Where(l => l.Locked).Select(l => l.PlotLabel).Distinct().ToList();
        ViewBag.Saved = saved;
        ViewBag.Cancelled = own.Where(l => !l.Active).ToList();
        ViewBag.Files = saved == null ? new List<MappingFile>() : await Db.MappingFiles.AsNoTracking().Where(f => f.MappingId == saved.Id).OrderBy(f => f.Id).ToListAsync();
        ViewBag.LayoutName = await Db.PropertyLayouts.Where(l => l.Id == LayoutId).Select(l => l.Name).FirstOrDefaultAsync();
        ViewBag.Customers = new SelectList(await Db.Customers.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new { c.Id, Text = c.Name + " - " + (c.Mobile ?? c.CustomerCode ?? "") }).ToListAsync(), "Id", "Text");
        if (saved == null) ViewBag.Brokers = new SelectList(await Db.Brokers.AsNoTracking().Where(b => b.IsActive).OrderBy(b => b.Name).ToListAsync(), "Id", "Name");
        if (saved == null && form.EnquiryId != null)
        {
            ViewBag.Enquiry = await Db.Enquiries.AsNoTracking().FirstOrDefaultAsync(e => e.Id == form.EnquiryId);
            ViewBag.Layouts = new SelectList(await Db.PropertyLayouts.AsNoTracking().Where(l => l.IsActive).OrderBy(l => l.Name).ToListAsync(), "Id", "Name", LayoutId);
        }
        return View("Edit", form);
    }
}
