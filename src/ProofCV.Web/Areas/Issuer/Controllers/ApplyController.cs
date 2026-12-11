using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Abstractions;
using ProofCV.Web.Areas.Issuer.Models.Apply;
using ProofCV.Web.Controllers.Public;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Issuer.Controllers;

[Area("Issuer")]
[Route("issuer/apply")]
[Authorize]
public sealed class ApplyController(IIssuerService issuers) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index() => View(new IndexVm { Existing = await issuers.GetForMemberAsync(User.GetUserId()) });

    [HttpPost("")]
    public async Task<IActionResult> Submit(IndexVm vm)
    {
        var userId = User.GetUserId();
        vm.Existing = await issuers.GetForMemberAsync(userId);
        if (vm.Existing is not null) { TempData["flash.info"] = "You already have an organization."; return RedirectToAction(nameof(Index)); }
        if (!ModelState.IsValid) return View(nameof(Index), vm);
        var result = await issuers.ApplyAsync(userId, new IssuerApplicationRequest(vm.Name, vm.Description, vm.Website, vm.ContactEmail, vm.ApplicationNote, ResultMapper.SplitDomains(vm.DomainsCsv)));
        if (!result.Succeeded) { TempData["flash.error"] = result.Error; return View(nameof(Index), vm); }
        TempData["flash.success"] = "Application sent. An administrator will review it.";
        return RedirectToAction(nameof(Index));
    }
}
