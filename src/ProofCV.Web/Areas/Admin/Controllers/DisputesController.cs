using ProofCV.Application.Platform;
using ProofCV.Web.Areas.Admin.Models;

namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/disputes"), Authorize(Policy = Policies.AdminOnly)]
public sealed class DisputesController(DisputeQueries queries, DisputeResolutionService resolver) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(DisputeStatus? status, int page = 1, CancellationToken ct = default)
    { ViewBag.Status = status; return View(await queries.ListAsync(status, Math.Max(1, page), 20, ct)); }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct) => await queries.GetAsync(id, ct) is { } d ? View(d) : NotFound();

    [HttpPost("{id:guid}/resolve")]
    public async Task<IActionResult> Resolve(Guid id, ResolveVm vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["flash.error"] = "A note of 3 to 2000 characters is required."; return RedirectToAction(nameof(Details), new { id }); }
        var r = await resolver.ResolveAsync(User.GetUserId(), id, vm.Upheld, vm.Note, ct);
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? "Dispute resolved." : r.Error;
        return r.Succeeded ? RedirectToAction(nameof(Index)) : RedirectToAction(nameof(Details), new { id });
    }
}
