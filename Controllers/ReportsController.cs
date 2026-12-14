using System.Globalization;
using System.Net;
using System.Text;
using HSquare.Web.Data;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.Finance)]
public class ReportsController : Controller
{
    private const string OwnerCategory = "Owner Payment (Land)", CommissionCategory = "Agent Commission", ExtraCategory = "Extra Paid on Loans";
    private readonly AppDbContext _db;
    public ReportsController(AppDbContext db) { _db = db; }

    // ------------------------------------------------------------ screen
    public async Task<IActionResult> Index(ReportFilter f) => View(await Build(f));

    // ------------------------------------------------------------ exports (same filters as the screen)
    public async Task<IActionResult> ExportCsv(ReportFilter f)
    {
        var vm = await Build(f);
        var inv = CultureInfo.InvariantCulture;
        var sb = new StringBuilder();
        sb.AppendLine("Date,Type,Category,Party,Payment Mode,Reference,Remarks,Income,Expense");
        foreach (var r in vm.Rows)
            sb.AppendLine(string.Join(",", Csv(Fmt.Date(r.Date)), Csv(r.Kind), Csv(r.Category), Csv(r.Party), Csv(r.Mode),
                Csv(r.Reference), Csv(r.Remarks), r.Income.ToString("0.00", inv), r.Expense.ToString("0.00", inv)));
        sb.AppendLine(string.Join(",", "", "", "", "", "", "", "TOTAL", vm.TotalIncome.ToString("0.00", inv), vm.TotalExpense.ToString("0.00", inv)));
        sb.AppendLine(string.Join(",", "", "", "", "", "", "", "NET (Income - Expense)", vm.Net.ToString("0.00", inv), ""));

        var bytes = Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray(); // BOM so Excel reads UTF-8 (₹)
        return File(bytes, "text/csv", FileName("csv"));
    }

    public async Task<IActionResult> ExportExcel(ReportFilter f)
    {
        var vm = await Build(f);
        return File(Encoding.UTF8.GetBytes(BuildHtml(vm, true)), "application/vnd.ms-excel", FileName("xls"));
    }

    public async Task<IActionResult> ExportHtml(ReportFilter f)
    {
        var vm = await Build(f);
        return File(Encoding.UTF8.GetBytes(BuildHtml(vm, false)), "text/html", FileName("html"));
    }

    // ------------------------------------------------------------ all other reports (Data/ReportData.cs): one page and one export for all
    private int LayoutId => int.Parse(HttpContext.Session.GetString("LayoutId") ?? "0");

    /// <param name="id">Key of the report in ReportData.All.</param>
    [HttpGet]
    public async Task<IActionResult> Show(string id, DateTime? from, DateTime? to, string search) =>
        await ReportData.BuildAsync(_db, LayoutId, id, from, to, search) is { } report ? View(report) : NotFound();

    [HttpGet]
    public async Task<IActionResult> Export(string id, string format, DateTime? from, DateTime? to, string search)
    {
        if (await ReportData.BuildAsync(_db, LayoutId, id, from, to, search) is not { } r) return NotFound();
        var name = $"{r.Info.Title.Replace(" ", "")}_{DateTime.Now:yyyyMMdd_HHmm}";
        return format == "csv"
            ? File(Encoding.UTF8.GetPreamble().Concat(Encoding.UTF8.GetBytes(TableCsv(r))).ToArray(), "text/csv", name + ".csv")
            : File(Encoding.UTF8.GetBytes(TableHtml(r)), "application/vnd.ms-excel", name + ".xls");
    }

    /// <summary>A value as a spreadsheet can calculate with it.</summary>
    private static string Plain(object v) => v switch
    {
        null => "",
        DateTime d => Fmt.Date(d),
        IFormattable n => n.ToString(v is decimal ? "0.00#" : null, CultureInfo.InvariantCulture),
        _ => v.ToString()
    };

    /// <summary>Excel shows the date cells as dd-MMM-yyyy; without it the year has two digits.</summary>
    private const string ExcelDate = ".d{white-space:nowrap;mso-number-format:\"dd\\-mmm\\-yyyy\"}";

