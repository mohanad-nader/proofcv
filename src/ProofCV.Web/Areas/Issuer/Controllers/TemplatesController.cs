using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Certificates;
using ProofCV.Application.Issuers;
using ProofCV.Domain.Constants;
using ProofCV.Web.Areas.Issuer.Models.Templates;
using ProofCV.Web.Controllers.Public;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Issuer.Controllers;

[Area("Issuer")]
[Route("issuer/templates")]
[Authorize(Policy = Policies.ApprovedIssuer)]
public sealed class TemplatesController(TemplateService templates, IssuerService issuers) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index() => View(await templates.ListAsync(User.GetUserId()));

    [HttpGet("create")]
    public IActionResult Create() => View("Edit", new EditVm());

    [HttpPost("create")]
    public async Task<IActionResult> Create(EditVm vm)
    {
        if (!ModelState.IsValid) return View("Edit", vm);
        var r = await templates.CreateAsync(User.GetUserId(), new TemplateInput(vm.Name, vm.TitleText, vm.BodyText, vm.ValidityMonths, vm.AccentColor));
        if (ResultMapper.Hard(this, r.ErrorCode) is { } hard) return hard;
        if (!r.Succeeded) { ModelState.AddModelError("", r.Error ?? "Could not save."); return View("Edit", vm); }
        TempData["flash.success"] = "Template created.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id)
    {
        var t = await templates.GetAsync(User.GetUserId(), id);
        return t is null ? NotFound() : View(new EditVm { Id = t.Id, Name = t.Name, TitleText = t.TitleText, BodyText = t.BodyText, ValidityMonths = t.ValidityMonths, AccentColor = t.AccentColor });
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, EditVm vm)
    {
        vm.Id = id;
        if (!ModelState.IsValid) return View(vm);
        var r = await templates.UpdateAsync(User.GetUserId(), id, new TemplateInput(vm.Name, vm.TitleText, vm.BodyText, vm.ValidityMonths, vm.AccentColor));
        if (ResultMapper.Hard(this, r.ErrorCode) is { } hard) return hard;
        if (!r.Succeeded) { ModelState.AddModelError("", r.Error ?? "Could not save."); return View(vm); }
        TempData["flash.success"] = "Template saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/toggle")]
    public async Task<IActionResult> Toggle(Guid id)
    {
        var r = await templates.ToggleAsync(User.GetUserId(), id);
        if (ResultMapper.Hard(this, r.ErrorCode) is { } hard) return hard;
        TempData["flash.success"] = "Template updated.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet("{id:guid}/preview")]
    public async Task<IActionResult> Preview(Guid id)
    {
        var userId = User.GetUserId();
        var t = await templates.GetAsync(userId, id); var org = await issuers.GetEditAsync(userId);
        if (t is null || org is null) return NotFound();
        var values = new Dictionary<string, string>
        { ["RecipientName"] = "Sample Recipient", ["IssueDate"] = DateTime.UtcNow.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), ["CertificateTitle"] = t.Name, ["OrganizationName"] = org.Name };
        return View(new PreviewVm(TemplateRenderer.RenderPlain(t.TitleText, values), TemplateRenderer.RenderPlain(t.BodyText, values), t.AccentColor, org.Name));
    }
}
