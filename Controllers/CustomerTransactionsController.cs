using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.Finance)]
public class CustomerTransactionsController : CrudController<CustomerTransaction>
{
    public CustomerTransactionsController(AppDbContext db) : base(db) { }

    protected override IQueryable<CustomerTransaction> Query() =>
        Set.AsNoTracking().Where(t => !SelectedLayoutId.HasValue || t.LayoutId == SelectedLayoutId.Value).Include(t => t.Customer).Include(t => t.Plot).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id);

    protected override async Task LoadLookups(CustomerTransaction m)
    {
        await CustomerLookup();
        await PlotLookup();
    }

    protected override async Task<bool> Validate(CustomerTransaction m)
    {
        if (SelectedLayoutId.HasValue && !await Db.Customers.AnyAsync(c => c.Id == m.CustomerId && c.LayoutId == SelectedLayoutId.Value))
        { ModelState.AddModelError(nameof(m.CustomerId), "Select a customer from the current layout."); return false; }

        if (m.Amount == 0)
        {
            ModelState.AddModelError(nameof(m.Amount), "Amount cannot be zero.");
            return false;
        }
        return true;
    }

    protected override async Task BeforeSave(CustomerTransaction m)
    {
        if (SelectedLayoutId.HasValue) m.LayoutId = SelectedLayoutId.Value;
        if (string.IsNullOrWhiteSpace(m.ReceiptCode)) m.ReceiptCode = await NextCode("RCP");

        // Workbook rule: receipts positive, refunds negative.
        if (m.TransactionType == "Refund" && m.Amount > 0) m.Amount = -m.Amount;

        if (m.PlotId == null)
        {
            var c = await Db.Customers.AsNoTracking().FirstOrDefaultAsync(x => x.Id == m.CustomerId);
            m.PlotId = c?.PlotId;
        }
    }
}
