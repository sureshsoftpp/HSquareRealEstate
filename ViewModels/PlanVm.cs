namespace HSquare.Web.ViewModels;

/// <summary>One plot as shown on the dashboard grid and the layout plan (hover popup / details panel).</summary>
public class PlanPlot
{
    public int Id { get; set; }
    public string Label { get; set; }
    public string PlotCode { get; set; }
    public string PlotNo { get; set; }
    public string Block { get; set; }
    public string PlotType { get; set; }
    public decimal AreaSqFt { get; set; }
    public string Facing { get; set; }
    public string PlotName { get; set; }
    public decimal? Cent { get; set; }
    public decimal? RatePerCent { get; set; }
    public decimal? RefPrice { get; set; }
    public string Status { get; set; }
    public string Group { get; set; }
    /// <summary>JSON outline [[x,y],...] (fractions of the plan image), or null when not marked on the plan.</summary>
    public string Shape { get; set; }

    // Customer / sale details. For a broker these are filled only for the broker's own customers.
    public int? MappingId { get; set; }
    public int? CustomerId { get; set; }
    public string CustomerName { get; set; }
    public string Mobile { get; set; }
    public string BrokerName { get; set; }
    public decimal? SalePrice { get; set; }
    public DateTime? SaleDate { get; set; }
    public decimal Collected { get; set; }
    public decimal? Balance => SalePrice.HasValue ? SalePrice - Collected : null;
    public bool IsOwn { get; set; }
}

public class PlanViewerVm
{
    public int LayoutId { get; set; }
    public string LayoutName { get; set; }
    public string ImageUrl { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }
    public string ZonesJson { get; set; } = "[]";
    public List<PlanPlot> Plots { get; set; } = new();
    public bool CanManage { get; set; }      // Admin / Accountant: action buttons in the details panel
    public bool CanMap { get; set; }         // Admin: link to the Plan Mapper
    public bool IsBroker { get; set; }
    public int MappedCount => Plots.Count(p => p.Shape != null);
}
