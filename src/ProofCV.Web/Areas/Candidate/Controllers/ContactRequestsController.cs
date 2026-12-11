using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Recruiting;
using ProofCV.Domain.Constants;
using ProofCV.Web.Extensions;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate/contact-requests"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class ContactRequestsController(ContactRequestQueries queries, IContactRequestService requests) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default) =>
        View(await queries.InboxAsync(User.GetUserId(), Math.Max(1, page), 20, ct));

    [HttpPost("{id:guid}/accept")]
    public async Task<IActionResult> Accept(Guid id, CancellationToken ct) => Done(await requests.RespondAsync(User.GetUserId(), id, true, ct), "Accepted. Your email address was shared with the recruiter.");

    [HttpPost("{id:guid}/reject")]
    public async Task<IActionResult> Reject(Guid id, CancellationToken ct) => Done(await requests.RespondAsync(User.GetUserId(), id, false, ct), "Declined. Your email address stays hidden.");

    private IActionResult Done(Result r, string ok)
    {
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? ok : r.Error;
        return RedirectToAction(nameof(Index));
    }
}
