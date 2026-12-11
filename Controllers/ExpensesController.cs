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
        Set.AsNoTracking().Where(e => !SelectedLayoutId.HasValue || e.LayoutId == SelectedLayoutId.Value).OrderByDescending(e => e.Date).ThenByDescending(e => e.Id);

    protected override async Task LoadLookups(Expense m)
    {
        if (m.Id == 0 && string.IsNullOrEmpty(m.LayoutName))
            m.LayoutName = (await Db.PropertyLayouts.AsNoTracking().FirstOrDefaultAsync(x => !SelectedLayoutId.HasValue || x.Id == SelectedLayoutId.Value))?.Name;
    }

    protected override async Task BeforeSave(Expense m)
    {
        if (SelectedLayoutId.HasValue) m.LayoutId = SelectedLayoutId.Value;
        if (string.IsNullOrWhiteSpace(m.ExpenseCode)) m.ExpenseCode = await NextCode("EXP");
    }
}
