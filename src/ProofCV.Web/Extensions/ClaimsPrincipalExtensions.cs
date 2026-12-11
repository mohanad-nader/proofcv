using System.Security.Claims;

namespace ProofCV.Web.Extensions;

// ======[ ClaimsPrincipalExtensions ]=========  the acting user id, never read from a form field
public static class ClaimsPrincipalExtensions
{
    public static Guid GetUserId(this ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : throw new InvalidOperationException("No authenticated user id on the principal.");

    public static string GetDisplayName(this ClaimsPrincipal user) => user.FindFirstValue("display_name") ?? user.Identity?.Name ?? "";
}
