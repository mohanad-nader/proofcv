using ProofCV.Application.Verification;

namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/providers"), Authorize(Policy = Policies.AdminOnly)]
public sealed class ProvidersController(CatalogService catalog) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(CancellationToken ct) => View(await catalog.ListProvidersAsync(ct));
    [HttpPost("create")] public async Task<IActionResult> Create(string name, string domain, CancellationToken ct) => Done(await catalog.CreateProviderAsync(User.GetUserId(), name, domain, ct), "Provider added.");
    [HttpPost("{id:int}/update")] public async Task<IActionResult> Update(int id, string name, string domain, CancellationToken ct) => Done(await catalog.UpdateProviderAsync(User.GetUserId(), id, name, domain, ct), "Provider saved.");
    [HttpPost("{id:int}/toggle")] public async Task<IActionResult> Toggle(int id, CancellationToken ct) => Done(await catalog.ToggleProviderAsync(User.GetUserId(), id, ct), "Provider updated.");

    private IActionResult Done(Result r, string ok)
    {
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? ok : r.Error;
        return RedirectToAction(nameof(Index));
    }
}
