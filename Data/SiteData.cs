using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>
/// Everything the public website may read. Only active layouts marked "Show on website", and only the listed columns:
/// no customers, sale amounts, receipts, owner or cost details are ever selected here.
/// </summary>
public static class SiteData
{
    public const string Available = "Available";
    public const string Booked = "Booked";
    public const string Sold = "Sold";
    public const string NotAvailable = "Not available";

    public static string PublicStatus(string status) => Lists.PlotGroup(status) switch
    {
        "Available" => Available,
        "Advance / Booked" or "In Progress" => Booked,
        "Sold" => Sold,
        _ => NotAvailable
    };

    public static IQueryable<PropertyLayout> Visible(AppDbContext db) => db.PropertyLayouts.AsNoTracking().Where(l => l.IsActive && l.ShowOnWebsite);

    public static async Task<List<PublicLayout>> LayoutsAsync(AppDbContext db, int? id = null)
    {
        var visible = id.HasValue ? Visible(db).Where(l => l.Id == id) : Visible(db);
        var layouts = await visible.OrderBy(l => l.Name).Select(l => new PublicLayout
        {
            Id = l.Id, Name = l.Name, Location = l.Location, About = l.WebsiteText, MapLocation = l.MapLocation,
            PlanImagePath = l.PlanImagePath, Width = l.PlanWidth ?? 0, Height = l.PlanHeight ?? 0, Zones = l.PlanZones, PlanUpdatedOn = l.PlanUpdatedOn
        }).ToListAsync();

        var ids = layouts.Select(l => l.Id).ToList();
        var plots = (await db.Plots.AsNoTracking().Where(p => ids.Contains(p.LayoutId)).Select(p => new
        {
            p.Id, p.LayoutId, p.PlotCode, p.PlotNo, p.PlotName, p.Block, p.PlotType, p.Dimensions, p.AreaSqFt, p.Cent, p.Facing, p.RoadWidthFt, p.RatePerCent, p.Status, p.PlanShape
        }).ToListAsync()).ToLookup(p => p.LayoutId);

        foreach (var l in layouts)
            l.Plots = plots[l.Id].Select(p =>
            {
                var group = PublicStatus(p.Status);
                return new PublicPlot
                {
                    Id = p.Id, LayoutId = l.Id, LayoutName = l.Name, Label = string.IsNullOrWhiteSpace(p.PlotNo) ? p.PlotCode : p.PlotNo, Name = p.PlotName,
                    Block = p.Block, Type = p.PlotType, Dimensions = p.Dimensions, AreaSqFt = p.AreaSqFt > 0 ? p.AreaSqFt : null, Cent = p.Cent > 0 ? p.Cent : null,
                    Facing = p.Facing, RoadWidthFt = p.RoadWidthFt, Group = group, Shape = string.IsNullOrWhiteSpace(p.PlanShape) ? null : p.PlanShape,
                    Price = group == Available && p.Cent > 0 && p.RatePerCent > 0 ? Math.Round(p.Cent.Value * p.RatePerCent.Value, 0, MidpointRounding.AwayFromZero) : null
                };
            }).OrderBy(p => PlanData.NaturalKey(p.Label)).ToList();
        return layouts;
    }
}
