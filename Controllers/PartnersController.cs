using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Partners ▸ Partner list (Admin only): common to all layouts. Shares are set per layout, in PartnershipController.</summary>
[Authorize(Roles = Roles.Admin)]
public class PartnersController : CrudController<Partner>
{
    public PartnersController(AppDbContext db) : base(db) { }

    protected override IQueryable<Partner> Query() => Set.AsNoTracking().Include(p => p.Layouts).ThenInclude(l => l.Layout).OrderBy(p => p.Name);

    protected override async Task<bool> Validate(Partner m)
    {
        var all = await Set.AsNoTracking().OrderBy(p => p.Id).Select(p => new Contact(p.Id, p.Name, p.Mobile)).ToListAsync();
        if (UniqueContact.SameName(all, m.Id, m.Name) != null)
            ModelState.AddModelError(nameof(m.Name), "This partner name already exists. Use the existing record, or add an initial or place to the name.");
        var sameMobile = UniqueContact.SameMobile(all, m.Id, m.Mobile);
        if (sameMobile != null) ModelState.AddModelError(nameof(m.Mobile), $"This mobile number is already used by partner {sameMobile.Name}.");
        return ModelState.IsValid;
    }

    protected override Task BeforeSave(Partner m)
    {
        m.Name = m.Name.Trim();
        m.Mobile = m.Mobile.Trim();
        return Task.CompletedTask;
    }
}
