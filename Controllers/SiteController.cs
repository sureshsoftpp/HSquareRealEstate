using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>The public website: open to everyone, no login. Reads only through SiteData.</summary>
[AllowAnonymous]
public class SiteController : Controller
{
    private const int PageSize = 48;
    private readonly AppDbContext _db;
    public SiteController(AppDbContext db) { _db = db; }

    [HttpGet("/")]
    public async Task<IActionResult> Index() => View(await SiteData.LayoutsAsync(_db));

    [HttpGet("/our-layouts")]
    public async Task<IActionResult> Layouts() => View(await SiteData.LayoutsAsync(_db));

    [HttpGet("/our-layouts/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var layout = (await SiteData.LayoutsAsync(_db, id)).FirstOrDefault();
        return layout == null ? NotFoundPage() : View(layout);
    }

    [HttpGet("/available-plots")]
    public async Task<IActionResult> Plots(int? layout, string facing, string sort, int p = 1)
    {
        var layouts = await SiteData.LayoutsAsync(_db);
        var free = layouts.SelectMany(l => l.Plots).Where(x => x.Group == SiteData.Available).ToList();
        var facings = free.Select(x => x.Facing).Where(f => !string.IsNullOrEmpty(f)).Distinct().OrderBy(f => f).ToList();

        if (layout.HasValue) free = free.Where(x => x.LayoutId == layout).ToList();
        if (!string.IsNullOrEmpty(facing)) free = free.Where(x => x.Facing == facing).ToList();
        // Plots without a price come last when sorting by price.
        if (sort == "price") free = free.OrderBy(x => x.Price ?? decimal.MaxValue).ToList();
        else if (sort == "price-desc") free = free.OrderByDescending(x => x.Price ?? -1).ToList();
        else if (sort == "size") free = free.OrderByDescending(x => x.AreaSqFt ?? (x.Cent ?? 0) * 435.6m).ToList();

        var pages = Math.Max(1, (free.Count + PageSize - 1) / PageSize);
        p = Math.Clamp(p, 1, pages);
        return View(new AvailablePlotsVm
        {
            Layouts = layouts, Facings = facings, Total = free.Count, Page = p, Pages = pages, LayoutId = layout, Facing = facing, Sort = sort,
            Plots = free.Skip((p - 1) * PageSize).Take(PageSize).ToList()
        });
    }

    [HttpGet("/about-us")]
    public async Task<IActionResult> About() => View(await SiteData.LayoutsAsync(_db));

    [HttpGet("/contact-us")]
    public async Task<IActionResult> Contact(int? layout, int? plot)
    {
        var form = new EnquiryForm { LayoutId = layout, PlotId = plot };
        return await ContactPage(form);
    }

    [HttpPost("/contact-us"), ValidateAntiForgeryToken, EnableRateLimiting("enquiry")]
    public async Task<IActionResult> Contact(EnquiryForm form)
    {
        if (!ModelState.IsValid) return await ContactPage(form);
        if (string.IsNullOrEmpty(form.Website))
        {
            // The layout and plot come from the browser: keep them only when they are on the public website.
            var plot = form.PlotId == null ? null : await _db.Plots.AsNoTracking().Where(x => x.Id == form.PlotId && x.Layout.IsActive && x.Layout.ShowOnWebsite)
                .Select(x => new { x.Id, x.LayoutId, x.PlotNo, x.PlotCode }).FirstOrDefaultAsync();
            var layoutId = plot?.LayoutId ?? form.LayoutId;
            var layout = layoutId == null ? null : await SiteData.Visible(_db).Where(l => l.Id == layoutId).Select(l => new { l.Id, l.Name }).FirstOrDefaultAsync();
            _db.Enquiries.Add(new Enquiry
            {
                Name = form.Name.Trim(), Mobile = form.Mobile.Trim(), Email = form.Email?.Trim(), Message = form.Message?.Trim(),
                LayoutId = layout?.Id, LayoutName = layout?.Name, PlotId = plot?.Id, PlotLabel = plot == null ? null : string.IsNullOrWhiteSpace(plot.PlotNo) ? plot.PlotCode : plot.PlotNo
            });
            await _db.SaveChangesAsync();
        }
        TempData["EnquirySent"] = true;
        return RedirectToAction(nameof(Contact));
    }

    private async Task<IActionResult> ContactPage(EnquiryForm form)
    {
        var layouts = await SiteData.LayoutsAsync(_db);
        var plot = form.PlotId == null ? null : layouts.SelectMany(l => l.Plots).FirstOrDefault(x => x.Id == form.PlotId);
        form.PlotId = plot?.Id;
        if (plot != null) form.LayoutId = plot.LayoutId;
        ViewBag.Layouts = layouts;
        ViewBag.Plot = plot;
        return View("Contact", form);
    }

    private IActionResult NotFoundPage()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("Missing");
    }
}
