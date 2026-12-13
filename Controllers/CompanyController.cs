using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Company Info: the one record with our address, contact and bank details. Admin only.</summary>
[Authorize(Roles = Roles.Admin)]
public class CompanyController : Controller
{
    private readonly AppDbContext _db;
    private readonly SiteInfo _site;
    public CompanyController(AppDbContext db, SiteInfo site) { _db = db; _site = site; }

    [HttpGet]
    public IActionResult Index() => View(_site.Company);

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(CompanyInfo form)
    {
        form.Normalize();
        ModelState.Clear();   // the checks must see the tidied values, and the page must show them
        var (place, error) = await GoogleMap.ResolveAsync(form.MapLocation);
        if (error == null) form.MapLocation = place;
        TryValidateModel(form);
        if (error != null)
        {
            ModelState.Remove(nameof(form.MapLocation));   // a long link is fine as input; only the place found in it is stored
            ModelState.AddModelError(nameof(form.MapLocation), error);
        }

        var saved = await _db.CompanyInfos.FirstOrDefaultAsync();
        if (!ModelState.IsValid)
        {
            form.UpdatedBy = saved?.UpdatedBy;
            form.UpdatedOn = saved?.UpdatedOn;
            return View(form);
        }

        form.Id = CompanyInfo.OnlyId;
        form.UpdatedBy = User.Identity?.Name;
        form.UpdatedOn = DateTime.Now;
        if (saved == null) _db.CompanyInfos.Add(form);
        else _db.Entry(saved).CurrentValues.SetValues(form);
        await _db.SaveChangesAsync();
        TempData["Message"] = "Company information saved.";
        return RedirectToAction(nameof(Index));
    }
}
