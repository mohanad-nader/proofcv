using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Issuers;
using ProofCV.Domain.Enums;
namespace ProofCV.Application.Issuers;

public sealed class IssuerService(IAppDbContext db, IClock clock, IAuditLogger audit, INotificationService notify,
    IUserRoleService roles, IConfiguration cfg) : IIssuerService
{
    private string Base => (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/');

    // ======[ Apply ]=========
    public async Task<Result<Guid>> ApplyAsync(Guid userId, IssuerApplicationRequest request, CancellationToken ct = default)
    {
        var err = OrganizationValidator.Validate(request, true, out var domains);
        if (err is not null) return Result<Guid>.Fail(ErrorCodes.Validation, err);
        if (await db.OrganizationMembers.AnyAsync(m => m.UserId == userId))
            return Result<Guid>.Fail(ErrorCodes.Conflict, "You already belong to an organization.");   // one org per user in v1
        var org = new Organization
        {
            Name = request.Name.Trim(), Description = request.Description?.Trim(), Website = request.Website?.Trim(),
            ContactEmail = request.ContactEmail.Trim().ToLowerInvariant(), ApplicationNote = request.ApplicationNote.Trim(), Status = IssuerStatus.Pending
        };
        foreach (var d in domains) org.Domains.Add(new OrganizationDomain { Domain = d });
        org.Members.Add(new OrganizationMember { UserId = userId, IsOwner = true, AddedAt = clock.UtcNow });
        db.Organizations.Add(org);
        await db.SaveChangesAsync();
        await audit.LogAsync(AuditActions.IssuerApplied, "Organization", org.Id.ToString(), new { org.Name });
        var admins = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id where r.Name == RoleNames.Admin select ur.UserId).Distinct().ToListAsync();
        foreach (var a in admins)
            await notify.NotifyAsync(new NotificationRequest(a, NotificationType.SystemMessage, "New issuer application",
                $"{org.Name} applied to become an issuer.", $"/admin/issuers/{org.Id}"));
        return Result<Guid>.Ok(org.Id);
    }

    // ======[ Admin decisions ]=========
    public async Task<Result> ApproveAsync(Guid adminId, Guid organizationId, CancellationToken ct = default)
    {
        var org = await db.Organizations.Include(o => o.Members).FirstOrDefaultAsync(o => o.Id == organizationId);
        if (org is null) return Result.Fail(ErrorCodes.NotFound, "Organization not found.");
        var owner = org.Members.FirstOrDefault(m => m.IsOwner) ?? org.Members.FirstOrDefault();
        if (owner is null) return Result.Fail(ErrorCodes.Validation, "Organization has no member.");
        org.Status = IssuerStatus.Approved; org.ReviewedById = adminId; org.ReviewedAt = clock.UtcNow; org.ReviewNote = null;
        await db.SaveChangesAsync();
        var role = await roles.AddToRoleAsync(owner.UserId, RoleNames.Issuer);
        if (!role.Succeeded) return role;
        await audit.LogAsync(AuditActions.IssuerApproved, "Organization", org.Id.ToString());
        await Decision(org, owner.UserId, "Approved", "Your organization was approved. You can now issue credentials.", "");
        return Result.Ok();
    }

    public async Task<Result> RejectAsync(Guid adminId, Guid organizationId, string note, CancellationToken ct = default) =>
        await Decide(adminId, organizationId, note, IssuerStatus.Rejected, AuditActions.IssuerRejected, "Rejected");

    public async Task<Result> SuspendAsync(Guid adminId, Guid organizationId, string note, CancellationToken ct = default) =>
        await Decide(adminId, organizationId, note, IssuerStatus.Suspended, AuditActions.IssuerSuspended, "Suspended");

    private async Task<Result> Decide(Guid adminId, Guid orgId, string note, IssuerStatus status, string action, string label)
    {
        note = (note ?? "").Trim();
        if (note.Length is < 3 or > 1000) return Result.Fail(ErrorCodes.Validation, "A note of 3 to 1000 characters is required.");
        var org = await db.Organizations.Include(o => o.Members).FirstOrDefaultAsync(o => o.Id == orgId);
        if (org is null) return Result.Fail(ErrorCodes.NotFound, "Organization not found.");
        org.Status = status; org.ReviewedById = adminId; org.ReviewedAt = clock.UtcNow; org.ReviewNote = note;
        await db.SaveChangesAsync();
        await audit.LogAsync(action, "Organization", org.Id.ToString(), new { note });
        var owner = org.Members.FirstOrDefault(m => m.IsOwner);
        if (owner is not null) await Decision(org, owner.UserId, label, $"Your organization status is now {label.ToLowerInvariant()}.", note);
        return Result.Ok();
    }

    private async Task Decision(Organization org, Guid userId, string decision, string body, string note)
    {
        var name = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.DisplayName).FirstOrDefaultAsync() ?? "";
        await notify.NotifyAsync(new NotificationRequest(userId, NotificationType.IssuerDecision, $"Issuer application: {decision}", body, "/issuer/apply",
            "issuer-decision", new Dictionary<string, string>
            { ["DisplayName"] = name, ["OrganizationName"] = org.Name, ["Decision"] = decision, ["Note"] = note, ["Link"] = Base + "/issuer/apply" }));
    }

    // ======[ Reads and profile ]=========
    public async Task<OrganizationView?> GetForMemberAsync(Guid userId, CancellationToken ct = default) =>
        await db.OrganizationMembers.AsNoTracking().Where(m => m.UserId == userId)
            .Select(m => new OrganizationView(m.OrganizationId, m.Organization!.Name, m.Organization.Status, m.Organization.ReviewNote, m.Organization.ContactEmail, m.Organization.Website))
            .FirstOrDefaultAsync(ct);

    public async Task<OrganizationEdit?> GetEditAsync(Guid userId)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return null;
        var o = await db.Organizations.AsNoTracking().Include(x => x.Domains).FirstAsync(x => x.Id == orgId);
        return new OrganizationEdit(o.Name, o.Description, o.Website, o.ContactEmail, o.Domains.Select(d => d.Domain).OrderBy(d => d).ToList(), o.LogoPath, o.Status, o.ReviewNote);
    }

    public async Task<Result> UpdateProfileAsync(Guid userId, IssuerApplicationRequest request)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return Result.Fail(ErrorCodes.Forbidden, "Not allowed.");
        var err = OrganizationValidator.Validate(request, false, out var domains);
        if (err is not null) return Result.Fail(ErrorCodes.Validation, err);
        var org = await db.Organizations.Include(o => o.Domains).FirstAsync(o => o.Id == orgId);
        org.Name = request.Name.Trim(); org.Description = request.Description?.Trim(); org.Website = request.Website?.Trim(); org.ContactEmail = request.ContactEmail.Trim().ToLowerInvariant();
        foreach (var d in org.Domains.Where(d => !domains.Contains(d.Domain)).ToList()) db.OrganizationDomains.Remove(d);
        foreach (var d in domains.Where(d => org.Domains.All(x => x.Domain != d))) org.Domains.Add(new OrganizationDomain { Domain = d });
        await db.SaveChangesAsync();
        return Result.Ok();
    }

    public async Task<Result<string?>> SetLogoAsync(Guid userId, string storedPath)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return Result<string?>.Fail(ErrorCodes.Forbidden, "Not allowed.");
        var org = await db.Organizations.FirstAsync(o => o.Id == orgId);
        var old = org.LogoPath; org.LogoPath = storedPath; await db.SaveChangesAsync();
        return Result<string?>.Ok(old);                         // caller deletes the old file
    }
}

public sealed record OrganizationEdit(string Name, string? Description, string? Website, string ContactEmail, IReadOnlyList<string> Domains, string? LogoPath, IssuerStatus Status, string? ReviewNote);
