using HSquare.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Data;

/// <summary>One report of the Reports menu.</summary>
/// <param name="DateLabel">The date that From / To filter. Null = the report shows the position of today and has no date range.</param>
public record ReportInfo(string Key, string Title, string Icon, string DateLabel, string Note);

/// <summary>Balance = a running balance, money that is not added up.</summary>
public enum ColumnType { Text, Date, Money, Cent, Number, Balance }

/// <summary>All columns except Text and Date are right-aligned. Money and Cent get a total, Balance shows its last value there.</summary>
public record ReportColumn(string Title, ColumnType Type = ColumnType.Text)
{
    public bool Right => Type is not (ColumnType.Text or ColumnType.Date);
    public bool HasTotal => Type is ColumnType.Money or ColumnType.Cent or ColumnType.Balance;
}

/// <summary>A report as a plain table. Cells are string, DateTime, decimal, int or null, in the order of the columns.</summary>
public class ReportTable
{
    public ReportInfo Info { get; set; }
    public ReportColumn[] Columns { get; set; }
    public List<object[]> Rows { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public string Search { get; set; }
    public string LayoutName { get; set; }

    public decimal Total(int column) => Columns[column].Type == ColumnType.Balance ? Rows.LastOrDefault()?[column] as decimal? ?? 0 : Rows.Sum(r => r[column] is decimal d ? d : 0);
    public string Period => Info.DateLabel == null ? "As on " + Fmt.Date(DateTime.Today) : PeriodText(Info.DateLabel, From, To);

    public static string PeriodText(string label, DateTime? from, DateTime? to) => label + ": " + (from, to) switch
    {
        (null, null) => "all dates",
        ({ } a, null) => "from " + Fmt.Date(a),
        (null, { } b) => "up to " + Fmt.Date(b),
        ({ } a, { } b) => Fmt.Date(a) + " to " + Fmt.Date(b)
    };
}

/// <summary>All reports of the Reports menu except Income and Expense, which has its own page. To add one: an entry in All and a case in RowsAsync.</summary>
public static class ReportData
{
    public static readonly ReportInfo[] All =
    {
        new("cashbook", "Cash Book", "bi-journal-text", "Date", "All money in and out of the joint fund, in every payment mode, with the balance after each entry. Money that a partner collected or paid personally is in the Partner Money report."),
        new("sales", "Sales", "bi-house-check", "Booking date", "Plots booked in these dates. Paid and Pending are up to today. Cancelled bookings are in the Cancellations report."),
        new("receipts", "Customer Receipts", "bi-cash-coin", "Receipt date", "Money received from customers. Refunds are shown with a minus sign."),
        new("balance", "Customer Balance", "bi-wallet2", null, "What each customer still has to pay today."),
        new("dues", "Payment Dues", "bi-calendar-check", "Due date", "Payments that are not received yet. Amounts without a due date are shown only when no dates are chosen."),
        new("registrations", "Registrations", "bi-journal-check", "Registration date", "Plots registered in these dates."),
        new("cancellations", "Cancellations", "bi-x-octagon", "Cancellation date", "Bookings cancelled in these dates. Refunded and Still to refund are up to today."),
        new("plots", "Plot Status", "bi-grid-3x3-gap", null, "All plots of the layout with their status today."),
        new("expenses", "Expenses", "bi-receipt", "Expense date", "The entries of the Expenses page. Land owner payments and agent payments have their own reports."),
        new("owner", "Land Owner Payments", "bi-bank", "Payment date", "Payments to the land owner."),
        new("agent-payments", "Agent Payments", "bi-person-check", "Payment date", "Commission paid to agents in these dates."),
        new("commission", "Agent Commission", "bi-percent", null, "Commission agreed, paid and pending today."),
        new("funding", "Loans & Own Money", "bi-piggy-bank", "Entry date", "Money received from and returned to lenders, partners and own money."),
        new("partners", "Partner Money", "bi-people", "Date", "What each partner paid for the project and received from it. The shares and the final balance are on the Partners page."),
        new("enquiries", "Website Enquiries", "bi-chat-left-text", "Received on", "Enquiries from the website, for all layouts.")
    };

