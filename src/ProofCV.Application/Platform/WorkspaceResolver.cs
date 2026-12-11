namespace ProofCV.Application.Platform;

public sealed record WorkspaceEntry(string Key, string Label, string Url, string Icon, bool IsEntryPoint);

// ======[ WorkspaceResolver ]=========
// Order used by /workspace: Admin, Issuer (only with an approved organization), Recruiter, Candidate.
public sealed class WorkspaceResolver(IUserRoleService roles, IIssuerService issuers)
{
    public async Task<IReadOnlyList<WorkspaceEntry>> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var held = await roles.GetRolesAsync(userId, ct);
        var org = await issuers.GetForMemberAsync(userId, ct);
        var list = new List<WorkspaceEntry>();
        if (held.Contains(RoleNames.Admin)) list.Add(new("admin", "Administration", "/admin", "shield-lock", true));
        if (held.Contains(RoleNames.Issuer) && org is { Status: IssuerStatus.Approved }) list.Add(new("issuer", "Issuer", "/issuer", "patch-check", true));
        else if (org is null) list.Add(new("issuer-apply", "Become an issuer", "/issuer/apply", "building-add", false));   // switcher only, never a redirect target
        if (held.Contains(RoleNames.Recruiter)) list.Add(new("recruiter", "Recruiter", "/recruiter", "briefcase", true));
        if (held.Contains(RoleNames.Candidate)) list.Add(new("candidate", "Candidate", "/candidate", "person-badge", true));
        return list;
    }

    public async Task<string?> GetLandingUrlAsync(Guid userId, CancellationToken ct = default) =>
        (await GetAsync(userId, ct)).FirstOrDefault(e => e.IsEntryPoint)?.Url;
}
