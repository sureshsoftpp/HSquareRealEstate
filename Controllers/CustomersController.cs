using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using HSquare.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Customer Master: common to all layouts. Amounts and sales status are those of the selected layout.</summary>
[Authorize(Roles = Roles.FinanceAndBroker)]
public class CustomersController : CrudController<Customer>
{
    public CustomersController(AppDbContext db) : base(db) { }

    private bool IsBroker => User.IsInRole(Roles.Broker);
    private int OwnBrokerId => int.Parse(User.FindFirst("BrokerId")?.Value ?? "0");

    // Brokers see only their own customers, and no financial data.
    protected override IQueryable<Customer> Query()
    {
        var q = Set.AsNoTracking().Include(c => c.Broker).AsQueryable();
        if (IsBroker) { var id = OwnBrokerId; q = q.Where(c => c.BrokerId == id); }
        return q.OrderBy(c => c.Name);
    }

    protected override async Task<bool> CanAccess(int id, string action)
    {
        if (!IsBroker) return true;
        var brokerId = OwnBrokerId;
        return action != "Delete" && await Set.AsNoTracking().AnyAsync(c => c.Id == id && c.BrokerId == brokerId);
    }

    public override async Task<IActionResult> Index()
    {
        var lines = IsBroker ? new List<SaleLine>() : await SalesLedger.LinesAsync(Db, SelectedLayoutId);
        var byCustomer = lines.ToLookup(l => l.CustomerId);
        return View((await Query().ToListAsync()).Select(c => new CustomerRow { Customer = c, Totals = new SaleTotals(byCustomer[c.Id]) }).ToList());
    }

