using ProofCV.Application.Claims;
using ProofCV.Domain.Entities.Claims;

namespace ProofCV.Web.Controllers.Public;

// ======[ EvidenceDownloadController ]=========  owner (ClaimOwner policy) or Admin only; everyone else gets the same 404 as a missing file
[Authorize, Route("evidence/{id:guid}")]
public sealed class EvidenceDownloadController(EvidenceService evidence, IFileStorage storage, IAuthorizationService authz) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Get(Guid id, CancellationToken ct)
    {
        var info = await evidence.FindForDownloadAsync(id, ct);
        if (info is null) return NotFound();
        var allowed = User.IsInRole(RoleNames.Admin) || (await authz.AuthorizeAsync(User, new Claim { OwnerId = info.OwnerId }, Policies.ClaimOwner)).Succeeded;
        if (!allowed) return NotFound();
        var stream = await storage.OpenReadAsync(info.StoredPath, ct);
        if (stream is null) return NotFound();

        Response.Headers.CacheControl = "private, no-store";
        Response.Headers.XContentTypeOptions = "nosniff";
        return File(stream, info.ContentType, info.FileName);        // sets Content-Disposition: attachment
    }
}
