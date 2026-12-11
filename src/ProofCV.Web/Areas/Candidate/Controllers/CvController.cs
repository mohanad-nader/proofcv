using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;
using ProofCV.Domain.Constants;
using ProofCV.Web.Areas.Candidate.Models;
using ProofCV.Web.Extensions;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate/cv"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class CvController(ICvService cv, ProfileService profiles, IClaimPublicQuery claims) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var id = User.GetUserId();
        var p = await profiles.GetAsync(id, ct);
        if (p is null) return NotFound();
        return View(new CvVm
        {
            Templates = cv.Templates, Claims = await claims.GetClaimsForCvAsync(id, null, ct), TemplateKey = p.TemplateKey,
            SectionOrder = SectionCatalog.Parse(p.SectionOrderJson), IsPublic = p.IsPublic, Slug = p.Slug
        });
    }

    [HttpPost("save")]
    public async Task<IActionResult> Save(CvSaveVm vm, CancellationToken ct)
    {
        var r = ModelState.IsValid
            ? await profiles.SaveCvPrefsAsync(User.GetUserId(), vm.TemplateKey, vm.SectionOrder, cv.Templates.Select(t => t.Key).ToList(), ct)
            : Result.Fail(ErrorCodes.Validation, "Choose a template.");
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? "CV preferences saved." : r.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("download")]
    public Task<IActionResult> Download(string? templateKey, Guid[]? claimIds, bool includeScore, bool includeEmail, string? sectionOrder, CancellationToken ct) =>
        RenderAsync(templateKey, claimIds, includeScore, includeEmail, sectionOrder, inline: false, ct);

    [HttpGet("preview.pdf")]
    public Task<IActionResult> Preview(string? templateKey, Guid[]? claimIds, bool includeScore, bool includeEmail, string? sectionOrder, CancellationToken ct) =>
        RenderAsync(templateKey, claimIds, includeScore, includeEmail, sectionOrder, inline: true, ct);

    private async Task<IActionResult> RenderAsync(string? templateKey, Guid[]? claimIds, bool score, bool email, string? sectionOrder, bool inline, CancellationToken ct)
    {
        var id = User.GetUserId();
        var p = await profiles.GetAsync(id, ct);
        if (p is null) return NotFound();
        if (!p.IsPublic)                                     // the QR must open a working page
        {
            TempData["flash.warning"] = "Make your profile public before exporting a CV, so the QR code opens a working page.";
            return RedirectToAction(nameof(Index));
        }
        var order = string.IsNullOrWhiteSpace(sectionOrder) ? null : SectionCatalog.Normalize(sectionOrder.Split(',', StringSplitOptions.RemoveEmptyEntries));
        var key = (templateKey ?? p.TemplateKey).Trim().ToLowerInvariant();
        if (!cv.Templates.Any(t => string.Equals(t.Key, key, StringComparison.OrdinalIgnoreCase))) key = p.TemplateKey;
        var options = new CvOptions(key, claimIds is { Length: > 0 } ? claimIds : null, order, score, email);
        var bytes = await cv.RenderPdfAsync(id, options, ct);
        Response.Headers.CacheControl = "private, no-store";
        return inline ? File(bytes, "application/pdf") : File(bytes, "application/pdf", $"ProofCV-{p.Slug}.pdf");
    }
}
