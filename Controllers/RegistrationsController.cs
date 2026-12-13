using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Registration date of the allotted plots of the selected layout. The charges are the customer's own and are not recorded.</summary>
[Authorize(Roles = Roles.Finance)]
public class RegistrationsController : LayoutController
{
    public RegistrationsController(AppDbContext db) : base(db) { }

    public async Task<IActionResult> Index(string show)
    {
        var lines = (await SalesLedger.LinesAsync(Db, LayoutId)).Where(l => l.Active).ToList();
        var ids = lines.Select(l => l.CustomerId).Distinct().ToList();
        var customers = await Db.Customers.AsNoTracking().Where(c => ids.Contains(c.Id)).ToDictionaryAsync(c => c.Id);
        return View(new RegistrationPage
        {
            Show = show is RegistrationPage.Ready or RegistrationPage.Done ? show : RegistrationPage.All,
            Rows = lines.Select(l => new RegistrationRow { Line = l, Customer = customers[l.CustomerId] }).OrderBy(r => PlanData.NaturalKey(r.Line.PlotLabel)).ToList()
        });
    }

    /// <param name="id">PlotSale id (an active allotment of the selected layout).</param>
    /// <param name="date">Empty = not registered.</param>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Save(int id, DateTime? date, string show)
    {
        var sale = await Db.PlotSales.Include(s => s.Plot).FirstOrDefaultAsync(s => s.Id == id && s.LayoutId == LayoutId && s.Status != SalesLedger.Cancelled);
        if (sale == null) return NotFound();
        if (!ModelState.IsValid || date?.Year < 2000) TempData["Error"] = "Please check the registration date.";
        else if (date > DateTime.Today) TempData["Error"] = "The registration date cannot be in the future.";
        else
        {
            sale.RegistrationDate = date?.Date;
            await Db.SaveChangesAsync();
            TempData["Message"] = date == null ? $"Registration date of plot {sale.Plot.Label} removed." : $"Registration date of plot {sale.Plot.Label} saved.";
        }
        return RedirectToAction(nameof(Index), new { show });
    }
}
