namespace HSquare.Web.ViewModels;

public class DashboardVm
{
    public string LayoutName { get; set; }
    public string LayoutLocation { get; set; }

    public decimal TotalPlotSaleValue { get; set; }
    public decimal CustomerCollections { get; set; }       // Total Income
    public decimal OwnerPayments { get; set; }
    public decimal TotalExpenses { get; set; }             // Expenses page only; all costs together are in Reports and Partnership
    public decimal OutstandingFromCustomers { get; set; } // pending amount of all active plots
    public decimal OverdueAmount { get; set; }            // late by the payment plans / agreement end dates
    public int OverdueCustomers { get; set; }
    /// <summary>Cancelled bookings with money still to return to the customer.</summary>
    public List<HSquare.Web.Data.SaleLine> Refunds { get; set; } = new();
    /// <summary>Plots with money still to come: late ones first, then by next due date, plots without a date last.</summary>
    public List<HSquare.Web.Data.PlotDues> NextDues { get; set; } = new();
    public const int NextDuesShown = 8;
    public const int AlertDays = 7;
    /// <summary>Payments due from today up to AlertDays ahead.</summary>
    public List<(HSquare.Web.Data.PlotDues Plot, HSquare.Web.Data.DueItem Item)> Coming { get; set; } = new();
    public decimal OwnerPrice { get; set; }                // Land Cost of Layout Master; 0 = not entered
    public decimal OwnerPaymentBalance => OwnerPrice - OwnerPayments;
    public decimal FinanceReceived { get; set; }
    public decimal FinanceReturned { get; set; }
    public decimal FinanceNetHeld => FinanceReceived - FinanceReturned;
    public decimal CommissionTotal { get; set; }
    public decimal CommissionPaid { get; set; }

    public List<PlanPlot> Plots { get; set; } = new();
}

/// <summary>Plan / Grid View of the selected layout.</summary>
public class LayoutViewVm
{
    public string LayoutName { get; set; }
    public string LayoutLocation { get; set; }
    /// <summary>"all" or a plot status group (Lists.PlotGroup).</summary>
    public string Filter { get; set; }
    public List<PlanPlot> Plots { get; set; } = new();

    /// <summary>Layout plan (null when no plan image has been uploaded for this layout).</summary>
    public PlanViewerVm Plan { get; set; }
}
