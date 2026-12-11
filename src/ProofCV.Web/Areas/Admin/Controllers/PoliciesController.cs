using ProofCV.Web.Areas.Admin.Models;

namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/policies"), Authorize(Policy = Policies.AdminOnly)]
public sealed class PoliciesController(IPlatformPolicy policy, IAuditLogger audit) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(CancellationToken ct) => View(PoliciesVm.From(await policy.GetAsync(ct)));

    [HttpPost("")]
    public async Task<IActionResult> Save(PoliciesVm vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(nameof(Index), vm);
        var before = await policy.GetAsync(ct);
        var after = vm.ToValues();
        await policy.SaveAsync(after, ct);
        await audit.LogAsync(AuditActions.PolicyUpdated, "PlatformSetting", "policy", new { before, after }, ct: ct);
        TempData["flash.success"] = "Policies saved.";
        return RedirectToAction(nameof(Index));
    }
}
