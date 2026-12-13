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
    private readonly AppDbContext _db;
    private readonly IWebHostEnvironment _env;
    public SiteController(AppDbContext db, IWebHostEnvironment env) { _db = db; _env = env; }

    [HttpGet("/")]
    public async Task<IActionResult> Index() => View(await SiteData.ProjectsAsync(_db));

    [HttpGet("/our-projects")]
    public async Task<IActionResult> Projects() => View(await SiteData.ProjectsAsync(_db));

    [HttpGet("/our-projects/{id:int}")]
    public async Task<IActionResult> Details(int id)
    {
        var project = (await SiteData.ProjectsAsync(_db, id)).FirstOrDefault();
        return project == null ? NotFoundPage() : View(project);
    }

    /// <summary>The layout drawing as a picture. The staff copy (LayoutPlan/Image) still needs a login.</summary>
    [HttpGet("/our-projects/{id:int}/layout")]
    public async Task<IActionResult> Drawing(int id)
    {
        var full = UploadedFiles.Find(_env, "plans", await SiteData.PlanPathAsync(_db, id));
        if (full == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=3600";
        return PhysicalFile(full, UploadedFiles.ContentType(full));
    }

    [HttpGet("/about-us")]
    public async Task<IActionResult> About() => View(await SiteData.ProjectsAsync(_db));

    [HttpGet("/contact-us")]
    public async Task<IActionResult> Contact(int? project) => await ContactPage(new EnquiryForm { LayoutId = project });

    [HttpPost("/contact-us"), ValidateAntiForgeryToken, EnableRateLimiting("enquiry")]
    public async Task<IActionResult> Contact(EnquiryForm form)
    {
        if (!ModelState.IsValid) return await ContactPage(form);
        if (string.IsNullOrEmpty(form.Website))
        {
            // The project comes from the browser: keep it only when it is on the public website.
            var layout = form.LayoutId == null ? null : await SiteData.Visible(_db).Where(l => l.Id == form.LayoutId).Select(l => new { l.Id, l.Name }).FirstOrDefaultAsync();
            _db.Enquiries.Add(new Enquiry
            {
                Name = form.Name.Trim(), Mobile = form.Mobile.Trim(), Email = form.Email?.Trim(), Message = form.Message?.Trim(),
                LayoutId = layout?.Id, LayoutName = layout?.Name
            });
            await _db.SaveChangesAsync();
        }
        TempData["EnquirySent"] = true;
        return RedirectToAction(nameof(Contact));
    }

    private async Task<IActionResult> ContactPage(EnquiryForm form)
    {
        ViewBag.Projects = await SiteData.ProjectsAsync(_db);
        return View("Contact", form);
    }

    private IActionResult NotFoundPage()
    {
        Response.StatusCode = StatusCodes.Status404NotFound;
        return View("Missing");
    }
}
