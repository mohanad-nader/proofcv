using ProofCV.Application.Claims;
using ProofCV.Web.Areas.Candidate.Models;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class HomeController(ITrustScoreService scores, ClaimQueries queries, INotificationQuery notifications) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var id = User.GetUserId();
        var hint = await queries.GetProfileHintAsync(id, ct);
        return View(new DashboardVm
        {
            Score = await scores.GetAsync(id, ct), CountsByStatus = await queries.CountsByStatusAsync(id, ct), NeedsAttention = await queries.NeedsAttentionAsync(id, ct),
            Notifications = (await notifications.ListAsync(id, 1, 5, false, ct)).Items, ProfileIsPublic = hint.IsPublic, ProfileSlug = hint.Slug, HasHeadline = hint.HasHeadline
        });
    }
}
