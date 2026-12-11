using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Integrations;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Enums;
using ProofCV.Infrastructure.Integrations.GitHub;
using ProofCV.Web.Areas.Candidate.Models.Connections;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate")]
[Route("candidate/connections")]
[Authorize(Policy = Policies.CandidateOnly)]
public sealed class ConnectionsController(ExternalAccountService accounts, IConfiguration cfg) : Controller
{
    private const string ProviderRoute = "{provider:regex(^(github|codeforces)$)}";
    private static ExternalProvider Parse(string p) => p == "github" ? ExternalProvider.GitHub : ExternalProvider.Codeforces;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var userId = User.GetUserId();
        var vm = new IndexVm { Accounts = await accounts.ListAsync(userId), GitHubConfigured = GitHubOAuthSetup.IsConfigured(cfg) };
        var cf = await accounts.GetLinkAsync(userId, ExternalProvider.Codeforces);
        if (cf is { Status: LinkStatus.PendingChallenge, ChallengeCode: not null, ChallengeExpiresAt: not null } && ProofCV.Application.Integrations.CodeforcesChallenge.ParseKey(cf.ChallengeCode) is not null)
        {
            vm.ChallengeHandle = cf.Handle; vm.ChallengeProblem = cf.ChallengeCode; vm.ChallengeProblemUrl = ProofCV.Application.Integrations.CodeforcesChallenge.ProblemUrl(cf.ChallengeCode);
            vm.ChallengeEndsAt = cf.ChallengeExpiresAt; vm.ChallengeMinutes = cfg.GetValue("Integrations:Codeforces:ChallengeMinutes", 20);
        }
        return View(vm);
    }

    // ======[ Codeforces ]=========
    [HttpPost("codeforces/begin")]
    [EnableRateLimiting(RateLimitPolicies.VerifyApi)]
    public async Task<IActionResult> CodeforcesBegin(BeginVm vm)
    {
        if (!ModelState.IsValid) { TempData["flash.error"] = "Enter a valid Codeforces handle."; return RedirectToAction(nameof(Index)); }
        var r = await accounts.BeginCodeforcesLinkAsync(User.GetUserId(), vm.Handle);
        if (!r.Succeeded) TempData["flash.error"] = r.Error; else TempData["flash.info"] = "Challenge started. Follow the steps below.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("codeforces/confirm")]
    [EnableRateLimiting(RateLimitPolicies.VerifyApi)]
    public async Task<IActionResult> CodeforcesConfirm()
    {
        var r = await accounts.ConfirmCodeforcesLinkAsync(User.GetUserId());
        if (!r.Succeeded) TempData["flash.error"] = r.Error; else TempData["flash.success"] = "Codeforces account connected.";
        return RedirectToAction(nameof(Index));
    }

    // ======[ GitHub ]=========
    [HttpPost("github/start")]
    public IActionResult GitHubStart()
    {
        if (!GitHubOAuthSetup.IsConfigured(cfg)) { TempData["flash.error"] = "GitHub linking is not configured."; return RedirectToAction(nameof(Index)); }
        return Challenge(new AuthenticationProperties { RedirectUri = "/candidate/connections/github-callback" }, GitHubOAuthSetup.Scheme);
    }

    [HttpGet("github-callback")]
    public async Task<IActionResult> GitHubCallback()
    {
        var auth = await HttpContext.AuthenticateAsync(GitHubOAuthSetup.SignInScheme);
        if (!auth.Succeeded || auth.Principal is null) { TempData["flash.error"] = "GitHub did not confirm the connection. Please try again."; return RedirectToAction(nameof(Index)); }
        var id = auth.Principal.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
        var login = auth.Principal.FindFirstValue("urn:github:login") ?? auth.Principal.FindFirstValue(ClaimTypes.Name) ?? "";
        await HttpContext.SignOutAsync(GitHubOAuthSetup.SignInScheme);                      // nothing from GitHub is kept
        var r = await accounts.CompleteGitHubLinkAsync(User.GetUserId(), id, login);
        if (!r.Succeeded) TempData["flash.error"] = r.Error; else TempData["flash.success"] = "GitHub account connected.";
        return RedirectToAction(nameof(Index));
    }

    // ======[ Shared ]=========
    [HttpPost(ProviderRoute + "/unlink")]
    public async Task<IActionResult> Unlink(string provider)
    {
        var r = await accounts.UnlinkAsync(User.GetUserId(), Parse(provider));
        if (!r.Succeeded) TempData["flash.error"] = r.Error; else TempData["flash.success"] = "Account disconnected. Claims that relied on it are no longer verified by it.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost(ProviderRoute + "/visibility")]
    public async Task<IActionResult> Visibility(string provider, bool isPublic)
    {
        var r = await accounts.SetPublicAsync(User.GetUserId(), Parse(provider), isPublic);
        if (!r.Succeeded) TempData["flash.error"] = r.Error; else TempData["flash.success"] = isPublic ? "Shown on your public profile." : "Hidden from your public profile.";
        return RedirectToAction(nameof(Index));
    }
}
