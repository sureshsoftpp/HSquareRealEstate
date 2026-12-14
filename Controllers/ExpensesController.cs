using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.Finance)]
public class ExpensesController : CrudController<Expense>
{
    public ExpensesController(AppDbContext db) : base(db) { }

    protected override IQueryable<Expense> Query() =>
        Set.AsNoTracking().Where(e => !SelectedLayoutId.HasValue || e.LayoutId == SelectedLayoutId.Value).Include(e => e.Partner).OrderByDescending(e => e.Date).ThenByDescending(e => e.Id);

    protected override async Task<bool> Validate(Expense m)
    {
        if (!await PartnerLedger.IsPartnerAsync(Db, SelectedLayoutId ?? 0, m.PartnerId)) ModelState.AddModelError(nameof(m.PartnerId), "Select a partner of this layout.");
        return ModelState.IsValid;
    }

    protected override async Task LoadLookups(Expense m) => ViewBag.Partners = await PartnerLedger.OptionsAsync(Db, SelectedLayoutId ?? 0);

    protected override async Task BeforeSave(Expense m)
    {
        if (SelectedLayoutId.HasValue) m.LayoutId = SelectedLayoutId.Value;
        // Not on the form: the expense belongs to the selected layout. An old text is kept.
        m.LayoutName = m.Id != 0 ? await Set.Where(e => e.Id == m.Id).Select(e => e.LayoutName).FirstOrDefaultAsync()
            : await Db.PropertyLayouts.Where(l => l.Id == m.LayoutId).Select(l => l.Name).FirstOrDefaultAsync();
        m.ExpenseCode = await AutoCode("EXP", m.Id, e => e.ExpenseCode);
        if (string.IsNullOrWhiteSpace(m.PaidBy)) m.PaidBy = await PartnerLedger.NameAsync(Db, m.PartnerId);
    }
}
