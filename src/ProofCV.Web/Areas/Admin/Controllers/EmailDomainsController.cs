using ProofCV.Application.Verification;

namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/email-domains"), Authorize(Policy = Policies.AdminOnly)]
public sealed class EmailDomainsController(CatalogService catalog) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(CancellationToken ct) => View(await catalog.ListEmailDomainsAsync(ct));
    [HttpPost("create")] public async Task<IActionResult> Create(string domain, string institutionName, EmailDomainKind kind, CancellationToken ct) => Done(await catalog.CreateEmailDomainAsync(User.GetUserId(), domain, institutionName, kind, ct), "Domain added.");
    [HttpPost("{id:int}/update")] public async Task<IActionResult> Update(int id, string domain, string institutionName, EmailDomainKind kind, CancellationToken ct) => Done(await catalog.UpdateEmailDomainAsync(User.GetUserId(), id, domain, institutionName, kind, ct), "Domain saved.");
    [HttpPost("{id:int}/toggle")] public async Task<IActionResult> Toggle(int id, CancellationToken ct) => Done(await catalog.ToggleEmailDomainAsync(User.GetUserId(), id, ct), "Domain updated.");

    private IActionResult Done(Result r, string ok)
    {
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? ok : r.Error;
        return RedirectToAction(nameof(Index));
    }
}
