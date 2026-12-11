using Microsoft.AspNetCore.Http;

namespace ProofCV.Infrastructure.Security;

// ======[ ClientIp ]=========
// X-Forwarded-For is only honoured when UseForwardedHeaders is configured for known proxies (Proxy:KnownNetworks);
// by then RemoteIpAddress already holds the forwarded address, so reading it here is always the right thing.
public static class ClientIp
{
    public static string Of(HttpContext ctx) => ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
