using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;
using System.Security.Claims;
namespace ProofCV.Application.Issuers;

// ======[ OrgScope ]=========  every issuer-side query resolves the organization from membership
public static class OrgScope
{
    public static async Task<Guid?> ApprovedOrgIdAsync(IAppDbContext db, Guid userId, CancellationToken ct = default)
    {
        var id = await db.OrganizationMembers.AsNoTracking()
            .Where(m => m.UserId == userId && m.Organization!.Status == IssuerStatus.Approved)
            .Select(m => (Guid?)m.OrganizationId).FirstOrDefaultAsync(ct);
        return id;
    }
}

public sealed class ApprovedIssuerRequirement : IAuthorizationRequirement;

// Scoped, so the cache lives for one request.
public sealed class ApprovedIssuerHandler(IAppDbContext db) : AuthorizationHandler<ApprovedIssuerRequirement>
{
    private readonly Dictionary<Guid, bool> _cache = [];
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context, ApprovedIssuerRequirement requirement)
    {
        if (!Guid.TryParse(context.User.FindFirstValue(ClaimTypes.NameIdentifier), out var uid)) return;
        if (!_cache.TryGetValue(uid, out var ok)) _cache[uid] = ok = await OrgScope.ApprovedOrgIdAsync(db, uid) is not null;
        if (ok) context.Succeed(requirement);
    }
}
