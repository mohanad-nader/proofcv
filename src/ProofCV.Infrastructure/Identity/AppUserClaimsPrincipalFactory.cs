using Microsoft.Extensions.Options;
using SysClaim = System.Security.Claims.Claim;

namespace ProofCV.Infrastructure.Identity;

// ======[ AppUserClaimsPrincipalFactory ]=========  adds the display_name claim
public sealed class AppUserClaimsPrincipalFactory(UserManager<ApplicationUser> users, RoleManager<ApplicationRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<ApplicationUser, ApplicationRole>(users, roles, options)
{
    protected override async Task<System.Security.Claims.ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new SysClaim("display_name", user.DisplayName ?? ""));
        return identity;
    }
}
