using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
using ProofCV.Domain.Constants;
namespace ProofCV.Web.Controllers.Public;

public sealed record VerifyShowVm(CertificatePublicView Certificate, string DisplayId, string QrUrl);

// ======[ VerifyController ]=========  public certificate verification, never shows the recipient email
[AllowAnonymous]
[Route("verify/{publicId}")]
[EnableRateLimiting(RateLimitPolicies.PublicLookup)]
public sealed class VerifyController(ICertificatePublicQuery query, IQrCodeService qr, IConfiguration cfg) : Controller
{
    private const string ShowView = "~/Views/Public/Verify/Show.cshtml", NotFoundView = "~/Views/Public/Verify/NotFound.cshtml";

    [HttpGet("")]
    public async Task<IActionResult> Show(string publicId, CancellationToken ct)
    {
        Response.Headers["X-Robots-Tag"] = "noindex";
        var id = PublicIdGenerator.Normalize(publicId);
        var view = id is null ? null : await query.GetByPublicIdAsync(id, ct);
        if (view is null) { Response.StatusCode = StatusCodes.Status404NotFound; return View(NotFoundView); }
        return View(ShowView, new VerifyShowVm(view, PublicIdGenerator.Format(view.PublicId), $"/verify/{view.PublicId}/qr.png"));
    }

    [HttpGet("qr.png")]
    public async Task<IActionResult> Qr(string publicId, CancellationToken ct)
    {
        Response.Headers["X-Robots-Tag"] = "noindex";
        var id = PublicIdGenerator.Normalize(publicId);
        if (id is null || await query.GetByPublicIdAsync(id, ct) is null) return NotFound();
        var url = (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/') + "/verify/" + id;
        Response.Headers.CacheControl = "public, max-age=3600";
        return File(qr.RenderPng(url), "image/png");
    }
}
