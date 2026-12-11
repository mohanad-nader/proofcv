using ProofCV.Application.Claims;
using ProofCV.Application.Referee;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate/referees"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class RefereesController(ClaimQueries queries, RefereeService referees) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(CancellationToken ct) => View(await queries.ListRefereeRequestsAsync(User.GetUserId(), ct));

    [HttpPost("{id:guid}/cancel")]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken ct) => Done(await referees.CancelAsync(User.GetUserId(), id, ct), "Request cancelled.");

    [HttpPost("{id:guid}/resend")]
    public async Task<IActionResult> Resend(Guid id, CancellationToken ct) => Done(await referees.ResendAsync(User.GetUserId(), id, ct), "Reminder sent with a fresh link.");

    private IActionResult Done(Result r, string ok)
    {
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? ok : r.Error;
        return RedirectToAction(nameof(Index));
    }
}
