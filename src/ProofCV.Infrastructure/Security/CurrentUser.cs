using System.Security.Claims;
using Microsoft.AspNetCore.Http;

namespace ProofCV.Infrastructure.Security;

// ======[ CurrentUser ]=========
// Reads the HTTP context. In background jobs there is no context, so every member is null/false.
public sealed class CurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;
    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;
    public Guid? UserId => Guid.TryParse(Principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : null;
    public string? Email => Principal?.FindFirstValue(ClaimTypes.Email);
    public string? IpAddress => accessor.HttpContext is { } ctx ? ClientIp.Of(ctx) : null;
    public bool IsInRole(string role) => Principal?.IsInRole(role) == true;
}
