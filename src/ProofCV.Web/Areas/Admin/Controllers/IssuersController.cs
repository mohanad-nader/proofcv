using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Issuers;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Enums;
using ProofCV.Web.Areas.Admin.Models.Issuers;
using ProofCV.Web.Controllers.Public;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Admin.Controllers;

public sealed record IssuersIndexVm(PagedResult<IssuerQueueRow> Page, IssuerStatus? Status);

[Area("Admin")]
[Route("admin/issuers")]
[Authorize(Policy = Policies.AdminOnly)]
public sealed class IssuersController(IssuerAdminQueries queries, IIssuerService issuers) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(IssuerStatus? status, int page = 1) => View(new IssuersIndexVm(await queries.ListAsync(status, Math.Max(1, page), 20), status));

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id)
    {
        var d = await queries.GetAsync(id);
        return d is null ? NotFound() : View(d);
    }

    [HttpPost("{id:guid}/approve")]
    public async Task<IActionResult> Approve(Guid id, NoteVm vm) => await Decide(id, await issuers.ApproveAsync(User.GetUserId(), id), "Organization approved.");

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, NoteVm vm) => await Decide(id, await issuers.RejectAsync(User.GetUserId(), id, vm.Note ?? ""), "Application rejected.");

    [HttpPost("{id:guid}/suspend")]
    public async Task<IActionResult> Suspend(Guid id, NoteVm vm) => await Decide(id, await issuers.SuspendAsync(User.GetUserId(), id, vm.Note ?? ""), "Organization suspended.");

    private Task<IActionResult> Decide(Guid id, Result r, string ok)
    {
        if (ResultMapper.Hard(this, r.ErrorCode) is { } hard) return Task.FromResult(hard);
        if (r.Succeeded) TempData["flash.success"] = ok; else TempData["flash.error"] = r.Error;
        return Task.FromResult<IActionResult>(RedirectToAction(nameof(Details), new { id }));
    }
}
