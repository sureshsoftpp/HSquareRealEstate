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
        Set.AsNoTracking().Where(p => !SelectedLayoutId.HasValue || p.LayoutId == SelectedLayoutId.Value).OrderByDescending(p => p.Date).ThenByDescending(p => p.Id);
}
