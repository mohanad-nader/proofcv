using ProofCV.Application.Platform;

namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin"), Authorize(Policy = Policies.AdminOnly)]
public sealed class HomeController(AdminQueries queries) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(CancellationToken ct) => View(await queries.GetOverviewAsync(ct));
}
