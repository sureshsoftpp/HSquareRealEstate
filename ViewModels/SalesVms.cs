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
    /// <summary>Due dates of the active plots.</summary>
    public List<PlotDues> Dues { get; set; } = new();
}

// ---------------------------------------------------------------- Payment Dues

public class DuesPage
{
    public const string Overdue = "overdue", Coming = "coming", All = "all";
    public const int ComingDays = 30;
    public string Show { get; set; }
    public List<PlotDues> Plots { get; set; } = new();
    public DateTime Today { get; set; } = DateTime.Today;

    /// <summary>Overdue plots per customer, the longest overdue first.</summary>
    public List<List<PlotDues>> OverdueCustomers => Plots.Where(p => p.Overdue > 0).GroupBy(p => p.Customer.Id)
        .Select(g => g.OrderBy(p => p.OverdueSince).ToList()).OrderBy(g => g[0].OverdueSince).ThenByDescending(g => g.Sum(p => p.Overdue)).ToList();

    public List<(PlotDues Plot, DueItem Item)> ComingItems => DueLedger.Coming(Plots, ComingDays);
}

/// <summary>Posted payment plan of one plot.</summary>
public class PlanForm
{
    public List<PlanLine> Lines { get; set; } = new();
}

public class PlanLine
{
    public DateTime? DueDate { get; set; }
    public decimal? Amount { get; set; }
    [StringLength(200)] public string Remarks { get; set; }
}

/// <summary>Posted header + detail of a mapping.</summary>
public class MappingForm
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public DateTime MappingDate { get; set; } = DateTime.Today;
    public DateTime? AgreementStart { get; set; }
    public DateTime? AgreementEnd { get; set; }
    [StringLength(500)]
    public string Remarks { get; set; }
    public List<MappingLine> Lines { get; set; } = new();
    /// <summary>New agreement files to add.</summary>
    public List<IFormFile> Files { get; set; } = new();
    /// <summary>New mappings only: the website enquiry that is converted.</summary>
    public int? EnquiryId { get; set; }
    /// <summary>New mappings only: CustomerId 0 means the customer in NewCustomer is added with the booking.</summary>
    public NewCustomer NewCustomer { get; set; } = new();
}

/// <summary>Customer created together with the booking. The other details are entered later in Customer Master.</summary>
public class NewCustomer
{
    [StringLength(150, ErrorMessage = "The customer name is too long.")] public string Name { get; set; }
    [StringLength(100, ErrorMessage = "The mobile number is too long.")] public string Mobile { get; set; }
    [StringLength(500, ErrorMessage = "The address is too long (max 500 characters).")] public string Address { get; set; }
    public int? BrokerId { get; set; }
    /// <summary>Direct customers only (Lists.LeadSources). From a website enquiry it is always Website.</summary>
    [StringLength(100)] public string LeadSource { get; set; }
}

/// <summary>What became of a converted enquiry.</summary>
public class EnquiryBooking
{
    public int CustomerId { get; set; }
    public string CustomerName { get; set; }
    public string LayoutName { get; set; }
    /// <summary>For example "5, 6 (cancelled)".</summary>
    public string Plots { get; set; }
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
    /// <summary>Sold or registered: Cent, SaleType, SaleRate and SaleAmount are shown as saved and cannot be changed.</summary>
    public bool Locked { get; set; }
    public string SaleType { get; set; }
    public decimal? SaleRate { get; set; }
    public decimal SaleAmount { get; set; }
}

// ---------------------------------------------------------------- Registration

public class RegistrationRow
{
    public SaleLine Line { get; set; }
    public Customer Customer { get; set; }
    /// <summary>Fully paid but not registered yet.</summary>
    public bool Ready => !Line.Registered && Line.Status == SalesLedger.Sold;
}

public class RegistrationPage
{
    public const string All = "all", Ready = "ready", Done = "registered";
    public string Show { get; set; }
    public List<RegistrationRow> Rows { get; set; } = new();
    public List<RegistrationRow> Filter(string show) => Rows.Where(r => show switch
    {
        Ready => r.Ready,
        Done => r.Line.Registered,
        _ => true
    }).ToList();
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
    /// <summary>New receipts only: when the customer pays next. Empty = keep what is set now.</summary>
    public DateTime? NextDate { get; set; }
    /// <summary>Empty = the whole pending amount.</summary>
    public decimal? NextAmount { get; set; }
}

/// <summary>One receipt ready to print, with the position of the plot right after this payment.</summary>
public class ReceiptPrint
{
    public CustomerTransaction Receipt { get; set; }
    public string LayoutName { get; set; }
    /// <summary>Sale amount, or null when the plot is no longer allotted to this customer (no balance is printed then).</summary>
    public decimal? SaleAmount { get; set; }
    /// <summary>Receipts for the plot up to and including this one, refunds deducted.</summary>
    public decimal PaidSoFar { get; set; }
    public decimal Balance => Math.Max(0, (SaleAmount ?? 0) - PaidSoFar);
    public bool IsRefund => Receipt.Amount < 0;
    /// <summary>The cancelled booking a refund was paid for, or null.</summary>
    public PlotSale Cancelled { get; set; }
}

public class ReceiptLine
{
    [StringLength(100)] public string ReceiptCode { get; set; }
    [StringLength(100)] public string TransactionType { get; set; }
    [StringLength(100)] public string PaymentMode { get; set; }
    [StringLength(100)] public string ReferenceUtr { get; set; }
    public decimal? Amount { get; set; }
    [StringLength(150)] public string ReceivedBy { get; set; }
    /// <summary>The partner who keeps the money. Null = joint fund.</summary>
    public int? PartnerId { get; set; }
    [StringLength(500)] public string Remarks { get; set; }
}
