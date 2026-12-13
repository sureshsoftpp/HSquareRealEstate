using HSquare.Web.Data;
using Microsoft.AspNetCore.Authorization;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

[Authorize(Roles = Roles.Finance)]
public class OwnerPaymentsController : CrudController<OwnerPayment>
{
    public OwnerPaymentsController(AppDbContext db) : base(db) { }

    protected override IQueryable<OwnerPayment> Query() =>
        Set.AsNoTracking().Where(p => !SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value).Include(p => p.Partner).OrderByDescending(p => p.Date).ThenByDescending(p => p.Id);

    protected override async Task LoadLookups(OwnerPayment m) => ViewBag.Partners = await PartnerLedger.OptionsAsync(Db, SelectedLayoutId ?? 0);

    protected override async Task<bool> Validate(OwnerPayment m)
    {
        if (!await PartnerLedger.IsPartnerAsync(Db, SelectedLayoutId ?? 0, m.PartnerId)) ModelState.AddModelError(nameof(m.PartnerId), "Select a partner of this layout.");
        return ModelState.IsValid;
    }

    protected override async Task BeforeSave(OwnerPayment m)
    {
        await base.BeforeSave(m);
        if (string.IsNullOrWhiteSpace(m.PaidBy)) m.PaidBy = await PartnerLedger.NameAsync(Db, m.PartnerId);
    }
}
