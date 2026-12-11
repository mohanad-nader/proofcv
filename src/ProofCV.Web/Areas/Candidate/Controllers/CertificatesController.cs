using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Enums;
using ProofCV.Web.Areas.Candidate.Models.Certificates;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate")]
[Route("candidate/certificates")]
[Authorize(Policy = Policies.CandidateOnly)]
public sealed class CertificatesController(CertificateQueries queries, ICertificateService certificates, IClaimService claims, IVerificationOrchestrator orchestrator) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index() => View(new IndexVm { Items = await queries.ListForCandidateAsync(User.GetUserId()) });

    [HttpPost("claim")]
    public async Task<IActionResult> Claim(ClaimVm vm)
    {
        if (!ModelState.IsValid) { TempData["flash.error"] = "Enter the credential id."; return RedirectToAction(nameof(Index)); }
        var r = await certificates.ClaimForCandidateAsync(User.GetUserId(), vm.PublicId);
        if (r.Succeeded) TempData["flash.success"] = "Credential added to your account."; else TempData["flash.error"] = r.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/add-to-cv")]
    public async Task<IActionResult> AddToCv(Guid id, AddToCvVm vm)
    {
        var userId = User.GetUserId();
        if (!ModelState.IsValid) { TempData["flash.error"] = "Choose training, education or achievement."; return RedirectToAction(nameof(Index)); }
        var cert = await queries.GetForCandidateAsync(userId, id);
        if (cert is null) return NotFound();
        if (cert.ClaimId is { } existing) { TempData["flash.info"] = "This credential is already on your profile."; return Redirect($"/candidate/claims/{existing}"); }
        var types = await claims.GetTypesAsync();
        var type = types.FirstOrDefault(t => t.Key == vm.ClaimTypeKey);
        if (type is null) { TempData["flash.error"] = "That claim type is not available."; return RedirectToAction(nameof(Index)); }

        var created = await claims.CreateAsync(userId, new CreateClaimRequest(type.Id, cert.Title, cert.OrganizationName, null, cert.IssuedAt, cert.ExpiresAt, false, null, null, cert.Id));
        if (!created.Succeeded) { TempData["flash.error"] = created.Error; return RedirectToAction(nameof(Index)); }
        var started = await orchestrator.StartAsync(userId, created.Value, VerificationMethod.IssuerRecord, new VerificationInput(CertificatePublicId: cert.PublicId));
        if (started.Succeeded) TempData["flash.success"] = "Added to your profile. Verification started.";
        else TempData["flash.warning"] = "Added to your profile, but verification did not start: " + started.Error;
        return Redirect($"/candidate/claims/{created.Value}");
    }
}
