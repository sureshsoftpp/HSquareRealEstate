using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;

namespace HSquare.Web.Controllers;

/// <summary>Admin / Accountant must select a layout before any other page opens (also after the session has expired).</summary>
public class LayoutRequiredFilter : IActionFilter
{
    // Pages needed before a layout exists or is selected, and the public website. LayoutPlan checks the layout itself.
    private static readonly string[] Open = { "Account", "Layouts", "Property", "LayoutPlan", "Site" };

    public void OnActionExecuting(ActionExecutingContext ctx)
    {
        var user = ctx.HttpContext.User;
        if (!user.IsInRole(Roles.Admin) && !user.IsInRole(Roles.Accountant)) return;
        if (ctx.HttpContext.Session.GetString("LayoutId") != null) return;
        if (ctx.ActionDescriptor is ControllerActionDescriptor a && (Open.Contains(a.ControllerName) || (a.ControllerName == "Home" && a.ActionName == "Error"))) return;
        ctx.Result = new RedirectToActionResult("Select", "Layouts", null);
    }

    public void OnActionExecuted(ActionExecutedContext ctx) { }
}

/// <summary>Base for screens that always work on the selected layout.</summary>
public abstract class LayoutController : Controller
{
    protected readonly AppDbContext Db;
    protected LayoutController(AppDbContext db) { Db = db; }

    /// <summary>The selected layout (LayoutRequiredFilter guarantees there is one for Admin / Accountant).</summary>
    protected int LayoutId => int.Parse(HttpContext.Session.GetString("LayoutId") ?? "0");
}
