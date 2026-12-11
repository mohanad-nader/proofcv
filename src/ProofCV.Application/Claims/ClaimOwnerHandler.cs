using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;

namespace ProofCV.Application.Claims;

public sealed class ClaimOwnerRequirement : IAuthorizationRequirement;

// ======[ ClaimOwnerHandler ]=========  resource = the claim entity; second line of defence behind owner-filtered services
public sealed class ClaimOwnerHandler : AuthorizationHandler<ClaimOwnerRequirement, ProofCV.Domain.Entities.Claims.Claim>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context, ClaimOwnerRequirement requirement, ProofCV.Domain.Entities.Claims.Claim resource)
    {
        if (Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) && resource.OwnerId == id) context.Succeed(requirement);
        return Task.CompletedTask;
    }
}