    private const string Opening = "Opening balance";

    private static ReportColumn T(string title) => new(title);
    private static ReportColumn D(string title) => new(title, ColumnType.Date);
    private static ReportColumn M(string title) => new(title + " (₹)", ColumnType.Money);

    /// <summary>Null = there is no such report.</summary>
    public static async Task<ReportTable> BuildAsync(AppDbContext db, int layoutId, string key, DateTime? from, DateTime? to, string search)
    {
        var info = All.FirstOrDefault(r => r.Key == key);
        if (info == null) return null;
        if (info.DateLabel == null) from = to = null;
        var (columns, rows) = await RowsAsync(db, layoutId, key, from?.Date, to?.Date);
        search = search?.Trim();
        // A running balance is right only when all entries are shown.
        if (!string.IsNullOrEmpty(search) && columns[^1].Type == ColumnType.Balance)
        {
            columns = columns[..^1];
            rows = rows.Where(r => r[1] as string != Opening).Select(r => r[..^1]);
        }
        if (!string.IsNullOrEmpty(search)) rows = rows.Where(r => r.Any(c => c is string s && s.Contains(search, StringComparison.OrdinalIgnoreCase)));
        return new ReportTable
        {
            Info = info, Columns = columns, Rows = rows.ToList(), From = from, To = to, Search = search,
            LayoutName = key == "enquiries" ? "All layouts" : await db.PropertyLayouts.Where(l => l.Id == layoutId).Select(l => l.Name).FirstOrDefaultAsync()
        };
    }

