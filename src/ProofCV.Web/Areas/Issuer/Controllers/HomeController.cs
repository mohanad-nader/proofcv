using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Certificates;
using ProofCV.Domain.Constants;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Issuer.Controllers;

[Area("Issuer")]
[Route("issuer")]
[Authorize(Policy = Policies.ApprovedIssuer)]
public sealed class HomeController(CertificateQueries queries) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index()
    {
        var data = await queries.HomeAsync(User.GetUserId());
        return data is null ? Forbid() : View(data);
    }
}
