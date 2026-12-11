using ProofCV.Application.Claims;
using ProofCV.Web.Areas.Candidate.Models;

namespace ProofCV.Web.Areas.Candidate.Controllers;

[Area("Candidate"), Route("candidate/claims/{claimId:guid}/evidence"), Authorize(Policy = Policies.CandidateOnly)]
public sealed class EvidenceController(EvidenceService evidence) : Controller
{
    [HttpPost("file")]
    public async Task<IActionResult> Upload(Guid claimId, string label, IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) { TempData["flash.error"] = "Choose a file."; return Back(claimId); }
        await using var stream = file.OpenReadStream();
        return Done(await evidence.AddFileAsync(User.GetUserId(), claimId, label, stream, file.FileName, ct), claimId, "File added.");
    }

    [HttpPost("url")]
    public async Task<IActionResult> AddUrl(Guid claimId, EvidenceUrlVm vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) { TempData["flash.error"] = "Enter a link and a label."; return Back(claimId); }
        return Done(await evidence.AddUrlAsync(User.GetUserId(), claimId, vm.Label, vm.Url, vm.IsPublic, ct), claimId, "Link added.");
    }

    [HttpPost("{evidenceId:guid}/remove")]
    public async Task<IActionResult> Remove(Guid claimId, Guid evidenceId, CancellationToken ct) => Done(await evidence.RemoveAsync(User.GetUserId(), claimId, evidenceId, ct), claimId, "Evidence removed.");

    [HttpPost("{evidenceId:guid}/visibility")]
    public async Task<IActionResult> Visibility(Guid claimId, Guid evidenceId, bool isPublic, CancellationToken ct) => Done(await evidence.SetPublicAsync(User.GetUserId(), claimId, evidenceId, isPublic, ct), claimId, "Visibility updated.");

    private IActionResult Done(Result r, Guid claimId, string ok)
    {
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? ok : r.Error;
        return Back(claimId);
    }
    private IActionResult Done<T>(Result<T> r, Guid claimId, string ok) => Done(new Result(r.Succeeded, r.ErrorCode, r.Error), claimId, ok);
    private IActionResult Back(Guid claimId) => Redirect($"/candidate/claims/{claimId}#evidence");
}
