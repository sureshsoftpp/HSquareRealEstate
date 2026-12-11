using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.Finance)]
public class FinanceTransactionsController : CrudController<FinanceTransaction>
{
    public FinanceTransactionsController(AppDbContext db) : base(db) { }

    protected override IQueryable<FinanceTransaction> Query() =>
        Set.AsNoTracking().Where(t => !SelectedLayoutId.HasValue || t.LayoutId == SelectedLayoutId.Value).Include(t => t.FinancePerson).OrderByDescending(t => t.Date).ThenByDescending(t => t.Id);

    protected override async Task LoadLookups(FinanceTransaction m)
    {
        var people = await Db.FinancePeople.AsNoTracking().Where(p => !SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value).OrderBy(p => p.PersonName).ToListAsync();
        ViewBag.People = new SelectList(people, "Id", "PersonName");
    }

    protected override async Task<bool> Validate(FinanceTransaction m)
    {
        if (SelectedLayoutId.HasValue && !await Db.FinancePeople.AnyAsync(p => p.Id == m.FinancePersonId && p.LayoutId == SelectedLayoutId.Value))
        { ModelState.AddModelError(nameof(m.FinancePersonId), "Select a funding person from the current layout."); return false; }
        if (m.AmountReceived <= 0 && m.AmountReturned <= 0)
        {
            ModelState.AddModelError("", "Enter an amount received or an amount returned.");
            return false;
        }
        return true;
    }
}
