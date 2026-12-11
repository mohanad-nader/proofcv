using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using ProofCV.Application.Certificates;
using ProofCV.Domain.Constants;
using ProofCV.Web.Areas.Issuer.Models.Recipients;
using ProofCV.Web.Extensions;
namespace ProofCV.Web.Areas.Issuer.Controllers;

[Area("Issuer")]
[Route("issuer/recipients")]
[Authorize(Policy = Policies.ApprovedIssuer)]
public sealed class RecipientsController(CertificateQueries queries) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1) => View(new IndexVm(await queries.RecipientsAsync(User.GetUserId(), Math.Max(1, page), 20)));
}
