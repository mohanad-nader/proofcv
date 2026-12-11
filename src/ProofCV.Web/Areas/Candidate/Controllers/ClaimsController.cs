using ProofCV.Application.Claims;
using ProofCV.Web.Areas.Candidate.Models;
using Microsoft.AspNetCore.RateLimiting;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate/claims"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class ClaimsController(IClaimService claims, ClaimQueries queries, IVerificationOrchestrator verification, IDisputeService disputes) : Controller
{
    // ======[ List ]=========
    [HttpGet("")]
    public async Task<IActionResult> Index(int? type, ClaimStatus? status, bool archived = false, int page = 1, CancellationToken ct = default)
    {
        ViewBag.Types = await claims.GetTypesAsync(ct); ViewBag.Type = type; ViewBag.Status = status; ViewBag.Archived = archived;
        return View(await queries.ListAsync(User.GetUserId(), type, status, archived, Math.Max(1, page), 20, ct));
    }

    // ======[ Create ]=========
    [HttpGet("create")]
    public async Task<IActionResult> Create(int? typeId, CancellationToken ct)
    {
        var types = await claims.GetTypesAsync(ct);
        if (typeId is null) return View("ChooseType", types);
        var type = types.FirstOrDefault(t => t.Id == typeId);
        return type is null ? NotFound() : View("Form", new ClaimFormVm { ClaimTypeId = type.Id, Type = type });
    }

    [HttpPost("create")]
    public async Task<IActionResult> Create(ClaimFormVm vm, CancellationToken ct)
    {
        var type = (await claims.GetTypesAsync(ct)).FirstOrDefault(t => t.Id == vm.ClaimTypeId);
        if (type is null) return NotFound();
        vm.Type = type;
        if (!ModelState.IsValid) return View("Form", vm);
        var res = await claims.CreateAsync(User.GetUserId(), ToCreate(vm), ct);
        if (!res.Succeeded) { ModelState.AddModelError(string.Empty, res.Error ?? "Could not save the claim."); return View("Form", vm); }
        TempData["flash.success"] = "Claim created. It is self-claimed until you verify it.";
        return RedirectToAction(nameof(Details), new { id = res.Value });
    }

    // ======[ Details ]=========
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Details(Guid id, CancellationToken ct)
    {
        var d = await queries.GetDetailAsync(User.GetUserId(), id, ct);
        return d is null ? NotFound() : View(d);
    }

    // ======[ Edit ]=========
    [HttpGet("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, CancellationToken ct)
    {
        var d = await queries.GetDetailAsync(User.GetUserId(), id, ct);
        if (d is null) return NotFound();
        return View("Form", new ClaimFormVm
        {
            Id = id, ClaimTypeId = d.Type.Id, Type = d.Type, Title = d.Title, Organization = d.Organization, Description = d.Description, StartDate = d.StartDate, EndDate = d.EndDate,
            IsCurrent = d.IsCurrent, Data = d.Data.ToDictionary(x => x.Key, x => x.Value), SkillsCsv = string.Join(", ", d.Skills)
        });
    }

    [HttpPost("{id:guid}/edit")]
    public async Task<IActionResult> Edit(Guid id, ClaimFormVm vm, CancellationToken ct)
    {
        var userId = User.GetUserId();
        var detail = await queries.GetDetailAsync(userId, id, ct);
        if (detail is null) return NotFound();
        vm.Id = id; vm.Type = detail.Type; vm.ClaimTypeId = detail.Type.Id;
        if (!ModelState.IsValid) return View("Form", vm);
        var before = detail.Status;
        var res = await claims.UpdateAsync(userId, id, new UpdateClaimRequest(vm.Title, vm.Organization, vm.Description, vm.StartDate, vm.EndDate, vm.IsCurrent, vm.Data, Skills(vm.SkillsCsv)), ct);
        if (res.ErrorCode == ErrorCodes.NotFound) return NotFound();
        if (!res.Succeeded) { ModelState.AddModelError(string.Empty, res.Error ?? "Could not save the claim."); return View("Form", vm); }

        var after = await queries.GetStatusAsync(userId, id, ct);
        if (before != ClaimStatus.SelfClaimed && after == ClaimStatus.SelfClaimed) TempData["flash.warning"] = "You changed identifying details, so earlier verification was reset. Verify the claim again.";
        else TempData["flash.success"] = "Claim saved.";
        return RedirectToAction(nameof(Details), new { id });
    }

    // ======[ Small actions ]=========
    [HttpPost("{id:guid}/archive")] public async Task<IActionResult> Archive(Guid id, bool archived, CancellationToken ct) => Done(await claims.ArchiveAsync(User.GetUserId(), id, archived, ct), id, archived ? "Claim archived." : "Claim restored.");
    [HttpPost("{id:guid}/visibility")] public async Task<IActionResult> Visibility(Guid id, bool isPublic, CancellationToken ct) => Done(await claims.SetVisibilityAsync(User.GetUserId(), id, isPublic, ct), id, isPublic ? "Claim is public on your profile." : "Claim is private.");

    [HttpPost("reorder")]
    public async Task<IActionResult> Reorder([FromBody] Guid[] ids, CancellationToken ct) { await claims.ReorderAsync(User.GetUserId(), ids ?? [], ct); return NoContent(); }

    // ======[ Verify ]=========
    [HttpPost("{id:guid}/verify"), EnableRateLimiting(RateLimitPolicies.VerifyApi)]
    public async Task<IActionResult> Verify(Guid id, VerifyVm vm, CancellationToken ct)
    {
        if (!Enum.TryParse<VerificationMethod>(vm.Method, true, out var method)) { TempData["flash.error"] = "Choose a verification method."; return Back(id); }
        var res = await verification.StartAsync(User.GetUserId(), id, method, new VerificationInput(vm.Url, vm.Email, vm.RefereeName, vm.RefereeEmail, null, vm.ExternalHandle, vm.CertificatePublicId, vm.RepoFullName), ct);
        if (res.ErrorCode == ErrorCodes.NotFound) return NotFound();
        if (res.Succeeded) TempData["flash.success"] = method is VerificationMethod.Email or VerificationMethod.Referee ? "Request sent. The claim stays pending until it is answered." : "Check finished. See the history below.";
        else TempData["flash.error"] = res.Error;
        return Back(id);
    }

    [HttpPost("{id:guid}/dispute")]
    public async Task<IActionResult> Dispute(Guid id, DisputeVm vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["flash.error"] = "Please explain the problem in 10 to 2000 characters."; return Back(id); }
        if (await queries.GetStatusAsync(User.GetUserId(), id, ct) is null) return NotFound();
        var res = await disputes.RaiseAsync(User.GetUserId(), new RaiseDisputeRequest(DisputeType.ClaimChallenge, vm.Reason, ClaimId: id), ct);
        TempData[res.Succeeded ? "flash.success" : "flash.error"] = res.Succeeded ? "Your report was sent to the administrators." : res.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    private IActionResult Done(Result r, Guid id, string ok)
    {
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? ok : r.Error;
        return RedirectToAction(nameof(Details), new { id });
    }
    private IActionResult Back(Guid id) => Redirect($"/candidate/claims/{id}#verification");
    private static CreateClaimRequest ToCreate(ClaimFormVm v) => new(v.ClaimTypeId, v.Title, v.Organization, v.Description, v.StartDate, v.EndDate, v.IsCurrent, v.Data, Skills(v.SkillsCsv));
    private static List<string> Skills(string? csv) => (csv ?? "").Split(',', ';', '\n').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
}