    private static string TableCsv(ReportTable r)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", r.Columns.Select(c => Csv(c.Title))));
        foreach (var row in r.Rows) sb.AppendLine(string.Join(",", row.Select(v => v is string s ? Csv(s) : Plain(v))));
        sb.AppendLine(string.Join(",", r.Columns.Select((c, i) => c.HasTotal ? Plain(r.Total(i)) : i == 0 ? "TOTAL" : "")));
        return sb.ToString();
    }

    private static string TableHtml(ReportTable r)
    {
        static string H(string s) => WebUtility.HtmlEncode(s ?? "");
        // mso-number-format "\@" keeps text as text: mobile numbers and plot numbers stay as they are, and nothing is run as a formula.
        static string Cell(object v, bool right) => $"<td{(right ? " class=\"r\"" : v is string ? " class=\"s\"" : v is DateTime ? " class=\"d\"" : "")}>{H(Plain(v))}</td>";
        var sb = new StringBuilder("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><style>td,th{border:1px solid #999;vertical-align:top}th{background:#222;color:#fff}.r{text-align:right}.s{mso-number-format:\"\\@\"}" + ExcelDate + ".t td{font-weight:bold;background:#eee}</style></head><body>");
        sb.Append($"<h2>{H(r.Info.Title)} Report</h2><div>{H(r.LayoutName)}</div><div>{H(r.Period)}</div>");
        if (!string.IsNullOrEmpty(r.Search)) sb.Append($"<div>Search: {H(r.Search)}</div>");
        sb.Append("<br/><table><tr>").Append(string.Concat(r.Columns.Select(c => $"<th>{H(c.Title)}</th>"))).Append("</tr>");
        foreach (var row in r.Rows) sb.Append("<tr>").Append(string.Concat(row.Select((v, i) => Cell(v, r.Columns[i].Right)))).Append("</tr>");
        sb.Append("<tr class=\"t\">").Append(string.Concat(r.Columns.Select((c, i) => c.HasTotal ? Cell(r.Total(i), true) : i == 0 ? "<td>TOTAL</td>" : "<td></td>"))).Append("</tr></table></body></html>");
        return sb.ToString();
    }

    // ------------------------------------------------------------ Income and Expense: query
    private async Task<ReportVm> Build(ReportFilter f)
    {
        f ??= new ReportFilter();
        if (string.IsNullOrWhiteSpace(f.Type)) f.Type = "All";
        var layoutId = int.Parse(HttpContext.Session.GetString("LayoutId") ?? "0");
        var rows = new List<ReportRow>();

        // Income = every customer transaction (receipts positive, refunds negative)
        if (f.Type != "Expense")
        {
            var q = _db.CustomerTransactions.AsNoTracking().Where(t => t.LayoutId == layoutId).Include(t => t.Customer).AsQueryable();
            if (f.From.HasValue) q = q.Where(t => t.Date >= f.From.Value);
            if (f.To.HasValue) q = q.Where(t => t.Date <= f.To.Value);
            if (!string.IsNullOrEmpty(f.Mode)) q = q.Where(t => t.PaymentMode == f.Mode);
            if (f.CustomerId.HasValue) q = q.Where(t => t.CustomerId == f.CustomerId.Value);

            foreach (var t in await q.ToListAsync())
                rows.Add(new ReportRow
                {
                    Date = t.Date, Kind = "Income", Category = t.TransactionType, Party = t.Customer?.Name,
                    Mode = t.PaymentMode, Reference = Join(t.ReceiptCode, t.ReferenceUtr), Remarks = t.Remarks, Income = t.Amount
                });
        }

        // Expenses (not shown when filtering by a customer). Without filters the totals are those of Partners (PartnerLedger).
        if (f.Type != "Income" && !f.CustomerId.HasValue)
        {
            var q = _db.Expenses.AsNoTracking().Where(e => e.LayoutId == layoutId).AsQueryable();
            if (f.From.HasValue) q = q.Where(e => e.Date >= f.From.Value);
            if (f.To.HasValue) q = q.Where(e => e.Date <= f.To.Value);
            if (!string.IsNullOrEmpty(f.Mode)) q = q.Where(e => e.PaymentMode == f.Mode);

            foreach (var e in await q.ToListAsync())
                rows.Add(new ReportRow
                {
                    Date = e.Date, Kind = "Expense", Category = e.Category, Party = e.Vendor, Mode = e.PaymentMode,
                    Reference = Join(e.ExpenseCode, e.ReferenceBillNo), Remarks = Join(e.Description, e.Remarks), Expense = e.Amount
                });

            var cq = _db.BrokerCommissionPayments.AsNoTracking().Where(p => p.LayoutId == layoutId);
            if (f.From.HasValue) cq = cq.Where(p => p.Date >= f.From.Value);
            if (f.To.HasValue) cq = cq.Where(p => p.Date <= f.To.Value);
            if (!string.IsNullOrEmpty(f.Mode)) cq = cq.Where(p => p.PaymentMode == f.Mode);
            foreach (var p in await cq.Include(p => p.BrokerCommission.Broker).Include(p => p.BrokerCommission.Customer).Include(p => p.BrokerCommission.Plot).ToListAsync())
                rows.Add(new ReportRow
                {
                    Date = p.Date, Kind = "Expense", Category = CommissionCategory, Party = p.BrokerCommission.Broker?.Name, Mode = p.PaymentMode, Reference = p.Reference,
                    Remarks = Join(p.BrokerCommission.Plot == null ? null : "Plot " + p.BrokerCommission.Plot.Label, p.BrokerCommission.Customer?.Name, p.Remarks), Expense = p.Amount
                });

            // Only the extra (interest / profit share) is an expense; borrowed money that is returned is not. The dates are filtered after the
            // extra is worked out, as it depends on all earlier returns.
            var people = await _db.FinancePeople.AsNoTracking().Include(p => p.Transactions).Where(p => p.LayoutId == layoutId).ToListAsync();
            foreach (var p in people.Where(p => p.IsLender))
                foreach (var (t, extra) in FundingLedger.ExtraEntries(p))
                    if (!(t.Date < f.From) && !(t.Date > f.To) && (string.IsNullOrEmpty(f.Mode) || t.PaymentMode == f.Mode))
                        rows.Add(new ReportRow { Date = t.Date, Kind = "Expense", Category = ExtraCategory, Party = p.PersonName, Mode = t.PaymentMode, Remarks = t.Remarks, Expense = extra });

            if (!f.WithoutOwner)
            {
                var oq = _db.OwnerPayments.AsNoTracking().Where(o => o.LayoutId == layoutId).AsQueryable();
                if (f.From.HasValue) oq = oq.Where(o => o.Date >= f.From.Value);
                if (f.To.HasValue) oq = oq.Where(o => o.Date <= f.To.Value);
                if (!string.IsNullOrEmpty(f.Mode)) oq = oq.Where(o => o.PaymentMode == f.Mode);

                foreach (var o in await oq.ToListAsync())
                    rows.Add(new ReportRow
                    {
                        Date = o.Date, Kind = "Expense", Category = OwnerCategory, Party = o.PaidTo, Mode = o.PaymentMode,
                        Reference = o.ReferenceUtr, Remarks = Join(o.PaymentType, o.Remarks), Expense = o.Amount
                    });
            }
        }

        if (!string.IsNullOrWhiteSpace(f.Category))
            rows = rows.Where(r => string.Equals(r.Category, f.Category, StringComparison.OrdinalIgnoreCase)).ToList();

        if (!string.IsNullOrWhiteSpace(f.Search))
        {
            var s = f.Search.Trim();
            rows = rows.Where(r => Has(r.Party, s) || Has(r.Remarks, s) || Has(r.Reference, s) || Has(r.Category, s)).ToList();
        }

        rows = rows.OrderBy(r => r.Date).ThenBy(r => r.Kind).ToList();

        var vm = new ReportVm { Filter = f, Rows = rows };
        vm.ByCategory = rows
            .GroupBy(r => new { r.Kind, Category = string.IsNullOrWhiteSpace(r.Category) ? "(none)" : r.Category })
            .Select(g => new CategoryTotal { Kind = g.Key.Kind, Category = g.Key.Category, Total = g.Sum(x => x.Income + x.Expense) })
            .OrderBy(x => x.Kind).ThenByDescending(x => x.Total).ToList();
        vm.ByMonth = rows
            .GroupBy(r => new DateTime(r.Date.Year, r.Date.Month, 1)).OrderBy(g => g.Key)
            .Select(g => new MonthTotal { Month = g.Key.ToString("MMM-yyyy", CultureInfo.InvariantCulture), Income = g.Sum(x => x.Income), Expense = g.Sum(x => x.Expense) }).ToList();

        vm.Customers = await _db.Customers.AsNoTracking().Where(c => c.Sales.Any(s => s.LayoutId == layoutId) || c.Transactions.Any(t => t.LayoutId == layoutId)).OrderBy(c => c.Name).ToListAsync();
        vm.Categories = Lists.CustomerTxnTypes.Concat(Lists.ExpenseCategories).Append(OwnerCategory).Append(CommissionCategory).Append(ExtraCategory).Distinct().OrderBy(x => x).ToList();
        return vm;
    }

    private static bool Has(string value, string term) =>
        value != null && value.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static string Join(params string[] parts) =>
        string.Join(" / ", parts.Where(p => !string.IsNullOrWhiteSpace(p)));

    private static string FileName(string ext) => $"IncomeExpenseReport_{DateTime.Now:yyyyMMdd_HHmm}.{ext}";

    private static string Csv(string v)
    {
        if (string.IsNullOrEmpty(v)) return "";
        if ("=+-@".Contains(v[0])) v = "'" + v;           // neutralise spreadsheet formulas
        return "\"" + v.Replace("\"", "\"\"") + "\"";
    }

    // ------------------------------------------------------------ standalone HTML (also used for the .xls export)
    private static string BuildHtml(ReportVm vm, bool excel)
    {
        string H(string s) => WebUtility.HtmlEncode(s ?? "");
        string M(decimal v) => excel ? v.ToString("0.00", CultureInfo.InvariantCulture) : Fmt.Money(v);
        var f = vm.Filter;

        var crit = new List<string> { "Type: " + f.Type };
        if (f.From.HasValue) crit.Add("From: " + Fmt.Date(f.From));
        if (f.To.HasValue) crit.Add("To: " + Fmt.Date(f.To));
        if (!string.IsNullOrWhiteSpace(f.Category)) crit.Add("Category: " + f.Category);
        if (!string.IsNullOrWhiteSpace(f.Mode)) crit.Add("Mode: " + f.Mode);
        if (f.CustomerId.HasValue) crit.Add("Customer: " + vm.Customers.FirstOrDefault(c => c.Id == f.CustomerId)?.Name);
        if (!string.IsNullOrWhiteSpace(f.Search)) crit.Add("Search: " + f.Search);
        if (f.WithoutOwner) crit.Add("Without owner (land) payments");

        var sb = new StringBuilder();
        sb.Append("<!DOCTYPE html><html><head><meta charset=\"utf-8\"><title>Income and Expense Report</title>");
        sb.Append("<style>body{font-family:Arial,sans-serif;font-size:13px;margin:20px}h2{margin-bottom:2px}table{border-collapse:collapse;width:100%;margin-bottom:18px}");
        sb.Append("th,td{border:1px solid #999;padding:4px 6px;vertical-align:top}th{background:#222;color:#fff}.r{text-align:right}.inc{color:#0a7a2f}.exp{color:#b00020}.t td{font-weight:bold;background:#eee}" + ExcelDate + "</style></head><body>");
        sb.Append("<h2>H Square – Income and Expense Report</h2>");
        sb.Append("<div>" + H(string.Join("  |  ", crit)) + "</div><div>Generated: " + DateTime.Now.ToString("dd-MMM-yyyy HH:mm", CultureInfo.InvariantCulture) + "</div><br/>");

        sb.Append("<table style=\"width:auto\"><tr><th>Total Income</th><th>Total Expense</th><th>Net</th></tr>");
        sb.Append($"<tr><td class=\"r inc\">{M(vm.TotalIncome)}</td><td class=\"r exp\">{M(vm.TotalExpense)}</td><td class=\"r\">{M(vm.Net)}</td></tr></table>");

        sb.Append("<h3>By category</h3><table style=\"width:auto\"><tr><th>Type</th><th>Category</th><th>Amount</th></tr>");
        foreach (var c in vm.ByCategory) sb.Append($"<tr><td>{H(c.Kind)}</td><td>{H(c.Category)}</td><td class=\"r\">{M(c.Total)}</td></tr>");
        sb.Append("</table>");

        sb.Append("<h3>By month</h3><table style=\"width:auto\"><tr><th>Month</th><th>Income</th><th>Expense</th><th>Net</th></tr>");
        foreach (var m in vm.ByMonth) sb.Append($"<tr><td>{H(m.Month)}</td><td class=\"r\">{M(m.Income)}</td><td class=\"r\">{M(m.Expense)}</td><td class=\"r\">{M(m.Net)}</td></tr>");
        sb.Append("</table>");

        sb.Append("<h3>Details</h3><table><tr><th>Date</th><th>Type</th><th>Category</th><th>Party</th><th>Mode</th><th>Reference</th><th>Remarks</th><th>Income</th><th>Expense</th></tr>");
        foreach (var r in vm.Rows)
            sb.Append($"<tr><td class=\"d\">{Fmt.Date(r.Date)}</td><td>{H(r.Kind)}</td><td>{H(r.Category)}</td><td>{H(r.Party)}</td><td>{H(r.Mode)}</td><td>{H(r.Reference)}</td><td>{H(r.Remarks)}</td><td class=\"r\">{(r.Income == 0 ? "" : M(r.Income))}</td><td class=\"r\">{(r.Expense == 0 ? "" : M(r.Expense))}</td></tr>");
        sb.Append($"<tr class=\"t\"><td colspan=\"7\" class=\"r\">TOTAL</td><td class=\"r\">{M(vm.TotalIncome)}</td><td class=\"r\">{M(vm.TotalExpense)}</td></tr>");
        sb.Append($"<tr class=\"t\"><td colspan=\"7\" class=\"r\">NET (Income - Expense)</td><td class=\"r\" colspan=\"2\">{M(vm.Net)}</td></tr></table></body></html>");
        return sb.ToString();
    }
}
