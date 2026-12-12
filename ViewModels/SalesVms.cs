using System.ComponentModel.DataAnnotations;
using HSquare.Web.Data;
using HSquare.Web.Models;

namespace HSquare.Web.ViewModels;

// ---------------------------------------------------------------- Customer Master

/// <summary>A customer with the amounts of the selected layout.</summary>
public class CustomerRow
{
    public Customer Customer { get; set; }
    public SaleTotals Totals { get; set; }
    /// <summary>Receipts of the selected layout (details page only).</summary>
    public List<CustomerTransaction> Receipts { get; set; } = new();
}

// ---------------------------------------------------------------- Customer and Plot Mapping

public class MappingRow
{
    public CustomerPlotMapping Mapping { get; set; }
    public SaleTotals Totals { get; set; }
}

/// <summary>Posted header + detail of a mapping.</summary>
public class MappingForm
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public DateTime MappingDate { get; set; } = DateTime.Today;
    [StringLength(500)]
    public string Remarks { get; set; }
    public List<MappingLine> Lines { get; set; } = new();
}

public class MappingLine
{
    public int PlotId { get; set; }
    /// <summary>PlotSale.CentBased or PlotSale.FixedAmount.</summary>
    public string CalculationType { get; set; }
    public decimal? RatePerCent { get; set; }
    public decimal? Amount { get; set; }
}

/// <summary>A plot as offered / shown in the mapping detail grid.</summary>
public class MappingPlot
{
    public int Id { get; set; }
    public string Label { get; set; }
    public string Name { get; set; }
    public decimal? Cent { get; set; }
    public decimal? Rate { get; set; }
    public decimal Paid { get; set; }
    public string Status { get; set; }
    /// <summary>Set when the plot is already saved on this mapping.</summary>
    public int? SaleId { get; set; }
}

// ---------------------------------------------------------------- Customer Transactions

/// <summary>Posted header (date, customer, plot) + detail (one or more payments).</summary>
public class ReceiptForm
{
    public int Id { get; set; }
    public DateTime Date { get; set; } = DateTime.Today;
    public int CustomerId { get; set; }
    public int PlotId { get; set; }
    public List<ReceiptLine> Lines { get; set; } = new();
}

public class ReceiptLine
{
    [StringLength(100)] public string ReceiptCode { get; set; }
    [StringLength(100)] public string TransactionType { get; set; }
    [StringLength(100)] public string PaymentMode { get; set; }
    [StringLength(100)] public string ReferenceUtr { get; set; }
    public decimal? Amount { get; set; }
    [StringLength(150)] public string ReceivedBy { get; set; }
    [StringLength(500)] public string Remarks { get; set; }
}