    // Pages that link to a customer, by their address (first part) and menu name.
    private static readonly Dictionary<string, string> PageNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Registrations"] = "Registration", ["CustomerPlotMappings"] = "Plot Booking", ["PaymentDues"] = "Payment Dues", ["Cancellations"] = "Cancellation & Refunds",
        ["CustomerTransactions"] = "Customer Transactions", ["Home"] = "Dashboard", ["Reports"] = "Reports", ["Enquiries"] = "Website Enquiries",
        ["LayoutView"] = "Plan / Grid View", ["BrokerCommissions"] = "Agent Commission", ["Brokers"] = "Agent Master", ["Plots"] = "Plot Master", ["Customers"] = "Customer Master",
    };

    /// <summary>
    /// The Back button of a customer: the list page the user came from (with its filters), e.g. Registration; otherwise Customer Master.
    /// Only pages of this site, and never a form (after saving a booking the browser says it came from the booking form).
    /// </summary>
    private (string Url, string Name) BackTo()
    {
        var fallback = (Url.Action(nameof(Index)), "Customer Master");
        if (!Uri.TryCreate(Request.Headers.Referer.ToString(), UriKind.Absolute, out var from)) return fallback;
        if (!string.Equals(from.Authority, Request.Host.Value, StringComparison.OrdinalIgnoreCase)) return fallback;
        var parts = from.AbsolutePath.Trim('/').Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0) return fallback;   // "/" is the public website
        var page = parts[0];
        var action = parts.Length > 1 ? parts[1] : "Index";
        if (!PageNames.TryGetValue(page, out var name)) return fallback;
        if (action is "Create" or "Edit" or "Delete" or "Details" or "Statement") return fallback;
        if (page == "Customers" && action != "Index") return fallback;
        return (from.PathAndQuery, name);
    }

    /// <summary>Customer with the plots, amounts and receipts of the selected layout.</summary>
    [Authorize(Roles = Roles.Finance), HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var c = await Query().FirstOrDefaultAsync(x => x.Id == id);
        if (c == null) return NotFound();
        ViewBag.Dues = SelectedLayoutId is int layoutId ? (await DueLedger.PlotsAsync(Db, layoutId, id)).ToDictionary(d => d.Line.SaleId) : new Dictionary<int, PlotDues>();
        (ViewBag.BackUrl, ViewBag.BackName) = BackTo();
        return View(new CustomerRow
        {
            Customer = c,
            Totals = new SaleTotals(await SalesLedger.LinesAsync(Db, SelectedLayoutId, id)),
            Receipts = await Db.CustomerTransactions.AsNoTracking().Where(t => t.CustomerId == id && t.LayoutId == SelectedLayoutId)
                .Include(t => t.Plot).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id).ToListAsync()
        });
    }

    /// <summary>Statement to print or send: plots, payments, balance and due dates of the selected layout.</summary>
    [Authorize(Roles = Roles.Finance), HttpGet]
    public async Task<IActionResult> Statement(int id)
    {
        var c = await Query().FirstOrDefaultAsync(x => x.Id == id);
        if (c == null || SelectedLayoutId is not int layoutId) return NotFound();
        return View(new CustomerStatement
        {
            Customer = c,
            LayoutName = await Db.PropertyLayouts.Where(l => l.Id == layoutId).Select(l => l.Name).FirstOrDefaultAsync(),
            Totals = new SaleTotals(await SalesLedger.LinesAsync(Db, layoutId, id)),
            Receipts = await Db.CustomerTransactions.AsNoTracking().Where(t => t.CustomerId == id && t.LayoutId == layoutId).Include(t => t.Plot).OrderBy(t => t.Date).ThenBy(t => t.Id).ToListAsync(),
            Dues = await DueLedger.PlotsAsync(Db, layoutId, id)
        });
    }

    protected override async Task LoadLookups(Customer m)
    {
        if (IsBroker) return;
        var brokers = await Db.Brokers.AsNoTracking().Where(b => b.IsActive || b.Id == m.BrokerId).OrderBy(b => b.Name).ToListAsync();
        ViewBag.Brokers = new SelectList(brokers, "Id", "Name");
    }

    protected override async Task<bool> Validate(Customer m)
    {
        if (!IsBroker && m.BrokerId.HasValue && !await Db.Brokers.AnyAsync(b => b.Id == m.BrokerId))
        {
            ModelState.AddModelError(nameof(m.BrokerId), "Select a valid agent, or leave it blank for a Direct Customer.");
            return false;
        }

        // One record per customer, whatever the layout: name and mobile number are each unique.
        var all = await Set.AsNoTracking().OrderBy(c => c.Id).Select(c => new Contact(c.Id, c.Name, c.Mobile)).ToListAsync();
        var sameName = UniqueContact.SameName(all, m.Id, m.Name);
        var sameMobile = UniqueContact.SameMobile(all, m.Id, m.Mobile);
        if (sameName != null)
            ModelState.AddModelError(nameof(m.Name), "This customer name already exists. Use the existing record, or add an initial or place to the name.");
        // An agent is not told whose number it is: it may be another agent's customer.
        if (sameMobile != null)
            ModelState.AddModelError(nameof(m.Mobile), IsBroker ? "This mobile number is already used by another customer." : $"This mobile number is already used by customer {sameMobile.Name}.");
        return sameName == null && sameMobile == null;
    }

    protected override async Task BeforeSave(Customer m)
    {
        m.Name = m.Name.Trim();
        m.Mobile = m.Mobile?.Trim();
        if (IsBroker) m.BrokerId = OwnBrokerId;
        if (m.BrokerId != null || string.IsNullOrWhiteSpace(m.LeadSource)) m.LeadSource = null;   // the agent is the source
        m.CustomerCode = await AutoCode("CUST", m.Id, c => c.CustomerCode);

        if (m.Id == 0)
        {
            m.CreatedBy = User.Identity?.Name;
            m.CreatedOn = DateTime.Now;
            return;
        }
        var old = await Set.AsNoTracking().Where(c => c.Id == m.Id).Select(c => new { c.CreatedBy, c.CreatedOn }).FirstOrDefaultAsync();
        m.CreatedBy = old?.CreatedBy;   // audit fields are not editable
        m.CreatedOn = old?.CreatedOn;
    }
}
