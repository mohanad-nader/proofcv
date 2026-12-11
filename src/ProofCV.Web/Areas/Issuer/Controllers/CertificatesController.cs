using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
using ProofCV.Application.Issuers;
using ProofCV.Domain.Constants;
using ProofCV.Web.Areas.Issuer.Models.Certificates;
using ProofCV.Web.Controllers.Public;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Issuer.Controllers;

[Area("Issuer")]
[Route("issuer/certificates")]
[Authorize(Policy = Policies.ApprovedIssuer)]
public sealed class CertificatesController(CertificateQueries queries, ICertificateService certificates, TemplateService templates, IConfiguration cfg) : Controller
{
    private static readonly string[] States = ["valid", "expired", "revoked"];

    [HttpGet("")]
    public async Task<IActionResult> Index(string? q, string? state, int page = 1)
    {
        state = States.Contains(state ?? "") ? state : null;
        return View(new IndexVm(await queries.ListAsync(User.GetUserId(), q, state, Math.Max(1, page), 20), q, state));
    }

    [HttpGet("issue")]
    public async Task<IActionResult> Issue() => View(new IssueVm { Templates = await templates.ListAsync(User.GetUserId(), true) });

    [HttpPost("issue")]
    public async Task<IActionResult> Issue(IssueVm vm)
    {
        var userId = User.GetUserId();
        vm.Templates = await templates.ListAsync(userId, true);
        if (!ModelState.IsValid) return View(vm);
        DateTime? expires = vm.ExpiresAt is { } d ? DateTime.SpecifyKind(d.Date.AddDays(1).AddSeconds(-1), DateTimeKind.Utc) : null;      // end of the chosen day, UTC
        var r = await certificates.IssueAsync(userId, new IssueCertificateRequest(vm.TemplateId!.Value, vm.RecipientName, vm.RecipientEmail, expires));
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        if (!r.Succeeded) { ModelState.AddModelError("", r.Error ?? "Could not issue the credential."); return View(vm); }
        TempData["flash.success"] = "Credential issued.";
        return RedirectToAction(nameof(Details), new { id = r.Value!.CertificateId });
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id)
    {
        var d = await queries.GetAsync(User.GetUserId(), id);
        if (d is null) return NotFound();
        return View(new DetailsVm { Detail = d, VerifyUrl = (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/') + "/verify/" + d.Row.PublicId });
    }

    [HttpPost("{id:guid}/revoke")]
    public async Task<IActionResult> Revoke(Guid id, RevokeVm vm)
    {
        if (!ModelState.IsValid) { TempData["flash.error"] = "A reason of 5 to 500 characters is required."; return RedirectToAction(nameof(Details), new { id }); }
        var r = await certificates.RevokeAsync(User.GetUserId(), id, vm.Reason);
        if (ResultMapper.Hard(this, r.ErrorCode) is { } hard) return hard;
        if (!r.Succeeded) TempData["flash.error"] = r.Error; else TempData["flash.success"] = "Credential revoked.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
