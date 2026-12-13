using System.Globalization;
using HSquare.Web.Data;
using HSquare.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HSquare.Web.Controllers;

/// <summary>Backup of all layouts: the database and the uploaded files in one zip. Admin only.</summary>
[Authorize(Roles = Roles.Admin)]
public class BackupController : Controller
{
    private readonly BackupService _backup;
    private readonly AppDbContext _db;
    private readonly ILogger<BackupController> _log;
    public BackupController(BackupService backup, AppDbContext db, ILogger<BackupController> log) { _backup = backup; _db = db; _log = log; }

    public async Task<IActionResult> Index()
    {
        var files = _backup.Files();
        ViewBag.Last = _backup.Last();
        ViewBag.Missing = await _backup.MissingAsync();
        ViewBag.FileCount = files.Count;
        ViewBag.FileSize = files.Sum(f => f.Size);
        ViewBag.Agreements = await _db.MappingFiles.CountAsync();
        ViewBag.Counts = new (string, int)[]
        {
            ("Layouts", await _db.PropertyLayouts.CountAsync()), ("Plots", await _db.Plots.CountAsync()), ("Customers", await _db.Customers.CountAsync()),
            ("Customer payments", await _db.CustomerTransactions.CountAsync()), ("Expenses", await _db.Expenses.CountAsync()), ("Owner payments", await _db.OwnerPayments.CountAsync())
        };
        return View();
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Download(CancellationToken ct)
    {
        try
        {
            var zip = await _backup.CreateAsync(User.Identity?.Name, ct);
            Response.Headers.CacheControl = "private, no-store";
            return File(zip, "application/zip", "hsquare-backup-" + DateTime.Now.ToString("yyyy-MM-dd-HHmm", CultureInfo.InvariantCulture) + ".zip");
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            _log.LogError(e, "Backup failed");
            TempData["Error"] = "The backup could not be made, so no file was downloaded. Check the free disk space and that the database is running, then try again. The details are in the application log.";
            return RedirectToAction(nameof(Index));
        }
    }
}
