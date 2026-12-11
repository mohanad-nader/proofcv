using ProofCV.Web.Areas.Candidate.Models;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate/trust-score"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class TrustScoreController(ITrustScoreService scores, IScoreWeightService weights) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(CancellationToken ct) => View(new TrustScoreVm { Score = await scores.GetAsync(User.GetUserId(), ct), Weights = await weights.GetAsync(ct) });
}
