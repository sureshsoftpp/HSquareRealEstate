using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>
/// Everything the public website may read: only layouts marked "Show on website", and only the columns listed here.
/// No plans, plot lists, prices, customers, sale amounts, receipts, owner or cost details are ever selected.
/// </summary>
public static class SiteData
{
    /// <summary>Active layouts, and completed projects even after staff have made them inactive.</summary>
    public static IQueryable<PropertyLayout> Visible(AppDbContext db) =>
        db.PropertyLayouts.AsNoTracking().Where(l => l.ShowOnWebsite && (l.IsActive || l.ProjectStage == Lists.Completed));

    public static async Task<List<PublicProject>> ProjectsAsync(AppDbContext db, int? id = null)
    {
        var visible = id.HasValue ? Visible(db).Where(l => l.Id == id) : Visible(db);
        var projects = await visible.OrderBy(l => l.Name).Select(l => new PublicProject
        {
            Id = l.Id, Name = l.Name, Location = l.Location, Address = l.Address, Stage = l.ProjectStage ?? Lists.Ongoing,
            ApprovalNo = l.ApprovalNo, Amenities = l.Amenities, About = l.WebsiteText, MapLocation = l.MapLocation, PlotCount = l.Plots.Count
        }).ToListAsync();

        // "Available" is decided by the same rule as on the staff dashboard.
        var ids = projects.Select(p => p.Id).ToList();
        var counts = await db.Plots.AsNoTracking().Where(p => ids.Contains(p.LayoutId)).GroupBy(p => new { p.LayoutId, p.Status })
            .Select(g => new { g.Key.LayoutId, g.Key.Status, Count = g.Count() }).ToListAsync();
        foreach (var p in projects)
            p.AvailableCount = counts.Where(c => c.LayoutId == p.Id && Lists.PlotGroup(c.Status) == "Available").Sum(c => c.Count);
        return projects;
    }
}
