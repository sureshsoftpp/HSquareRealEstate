using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.Finance)]
public class FinancePersonsController : CrudController<FinancePerson>
{
    public FinancePersonsController(AppDbContext db) : base(db) { }

    protected override IQueryable<FinancePerson> Query() =>
        Set.AsNoTracking().Where(p => !SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value).Include(p => p.Transactions).OrderBy(p => p.PersonName);

    protected override async Task<bool> Validate(FinancePerson m)
    {
        if (await Set.AnyAsync(x => x.PersonName == m.PersonName && x.LayoutId == SelectedLayoutId && x.Id != m.Id))
        {
            ModelState.AddModelError(nameof(m.PersonName), "This person already exists.");
            return false;
        }
        return true;
    }
}
