using System.Reflection;
using ProofCV.Application.Platform;

namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/health"), Authorize(Policy = Policies.AdminOnly)]
public sealed class HealthController(AdminQueries queries) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var asm = typeof(Program).Assembly;
        var version = asm.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "dev";
        return View(await queries.GetHealthAsync(version, System.IO.File.GetLastWriteTimeUtc(asm.Location), ct));
    }
}
