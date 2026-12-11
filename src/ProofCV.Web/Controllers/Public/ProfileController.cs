using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Enums;
using ProofCV.Web.Extensions;

namespace ProofCV.Web.Controllers.Public;

public sealed record ProfilePageVm(PublicProfileView View, IReadOnlyList<string> SectionOrder, bool IsPreview, bool IsSignedIn, bool IsRecruiter, bool IsOwner)
{
    // One-line facts from a linked account snapshot, defensive against missing keys
    public static string AccountSummary(ExternalAccountView a)
    {
        if (string.IsNullOrWhiteSpace(a.SnapshotJson)) return "";
        try
        {
            using var d = JsonDocument.Parse(a.SnapshotJson); var r = d.RootElement;
            string? S(string k) => r.TryGetProperty(k, out var v) ? v.ToString() : null;
            if (a.Provider == ExternalProvider.Codeforces)
                return S("rating") is { } rt ? $"Rating {rt}" + (S("maxRating") is { } mx ? $" (max {mx})" : "") + (S("rank") is { } rk ? $", {rk}" : "") : "";
            return S("public_repos") is { } n ? $"{n} public repositories" : "";
        }
        catch (JsonException) { return ""; }
    }
}

[Route("p/{slug}")]
[EnableRateLimiting(RateLimitPolicies.PublicLookup)]
public sealed class ProfileController(IPublicProfileQuery query, ProfilePreviewService previewService, ProfileService profiles, IDisputeService disputes) : Controller
{
    private const string ViewPath = "~/Views/Public/Profile/Index.cshtml";

    [AllowAnonymous, HttpGet("")]
    public async Task<IActionResult> Show(string slug, int preview = 0, CancellationToken ct = default)
    {
        slug = (slug ?? "").ToLowerInvariant();
        Response.Headers.CacheControl = "no-cache";            // statuses are always live
        var signedIn = User.Identity?.IsAuthenticated == true;
        var recruiter = signedIn && User.IsInRole(RoleNames.Recruiter);

        if (preview == 1 && signedIn)                          // honoured only for the owner of this slug
        {
            var mine = await profiles.GetAsync(User.GetUserId(), ct);
            if (mine is not null && mine.Slug == slug && await previewService.GetAsync(mine.UserId, ct) is { } page)
                return View(ViewPath, new ProfilePageVm(page.View, page.SectionOrder, true, true, false, true));
        }

        var view = await query.GetBySlugAsync(slug, ct);
        if (view is null) return NotFound();                   // same 404 for missing, private and suspended
        var order = await profiles.GetSectionOrderBySlugAsync(slug, ct);
        var owner = signedIn && view.UserId == User.GetUserId();
        return View(ViewPath, new ProfilePageVm(view, order, false, signedIn, recruiter && !owner, owner));
    }

    [Authorize, HttpPost("report")]
    public async Task<IActionResult> Report(string slug, string? reason, Guid? claimId, CancellationToken ct)
    {
        slug = (slug ?? "").ToLowerInvariant();
        var view = await query.GetBySlugAsync(slug, ct);
        if (view is null) return NotFound();
        var me = User.GetUserId();
        string? error = null;
        reason = (reason ?? "").Trim();
        if (view.UserId == me) error = "You cannot report your own profile.";
        else if (reason.Length is < 10 or > 2000) error = "Please describe the problem in 10 to 2000 characters.";
        else if (claimId is { } cid && view.Claims.All(c => c.ClaimId != cid)) error = "That claim is not on this profile.";

        if (error is null)
        {
            // A report on one claim by a non-owner is a claim challenge, otherwise a profile report
            var req = claimId is { } id
                ? new RaiseDisputeRequest(DisputeType.ClaimChallenge, reason, ClaimId: id)
                : new RaiseDisputeRequest(DisputeType.ProfileReport, reason, TargetUserId: view.UserId);
            var result = await disputes.RaiseAsync(me, req);
            if (result.Succeeded) TempData["flash.success"] = "Thank you. An administrator will review your report.";
            else error = result.Error;
        }
        if (error is not null) TempData["flash.error"] = error;
        return RedirectToAction(nameof(Show), new { slug });
    }
}
