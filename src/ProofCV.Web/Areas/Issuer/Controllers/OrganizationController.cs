using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Issuers;
using ProofCV.Domain.Constants;
using ProofCV.Web.Areas.Issuer.Models.Organization;
using ProofCV.Web.Controllers.Public;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Issuer.Controllers;

[Area("Issuer")]
[Route("issuer/organization")]
[Authorize(Policy = Policies.ApprovedIssuer)]
public sealed class OrganizationController(IssuerService issuers, IFileStorage files) : Controller
{
    private const long MaxLogoBytes = 1_048_576;

    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var o = await issuers.GetEditAsync(User.GetUserId());
        if (o is null) return Forbid();
        return View(new IndexVm { Name = o.Name, Description = o.Description, Website = o.Website, ContactEmail = o.ContactEmail, DomainsCsv = string.Join(", ", o.Domains), Status = o.Status, ReviewNote = o.ReviewNote, HasLogo = o.LogoPath is not null });
    }

    [HttpPost("")]
    public async Task<IActionResult> Save(IndexVm vm)
    {
        if (!ModelState.IsValid) return View(nameof(Index), vm);
        var r = await issuers.UpdateProfileAsync(User.GetUserId(), new IssuerApplicationRequest(vm.Name, vm.Description, vm.Website, vm.ContactEmail, "", ResultMapper.SplitDomains(vm.DomainsCsv)));
        if (ResultMapper.Hard(this, r.ErrorCode) is { } hard) return hard;
        if (!r.Succeeded) { TempData["flash.error"] = r.Error; return View(nameof(Index), vm); }
        TempData["flash.success"] = "Organization profile saved.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("logo")]
    public async Task<IActionResult> Logo(IFormFile? file)
    {
        if (file is null || file.Length == 0) { TempData["flash.error"] = "Choose a PNG or JPG file."; return RedirectToAction(nameof(Index)); }
        if (file.Length > MaxLogoBytes) { TempData["flash.error"] = "The logo must be 1 MB or smaller."; return RedirectToAction(nameof(Index)); }
        var kind = await SniffAsync(file);
        if (kind is null) { TempData["flash.error"] = "Only PNG and JPG images are accepted."; return RedirectToAction(nameof(Index)); }
        await using var stream = file.OpenReadStream();
        var stored = await files.SaveAsync(stream, "logo" + (kind == "image/png" ? ".png" : ".jpg"), kind, "logos");
        var r = await issuers.SetLogoAsync(User.GetUserId(), stored.StoredPath);
        if (!r.Succeeded) { await files.DeleteAsync(stored.StoredPath); return ResultMapper.Hard(this, r.ErrorCode) ?? RedirectToAction(nameof(Index)); }
        if (!string.IsNullOrEmpty(r.Value)) await files.DeleteAsync(r.Value);
        TempData["flash.success"] = "Logo updated.";
        return RedirectToAction(nameof(Index));
    }

    // Own logo, served from private storage.
    [HttpGet("logo")]
    public async Task<IActionResult> LogoImage()
    {
        var o = await issuers.GetEditAsync(User.GetUserId());
        if (o?.LogoPath is null) return NotFound();
        var s = await files.OpenReadAsync(o.LogoPath);
        if (s is null) return NotFound();
        var head = new byte[4]; var n = await s.ReadAsync(head); s.Position = 0;
        return File(s, n >= 4 && head[0] == 0x89 ? "image/png" : "image/jpeg");
    }

    private static async Task<string?> SniffAsync(IFormFile f)
    {
        var b = new byte[4];
        await using var s = f.OpenReadStream();
        if (await s.ReadAsync(b) < 3) return null;
        if (b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4E && b[3] == 0x47) return "image/png";
        if (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF) return "image/jpeg";
        return null;
    }
}
