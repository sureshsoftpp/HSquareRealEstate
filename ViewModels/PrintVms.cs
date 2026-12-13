using HSquare.Web.Data;
using HSquare.Web.Models;

namespace HSquare.Web.ViewModels;

/// <summary>The Print / PDF / WhatsApp buttons above a printable page (Views/Shared/_PrintActions.cshtml).</summary>
public class PrintActions
{
    /// <summary>PDF title and file name, without extension.</summary>
    public string Title { get; set; }
    public string FileName { get; set; }
    public Customer Customer { get; set; }
    /// <summary>Text for the customer's WhatsApp chat.</summary>
    public string Message { get; set; }
    public string BackUrl { get; set; }
}

/// <summary>Customer statement for the selected layout.</summary>
public class CustomerStatement
{
    public Customer Customer { get; set; }
    public string LayoutName { get; set; }
    public SaleTotals Totals { get; set; }
    /// <summary>All receipts and refunds of the customer in the layout, oldest first.</summary>
    public List<CustomerTransaction> Receipts { get; set; } = new();
    public List<PlotDues> Dues { get; set; } = new();

    /// <summary>Active plots, and cancelled ones with money held or refunded.</summary>
    public List<SaleLine> Plots => Totals.Lines.Where(l => l.Active || l.Paid != 0 || l.Refunded != 0).ToList();
    public decimal Received => Receipts.Sum(r => r.Amount);
    /// <summary>Received, but not for a plot the customer holds now (cancelled allotment, or a receipt without a plot). It does not reduce the balance.</summary>
    public decimal ForOtherPlots => Received - Totals.Paid;
    public decimal Overdue => Dues.Sum(d => d.Overdue);
    public List<(PlotDues Plot, DueItem Item)> Unpaid => Dues.SelectMany(d => d.Items.Where(i => i.Balance > 0 && i.DueDate != null).Select(i => (d, i))).OrderBy(x => x.i.DueDate).ToList();
}
