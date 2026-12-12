namespace HSquare.Web.ViewModels;

public class DashboardVm
{
    public string LayoutName { get; set; }
    public string LayoutLocation { get; set; }

    // Plot status groups (Lists.PlotGroup)
    public int TotalPlots { get; set; }
    public int AvailablePlots { get; set; }
    public int AdvanceBookedPlots { get; set; }
    public int InProgressPlots { get; set; }
    public int SoldPlots { get; set; }
    public int OnHoldPlots { get; set; }
    public decimal SoldPercent => TotalPlots == 0 ? 0 : Math.Round(SoldPlots * 100m / TotalPlots, 1);

    public decimal TotalPlotSaleValue { get; set; }
    public decimal CustomerCollections { get; set; }       // Total Income
    public decimal OwnerPayments { get; set; }
    public decimal TotalExpenses { get; set; }
    public decimal NetCollectionsAfterExpenses => CustomerCollections - TotalExpenses;
    public decimal OutstandingFromCustomers { get; set; } // pending amount of all active plots
    public decimal OwnerAgreementValue { get; set; }
    public decimal OwnerPaymentBalance => OwnerAgreementValue - OwnerPayments;
    public decimal FinanceReceived { get; set; }
    public decimal FinanceReturned { get; set; }
    public decimal FinanceNetHeld => FinanceReceived - FinanceReturned;
    public decimal CommissionTotal { get; set; }
    public decimal CommissionPaid { get; set; }

    public List<PlanPlot> Plots { get; set; } = new();

    /// <summary>Layout plan (null when no plan image has been uploaded for this layout).</summary>
    public PlanViewerVm Plan { get; set; }
}