    private static async Task<(ReportColumn[], IEnumerable<object[]>)> RowsAsync(AppDbContext db, int layoutId, string key, DateTime? from, DateTime? to)
    {
        // A row without a date is left out as soon as a date is chosen.
        bool In(DateTime? d) => (from == null || d >= from) && (to == null || d <= to);

        switch (key)
        {
            case "cashbook":
            {
                // Entries of a partner's own pocket do not touch the joint fund. Everything in Project Funding does.
                var entries = (await PartnerLedger.SummaryAsync(db, layoutId)).Entries.Where(e => e.Kind != PartnerEntry.Funding && e.PartnerId == null)
                    .Select(e => (e.Date, e.Kind, e.Details, e.Person, e.Mode, Amount: e.IsCost ? -e.Amount : e.Amount)).ToList();
                foreach (var t in await db.FinanceTransactions.AsNoTracking().Include(t => t.FinancePerson).Where(t => t.LayoutId == layoutId).ToListAsync())
                {
                    if (t.AmountReceived != 0) entries.Add((t.Date, "Funding received", t.Remarks, t.FinancePerson?.PersonName, t.PaymentMode, t.AmountReceived));
                    if (t.AmountReturned != 0) entries.Add((t.Date, "Funding returned", t.Remarks, t.FinancePerson?.PersonName, t.PaymentMode, -t.AmountReturned));
                }
                var balance = entries.Where(e => e.Date < from).Sum(e => e.Amount);
                var rows = new List<object[]>();
                if (from != null) rows.Add(new object[] { from, Opening, null, null, null, null, null, balance });
                foreach (var e in entries.Where(e => In(e.Date)).OrderBy(e => e.Date).ThenBy(e => e.Amount < 0))   // money in first, within a day
                {
                    balance += e.Amount;
                    rows.Add(new object[] { e.Date, e.Kind, e.Details, e.Person, e.Mode, e.Amount > 0 ? e.Amount : null, e.Amount < 0 ? -e.Amount : null, balance });
                }
                return (new[] { D("Date"), T("Type"), T("Details"), T("Person"), T("Mode"), M("Received"), M("Paid"), new("Balance (₹)", ColumnType.Balance) }, rows);
            }
            case "partners":
            {
                var names = await db.Partners.AsNoTracking().ToDictionaryAsync(p => p.Id, p => p.Name);
                var entries = (await PartnerLedger.SummaryAsync(db, layoutId)).Entries.Where(e => e.PartnerId != null && In(e.Date));
                return (new[] { T("Partner"), D("Date"), T("Type"), T("Details"), T("Mode"), M("Paid by partner"), M("Received by partner") },
                    entries.OrderBy(e => names[e.PartnerId.Value]).ThenBy(e => e.Date).Select(e => new object[] { names[e.PartnerId.Value], e.Date, e.Kind, e.Details, e.Mode, e.PaidByPartner, e.ReceivedByPartner }));
            }
            case "sales":
            {
                var customers = await db.Customers.AsNoTracking().Include(c => c.Broker).ToDictionaryAsync(c => c.Id);
                var lines = (await SalesLedger.LinesAsync(db, layoutId)).Where(l => l.Active && In(l.SaleDate)).OrderBy(l => l.SaleDate).ThenBy(l => l.SaleId);
                return (new[] { D("Booked on"), T("Customer"), T("Mobile"), T("Plot"), new("Cent", ColumnType.Cent), M("Sale amount"), M("Paid"), M("Pending"), T("Status"), D("Sold on"), T("Agent") },
                    lines.Select(l => new object[] { l.SaleDate, customers[l.CustomerId].Name, customers[l.CustomerId].Mobile, l.PlotLabel, l.Cent, l.Actual, l.Paid, l.Pending, l.Status, l.SoldOn, customers[l.CustomerId].Broker?.Name ?? "Direct" }));
            }
            case "receipts":
            {
                var list = await db.CustomerTransactions.AsNoTracking().Include(t => t.Customer).Include(t => t.Plot)
                    .Where(t => t.LayoutId == layoutId && (from == null || t.Date >= from) && (to == null || t.Date <= to)).OrderBy(t => t.Date).ThenBy(t => t.Id).ToListAsync();
                return (new[] { D("Date"), T("Receipt"), T("Customer"), T("Plot"), T("Type"), T("Mode"), T("Reference"), T("Received by"), T("Remarks"), M("Amount") },
                    list.Select(t => new object[] { t.Date, t.ReceiptCode, t.Customer?.Name, t.Plot?.Label, t.TransactionType, t.PaymentMode, t.ReferenceUtr, t.ReceivedBy, t.Remarks, t.Amount }));
            }
            case "balance":
            {
                var plots = await DueLedger.PlotsAsync(db, layoutId);
                return (new[] { T("Customer"), T("Mobile"), T("Plots"), M("Sale amount"), M("Paid"), M("Pending"), M("Overdue"), D("Next due date") },
                    plots.GroupBy(p => p.Customer.Id).OrderBy(g => g.First().Customer.Name).Select(g => new object[]
                    {
                        g.First().Customer.Name, g.First().Customer.Mobile, string.Join(", ", g.OrderBy(p => PlanData.NaturalKey(p.Line.PlotLabel)).Select(p => p.Line.PlotLabel)),
                        g.Sum(p => p.Line.Actual), g.Sum(p => p.Line.Paid), g.Sum(p => p.Line.Pending), g.Sum(p => p.Overdue), g.Min(p => p.Next?.DueDate)
                    }));
            }
            case "dues":
            {
                var items = (await DueLedger.PlotsAsync(db, layoutId)).SelectMany(p => p.Items.Where(i => i.Balance > 0 && In(i.DueDate)).Select(i => (Plot: p, Item: i)));
                return (new[] { D("Due date"), T("Customer"), T("Mobile"), T("Plot"), T("For"), M("Due"), M("Paid"), M("Balance"), new("Days late", ColumnType.Number) },
                    items.OrderBy(x => x.Item.DueDate ?? DateTime.MaxValue).ThenBy(x => x.Plot.Customer.Name).Select(x => new object[]
                    {
                        x.Item.DueDate, x.Plot.Customer.Name, x.Plot.Customer.Mobile, x.Plot.Line.PlotLabel, x.Item.Remarks, x.Item.Amount, x.Item.Paid, x.Item.Balance,
                        x.Item.DueDate < DateTime.Today ? (DateTime.Today - x.Item.DueDate.Value).Days : null
                    }));
            }
            case "registrations":
            {
                var names = await db.Customers.AsNoTracking().ToDictionaryAsync(c => c.Id);
                var lines = (await SalesLedger.LinesAsync(db, layoutId)).Where(l => l.Active && l.Registered && In(l.RegistrationDate)).OrderBy(l => l.RegistrationDate).ThenBy(l => l.SaleId);
                return (new[] { D("Registered on"), T("Customer"), T("Mobile"), T("Plot"), new("Cent", ColumnType.Cent), M("Sale amount"), M("Paid"), M("Pending") },
                    lines.Select(l => new object[] { l.RegistrationDate, names[l.CustomerId].Name, names[l.CustomerId].Mobile, l.PlotLabel, l.Cent, l.Actual, l.Paid, l.Pending }));
            }
            case "cancellations":
            {
                var names = await db.Customers.AsNoTracking().ToDictionaryAsync(c => c.Id);
                var lines = (await SalesLedger.LinesAsync(db, layoutId)).Where(l => !l.Active && In(l.CancelledOn)).OrderBy(l => l.CancelledOn).ThenBy(l => l.SaleId);
                return (new[] { D("Cancelled on"), T("Customer"), T("Mobile"), T("Plot"), T("Reason"), M("Sale amount"), M("Charge kept"), M("Refunded"), M("Still to refund"), D("Refund by"), T("Cancelled by") },
                    lines.Select(l => new object[] { l.CancelledOn, names[l.CustomerId].Name, names[l.CustomerId].Mobile, l.PlotLabel, l.CancelReason, l.AgreedPrice, l.CancelCharge, l.Refunded, l.RefundDue, l.RefundBy, l.CancelledBy }));
            }
            case "plots":
            {
                var holders = (await DueLedger.PlotsAsync(db, layoutId)).ToLookup(p => p.Line.PlotId);
                var plots = await db.Plots.AsNoTracking().Where(p => p.LayoutId == layoutId).ToListAsync();
                return (new[] { T("Plot"), T("Block"), T("Type"), T("Facing"), T("Dimensions"), new("Cent", ColumnType.Cent), T("Status"), T("Customer"), T("Mobile"), M("Sale amount"), M("Pending") },
                    plots.OrderBy(p => p.Block).ThenBy(p => PlanData.NaturalKey(p.Label)).Select(p =>
                    {
                        var h = holders[p.Id].FirstOrDefault();
                        return new object[] { p.Label, p.Block, p.PlotType, p.Facing, p.Dimensions, p.Cent, string.IsNullOrEmpty(p.Status) ? SalesLedger.Available : p.Status, h?.Customer.Name, h?.Customer.Mobile, h?.Line.Actual, h?.Line.Pending };
                    }));
            }
            case "expenses":
            {
                var list = await db.Expenses.AsNoTracking().Where(e => e.LayoutId == layoutId && (from == null || e.Date >= from) && (to == null || e.Date <= to)).OrderBy(e => e.Date).ThenBy(e => e.Id).ToListAsync();
                return (new[] { D("Date"), T("Expense ID"), T("Category"), T("Description"), T("Vendor"), T("Mode"), T("Bill no."), T("Paid by"), T("Remarks"), M("Amount") },
                    list.Select(e => new object[] { e.Date, e.ExpenseCode, e.Category, e.Description, e.Vendor, e.PaymentMode, e.ReferenceBillNo, e.PaidBy, e.Remarks, e.Amount }));
            }
            case "owner":
            {
                var list = await db.OwnerPayments.AsNoTracking().Where(o => o.LayoutId == layoutId && (from == null || o.Date >= from) && (to == null || o.Date <= to)).OrderBy(o => o.Date).ThenBy(o => o.Id).ToListAsync();
                return (new[] { D("Date"), T("Type"), T("Paid to"), T("Mode"), T("Reference"), T("Paid by"), T("Remarks"), M("Amount") },
                    list.Select(o => new object[] { o.Date, o.PaymentType, o.PaidTo, o.PaymentMode, o.ReferenceUtr, o.PaidBy, o.Remarks, o.Amount }));
            }
            case "agent-payments":
            {
                var list = await db.BrokerCommissionPayments.AsNoTracking().Include(p => p.BrokerCommission.Broker).Include(p => p.BrokerCommission.Customer).Include(p => p.BrokerCommission.Plot)
                    .Where(p => p.LayoutId == layoutId && (from == null || p.Date >= from) && (to == null || p.Date <= to)).OrderBy(p => p.Date).ThenBy(p => p.Id).ToListAsync();
                return (new[] { D("Date"), T("Agent"), T("Customer"), T("Plot"), T("Mode"), T("Reference"), T("Remarks"), M("Amount") },
                    list.Select(p => new object[] { p.Date, p.BrokerCommission.Broker?.Name, p.BrokerCommission.Customer?.Name, p.BrokerCommission.Plot?.Label ?? "All plots", p.PaymentMode, p.Reference, p.Remarks, p.Amount }));
            }
            case "commission":
            {
                var list = await db.BrokerCommissions.AsNoTracking().Include(c => c.Broker).Include(c => c.Customer).Include(c => c.Plot).Where(c => c.LayoutId == layoutId).ToListAsync();
                return (new[] { T("Agent"), T("Mobile"), T("Customer"), T("Plot"), T("Agreed"), M("Commission"), M("Paid"), M("Pending") },
                    list.OrderBy(c => c.Broker?.Name).ThenBy(c => c.Customer?.Name).ThenBy(c => c.Id).Select(c => new object[]
                    {
                        c.Broker?.Name, c.Broker?.Mobile, c.Customer?.Name, c.Plot?.Label ?? "All plots", c.CommissionType == BrokerCommission.Percentage ? Fmt.Num(c.Rate) + "%" : "Fixed", c.CommissionAmount, c.PaidAmount, c.PendingAmount
                    }));
            }
            case "funding":
            {
                var list = await db.FinanceTransactions.AsNoTracking().Include(t => t.FinancePerson).ThenInclude(p => p.Partner)
                    .Where(t => t.LayoutId == layoutId && (from == null || t.Date >= from) && (to == null || t.Date <= to)).OrderBy(t => t.Date).ThenBy(t => t.Id).ToListAsync();
                return (new[] { D("Date"), T("Person"), T("Money of"), T("Mode"), T("Remarks"), M("Received"), M("Returned") },
                    list.Select(t => new object[] { t.Date, t.FinancePerson?.PersonName, t.FinancePerson?.PartnerId != null ? "Partner" : t.FinancePerson?.IsOwn == true ? "Own money" : "Borrowed", t.PaymentMode, t.Remarks, t.AmountReceived, t.AmountReturned }));
            }
            default: // enquiries
            {
                var end = to?.AddDays(1);   // the stored value has a time
                var list = await db.Enquiries.AsNoTracking().Where(e => (from == null || e.CreatedOn >= from) && (end == null || e.CreatedOn < end)).OrderBy(e => e.Id).ToListAsync();
                return (new[] { D("Received on"), T("Name"), T("Mobile"), T("Email"), T("Interested in"), T("Message"), T("Status"), T("Note") },
                    list.Select(e => new object[] { e.CreatedOn.Date, e.Name, e.Mobile, e.Email, (e.PlotLabel == null ? "" : "Plot " + e.PlotLabel + ", ") + (e.LayoutName ?? "Any layout"), e.Message, e.Status, e.StaffNote }));
            }
        }
    }
}
