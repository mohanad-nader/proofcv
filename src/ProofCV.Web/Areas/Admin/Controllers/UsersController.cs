using ProofCV.Application.Platform;
using ProofCV.Web.Areas.Admin.Models;

namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/users"), Authorize(Policy = Policies.AdminOnly)]
public sealed class UsersController(IUserAdminService admin) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? role, AccountStatus? status, int page = 1, CancellationToken ct = default)
    {
        ViewBag.Q = q; ViewBag.Role = role; ViewBag.Status = status;
        return View(await admin.SearchAsync(q, role, status, Math.Max(1, page), 20, ct));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct) => await admin.GetAsync(id, ct) is { } d ? View(d) : NotFound();

    [HttpPost("{id:guid}/suspend")] public Task<IActionResult> Suspend(Guid id, NoteVm vm, CancellationToken ct) => Act(id, vm, (n) => admin.SuspendAsync(User.GetUserId(), id, n, ct), "Account suspended.");
    [HttpPost("{id:guid}/reactivate")] public Task<IActionResult> Reactivate(Guid id, NoteVm vm, CancellationToken ct) => Act(id, vm, (n) => admin.ReactivateAsync(User.GetUserId(), id, n, ct), "Account reactivated.");

    [HttpPost("{id:guid}/roles/add")]
    public async Task<IActionResult> AddRole(Guid id, string role, CancellationToken ct) => Done(id, await admin.AddRoleAsync(User.GetUserId(), id, role, ct), "Role added.");

    [HttpPost("{id:guid}/roles/remove")]
    public async Task<IActionResult> RemoveRole(Guid id, string role, CancellationToken ct) => Done(id, await admin.RemoveRoleAsync(User.GetUserId(), id, role, ct), "Role removed.");

    private async Task<IActionResult> Act(Guid id, NoteVm vm, Func<string, Task<Result>> call, string ok)
    {
        if (!ModelState.IsValid) { TempData["flash.error"] = "A note of 3 to 500 characters is required."; return RedirectToAction(nameof(Details), new { id }); }
        return Done(id, await call(vm.Note), ok);
    }

    private IActionResult Done(Guid id, Result r, string ok)
    {
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? ok : r.Error;
        return RedirectToAction(nameof(Details), new { id });
    }
}
