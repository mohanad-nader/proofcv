using Microsoft.AspNetCore.RateLimiting;
using ProofCV.Infrastructure.Security;

namespace ProofCV.Web.Controllers.Public;

// ======[ RefereeController ]=========  no account needed. GET never changes state, POST consumes the single-use token.
[AllowAnonymous, Route("r/{token}"), EnableRateLimiting(RateLimitPolicies.Referee)]
public sealed class RefereeController(IRefereeService referees) : Controller
{
    private const string ShowView = "~/Views/Public/Referee/Show.cshtml";
    private const string InvalidView = "~/Views/Public/Referee/Invalid.cshtml";
    private const string ThanksView = "~/Views/Public/Referee/Thanks.cshtml";

    private void Harden()
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["Referrer-Policy"] = "no-referrer";            // the token is in the URL, never leak it
        Response.Headers["X-Robots-Tag"] = "noindex";
    }

    [HttpGet("")]
    public async Task<IActionResult> Show(string token, CancellationToken ct)
    {
        Harden();
        var res = await referees.PreviewAsync(token, ct);
        return res.Succeeded ? View(ShowView, res.Value) : View(InvalidView);
    }

    [HttpPost("")]
    public async Task<IActionResult> Respond(string token, RefereeResponse response, string? reason, CancellationToken ct)
    {
        Harden();
        var res = await referees.RespondAsync(token, response, reason, ClientIp.Of(HttpContext), ct);
        if (res.ErrorCode == ErrorCodes.Validation) { TempData["flash.error"] = res.Error; return Redirect($"/r/{Uri.EscapeDataString(token)}"); }
        return res.Succeeded ? View(ThanksView, response) : View(InvalidView);
    }
}
