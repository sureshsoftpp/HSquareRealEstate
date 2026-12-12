using HSquare.Web.Data;
using HSquare.Web.Models;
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
        return View(await q.OrderByDescending(e => e.Id).Take(500).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(int id, string status, string staffNote, string back)
    {
        var e = await _db.Enquiries.FindAsync(id);
        if (e == null || !Enquiry.Statuses.Contains(status)) return NotFound();
        e.Status = status;
        e.StaffNote = staffNote?.Trim() is { Length: > 500 } n ? n[..500] : staffNote?.Trim();
        await _db.SaveChangesAsync();
        TempData["Message"] = $"Enquiry from {e.Name} saved as {status}.";
        return RedirectToAction(nameof(Index), new { status = back });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, string back)
    {
        var e = await _db.Enquiries.FindAsync(id);
        if (e == null) return NotFound();
        _db.Enquiries.Remove(e);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Enquiry deleted.";
        return RedirectToAction(nameof(Index), new { status = back });
    }
}
