using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>Builds the per-plot status / customer / collection data for the dashboard grid and the layout plan.</summary>
public static class PlanData
{
    /// <param name="brokerId">When set (broker portal), customer and money details are returned only for that broker's own customers.</param>
    public static async Task<List<PlanPlot>> BuildAsync(AppDbContext db, int layoutId, int? brokerId = null)
    {
        var plots = await db.Plots.AsNoTracking().Where(p => p.LayoutId == layoutId).ToListAsync();
        var customers = await db.Customers.AsNoTracking().Where(c => c.LayoutId == layoutId).Include(c => c.Broker).ToListAsync();
        var sales = await db.PlotSales.AsNoTracking().Where(s => s.LayoutId == layoutId && s.Status != "Cancelled").ToListAsync();
        var collected = (await db.CustomerTransactions.AsNoTracking().Where(t => t.LayoutId == layoutId && t.PlotId != null)
            .GroupBy(t => t.PlotId).Select(g => new { PlotId = g.Key, Amount = g.Sum(t => t.Amount) }).ToListAsync())
            .ToDictionary(x => x.PlotId.Value, x => x.Amount);

        return plots.Select(p =>
        {
            var sale = sales.Where(s => s.PlotId == p.Id).OrderByDescending(s => s.SaleDate).FirstOrDefault();
            var cust = (sale != null ? customers.FirstOrDefault(c => c.Id == sale.CustomerId) : null) ?? customers.FirstOrDefault(c => c.PlotId == p.Id);
            var item = new PlanPlot
            {
                Id = p.Id, Label = p.Label, PlotCode = p.PlotCode, PlotNo = p.PlotNo, Block = p.Block, PlotType = p.PlotType,
                AreaSqFt = p.AreaSqFt, Facing = p.Facing, RatePerSqFt = p.RatePerSqFt, RefPrice = p.ReferencePrice,
                Status = string.IsNullOrEmpty(p.Status) ? "Available" : p.Status,
                Group = Lists.PlotGroup(p.Status),
                Shape = string.IsNullOrWhiteSpace(p.PlanShape) ? null : p.PlanShape,
            };
            var visible = cust != null && (brokerId == null || cust.BrokerId == brokerId);
            if (visible)
            {
                item.CustomerId = cust.Id;
                item.CustomerName = cust.Name;
                item.Mobile = cust.Mobile;
                item.BrokerName = cust.Broker?.Name ?? "Direct Customer";
                item.SalePrice = sale?.NegotiatedPrice;
                item.SaleDate = sale?.SaleDate;
                item.Collected = collected.TryGetValue(p.Id, out var amt) ? amt : 0;
                item.IsOwn = brokerId != null;
            }
            return item;
        }).OrderBy(t => t.Block).ThenBy(t => NaturalKey(t.Label)).ThenBy(t => t.PlotCode).ToList();
    }

    public static PlanViewerVm Viewer(PropertyLayout layout, List<PlanPlot> plots, string imageUrl) => new()
    {
        LayoutId = layout.Id,
        LayoutName = layout.Name,
        ImageUrl = imageUrl,
        Width = layout.PlanWidth ?? 0,
        Height = layout.PlanHeight ?? 0,
        ZonesJson = string.IsNullOrWhiteSpace(layout.PlanZones) ? "[]" : layout.PlanZones,
        Plots = plots,
    };

    /// <summary>"2" before "10": pad digit runs so plot numbers sort naturally.</summary>
    public static string NaturalKey(string s) =>
        System.Text.RegularExpressions.Regex.Replace(s ?? "", @"\d+", m => m.Value.PadLeft(8, '0'));
}
