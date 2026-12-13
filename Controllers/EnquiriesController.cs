using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Enquiries from the public website, for all layouts (an enquiry may not name a layout, and none should be missed).</summary>
[Authorize(Roles = Roles.Finance)]
public class EnquiriesController : Controller
{
    private readonly AppDbContext _db;
    public EnquiriesController(AppDbContext db) { _db = db; }

    public async Task<IActionResult> Index(string status = Enquiry.New)
    {
        ViewBag.Status = status;
        ViewBag.Counts = await _db.Enquiries.GroupBy(e => e.Status).Select(g => new { g.Key, Count = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Count);
        var q = _db.Enquiries.AsNoTracking();
        if (status != "All") q = q.Where(e => e.Status == status);
        var list = await q.OrderByDescending(e => e.Id).Take(500).ToListAsync();

        var ids = list.Where(e => e.Status == Enquiry.Booked).Select(e => e.Id).ToList();
        ViewBag.Bookings = (await _db.CustomerPlotMappings.AsNoTracking().Include(m => m.Customer).Include(m => m.Layout).Include(m => m.Sales).ThenInclude(s => s.Plot)
            .Where(m => m.EnquiryId != null && ids.Contains(m.EnquiryId.Value)).ToListAsync())
            .ToLookup(m => m.EnquiryId.Value, m => new EnquiryBooking
            {
                CustomerId = m.CustomerId, CustomerName = m.Customer.Name, LayoutName = m.Layout.Name,
                Plots = string.Join(", ", m.Sales.OrderBy(s => s.Id).Select(s => s.Plot.Label + (s.Status == SalesLedger.Cancelled ? " (cancelled)" : "")))
            });
        return View(list);
    }

    /// <summary>Convert to booking: opens the layout of the enquiry (or the one chosen on the booking page) and then the booking page, filled in from the enquiry.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Book(int id, int? layoutId)
    {
        var e = await _db.Enquiries.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return NotFound();
        var wanted = layoutId ?? e.LayoutId;
        var layout = await _db.PropertyLayouts.AsNoTracking().FirstOrDefaultAsync(l => l.Id == wanted && l.IsActive);
        if (layout != null && HttpContext.Session.GetString("LayoutId") != layout.Id.ToString())
        {
            HttpContext.Session.SetString("LayoutId", layout.Id.ToString());
            HttpContext.Session.SetString("LayoutName", layout.Name);
            TempData["Message"] = $"You are now in the layout {layout.Name}.";
        }
        return RedirectToAction("Create", "CustomerPlotMappings", new { enquiryId = id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int id, string status, string staffNote, string back)
    {
        var e = await _db.Enquiries.FindAsync(id);
        if (e == null || !Enquiry.Statuses.Contains(status)) return NotFound();
        if (e.Status == Enquiry.Booked) { TempData["Error"] = $"The enquiry from {e.Name} is already a booking, so its status cannot be changed."; return RedirectToAction(nameof(Index), new { status = back }); }
        e.Status = status;
        e.StaffNote = staffNote?.Trim() is { Length: > 500 } n ? n[..500] : staffNote?.Trim();
        try { await _db.SaveChangesAsync(); TempData["Message"] = $"Enquiry from {e.Name} saved as {status}."; }
        catch (DbUpdateException) { TempData["Error"] = "Somebody else just changed this enquiry. Please check it and try again."; }
        return RedirectToAction(nameof(Index), new { status = back });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string back)
    {
        var e = await _db.Enquiries.FindAsync(id);
        if (e == null) return NotFound();
        if (e.Status == Enquiry.Booked) { TempData["Error"] = $"The enquiry from {e.Name} is a booking now, so it is kept."; return RedirectToAction(nameof(Index), new { status = back }); }
        _db.Enquiries.Remove(e);
        try { await _db.SaveChangesAsync(); TempData["Message"] = "Enquiry deleted."; }
        catch (DbUpdateException) { TempData["Error"] = "Somebody else just changed this enquiry. Please check it and try again."; }
        return RedirectToAction(nameof(Index), new { status = back });
    }
}
