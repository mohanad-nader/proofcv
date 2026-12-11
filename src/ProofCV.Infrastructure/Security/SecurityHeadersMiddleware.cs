using Microsoft.AspNetCore.Http;

namespace ProofCV.Infrastructure.Security;

// ======[ SecurityHeadersMiddleware ]=========
// Same-origin framing is allowed because D previews the generated PDF in an iframe. All JS must be external files (no inline scripts).
public sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private const string Csp = "default-src 'self'; img-src 'self' data:; style-src 'self' 'unsafe-inline'; script-src 'self'; frame-ancestors 'self'; base-uri 'self'; form-action 'self' https://github.com";

    public Task InvokeAsync(HttpContext ctx)
    {
        ctx.Response.OnStarting(() =>
        {
            var h = ctx.Response.Headers;
            h["X-Content-Type-Options"] = "nosniff";
            h["X-Frame-Options"] = "SAMEORIGIN";
            if (!h.ContainsKey("Referrer-Policy")) h["Referrer-Policy"] = "strict-origin-when-cross-origin";   // referee page overrides with no-referrer
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            h["Content-Security-Policy"] = Csp;
            return Task.CompletedTask;
        });
        return next(ctx);
    }
}
