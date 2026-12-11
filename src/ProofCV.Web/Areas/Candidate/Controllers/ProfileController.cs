using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;
using ProofCV.Domain.Constants;
using ProofCV.Web.Areas.Candidate.Models;
using ProofCV.Web.Extensions;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate/profile"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class ProfileController(ProfileService profiles, IClaimPublicQuery claims, IConfiguration cfg, IClock clock) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var id = User.GetUserId();
        var p = await profiles.GetAsync(id, ct);
        if (p is null) return NotFound();
        var vm = new ProfileVm
        {
            Profile = p, ProfileUrl = PublicUrls.Profile(cfg, p.Slug), Claims = await claims.GetClaimsForCvAsync(id, null, ct),
            NextSlugChange = SlugRules.CanChange(p.SlugChangedAt, clock.UtcNow) ? null : p.SlugChangedAt!.Value.AddDays(90)
        };
        return View(vm);
    }

    [HttpPost("")]
    public async Task<IActionResult> Save(ProfileSaveVm vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["flash.error"] = "Please fix the highlighted fields."; return RedirectToAction(nameof(Index)); }
        var r = await profiles.UpdateAsync(User.GetUserId(), new UpdateProfileRequest(vm.Headline, vm.Summary, vm.Location, vm.ShowTrustScore,
            vm.AllowSearchEngines, vm.PublicEmail, vm.ShowPublicEmail), ct);
        return Done(r, "Profile saved.");
    }

    [HttpPost("slug")]
    public async Task<IActionResult> Slug(SlugVm vm, CancellationToken ct) =>
        ModelState.IsValid ? Done(await profiles.ChangeSlugAsync(User.GetUserId(), vm.Slug, ct), "Your public address was changed. Old links and QR codes in exported PDFs no longer work.")
                           : Done(Result.Fail(ErrorCodes.Validation, "Enter an address."), "");

    [HttpGet("slug-available")]
    public async Task<IActionResult> SlugAvailable(string? slug, CancellationToken ct)
    {
        var c = await profiles.IsSlugFreeAsync(User.GetUserId(), slug ?? "", ct);
        return Json(new { valid = c.Valid, available = c.Available, reason = c.Reason });
    }

    [HttpPost("visibility")]
    public async Task<IActionResult> Visibility(bool isPublic, CancellationToken ct) =>
        Done(await profiles.SetPublicAsync(User.GetUserId(), isPublic, ct), isPublic ? "Your profile is now public." : "Your profile is now private.");

    private IActionResult Done(Result r, string ok)
    {
        if (r.Succeeded) TempData["flash.success"] = ok;
        else if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        else TempData["flash.error"] = r.Error;
        return RedirectToAction(nameof(Index));
    }
}
