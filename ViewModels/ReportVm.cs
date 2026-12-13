using HSquare.Web.Models;

namespace HSquare.Web.ViewModels;
public class ReportFilter
{
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string Type { get; set; } = "All";      // All | Income | Expense
    public string Category { get; set; }
    public string Mode { get; set; }
    public int? CustomerId { get; set; }
    public string Search { get; set; }
    public bool WithoutOwner { get; set; }          // leave owner (land) payments out of the expense side
}

public class ReportRow
{
    public DateTime Date { get; set; }
    public string Kind { get; set; }                // Income | Expense
    public string Category { get; set; }
    public string Party { get; set; }
    public string Mode { get; set; }
    public string Reference { get; set; }
    public string Remarks { get; set; }
    public decimal Income { get; set; }
    public decimal Expense { get; set; }
}

public class CategoryTotal
{
    public string Kind { get; set; }
    public string Category { get; set; }
    public decimal Total { get; set; }
}

public class MonthTotal
{
    public string Month { get; set; }
    public decimal Income { get; set; }
    public decimal Expense { get; set; }
    public decimal Net => Income - Expense;
}

public class ReportVm
{
    public ReportFilter Filter { get; set; } = new ReportFilter();
    public List<ReportRow> Rows { get; set; } = new List<ReportRow>();
    public List<CategoryTotal> ByCategory { get; set; } = new List<CategoryTotal>();
    public List<MonthTotal> ByMonth { get; set; } = new List<MonthTotal>();
    public List<Customer> Customers { get; set; } = new List<Customer>();
    public List<string> Categories { get; set; } = new List<string>();

    public decimal TotalIncome => Rows.Sum(r => r.Income);
    public decimal TotalExpense => Rows.Sum(r => r.Expense);
    public decimal Net => TotalIncome - TotalExpense;
}
