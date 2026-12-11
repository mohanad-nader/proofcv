using ProofCV.Application.Platform;

namespace ProofCV.Web.Controllers;

[Authorize, Route("workspace")]
public sealed class WorkspaceController(WorkspaceResolver workspaces) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct) => Redirect(await workspaces.GetLandingUrlAsync(User.GetUserId(), ct) ?? "/");
}
