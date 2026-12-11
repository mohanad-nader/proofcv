using ProofCV.Application.Verification;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate/verification"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class VerificationController(EmailChallengeService challenges) : Controller
{
    // GET only shows a page: a mail scanner opening the link cannot consume it (decision 11)
    [HttpGet("confirm-email")]
    public async Task<IActionResult> ConfirmEmail(string token, CancellationToken ct)
    {
        var res = await challenges.PreviewAsync(User.GetUserId(), token, ct);
        ViewBag.Token = token;
        return res.Succeeded ? View(res.Value) : View("ConfirmEmailInvalid", res.Error);
    }

    [HttpPost("confirm-email")]
    public async Task<IActionResult> ConfirmEmailPost(string token, CancellationToken ct)
    {
        var res = await challenges.ConsumeAsync(User.GetUserId(), token, ct);
        if (res.Succeeded) { TempData["flash.success"] = "Email confirmed. The claim is now email-verified."; return Redirect($"/candidate/claims/{res.Value}#verification"); }
        TempData["flash.error"] = res.Error;
        return Redirect("/candidate/claims");
    }
}
