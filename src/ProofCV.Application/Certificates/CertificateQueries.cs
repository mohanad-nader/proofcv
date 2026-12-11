using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Issuers;
using ProofCV.Domain.Entities.Issuers;
using ProofCV.Domain.Enums;
namespace ProofCV.Application.Certificates;

public sealed record IssuerCertificateRow(Guid Id, string PublicId, string Title, string RecipientName, string RecipientEmail, DateTime IssuedAt, DateTime? ExpiresAt, DateTime? RevokedAt, string State);
public sealed record IssuerHomeData(string OrganizationName, int Issued, int Active, int Revoked, int ExpiringSoon, IReadOnlyList<IssuerCertificateRow> Recent);
public sealed record IssuerCertificateDetail(IssuerCertificateRow Row, string OrganizationName, string? RevocationReason, bool Claimed, string BodyText, string AccentColor, bool HasLogo);
public sealed record RecipientRow(string Email, string Name, int Count, DateTime LastIssuedAt);
public sealed record CandidateCertificateRow(Guid Id, string PublicId, string Title, string OrganizationName, DateTime IssuedAt, DateTime? ExpiresAt, string State, Guid? ClaimId);

public sealed class CertificateQueries(IAppDbContext db, IClock clock)
{
    private static IssuerCertificateRow Row(Certificate c, IssuerStatus s, DateTime now) =>
        new(c.Id, c.PublicId, c.Title, c.RecipientName, c.RecipientEmail, c.IssuedAt, c.ExpiresAt, c.RevokedAt, CertificateStates.Of(c.RevokedAt, c.ExpiresAt, s, now));

    // ======[ Issuer side ]=========
    public async Task<IssuerHomeData?> HomeAsync(Guid userId)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return null;
        var now = clock.UtcNow; var soon = now.AddDays(30);
        var org = await db.Organizations.AsNoTracking().FirstAsync(o => o.Id == orgId);
        var q = db.Certificates.AsNoTracking().Where(c => c.OrganizationId == orgId);
        var issued = await q.CountAsync();
        var revoked = await q.CountAsync(c => c.RevokedAt != null);
        var active = await q.CountAsync(c => c.RevokedAt == null && (c.ExpiresAt == null || c.ExpiresAt > now));
        var expiring = await q.CountAsync(c => c.RevokedAt == null && c.ExpiresAt != null && c.ExpiresAt > now && c.ExpiresAt <= soon);
        var recent = (await q.OrderByDescending(c => c.IssuedAt).Take(8).ToListAsync()).Select(c => Row(c, org.Status, now)).ToList();
        return new IssuerHomeData(org.Name, issued, active, revoked, expiring, recent);
    }

    public async Task<PagedResult<IssuerCertificateRow>> ListAsync(Guid userId, string? q, string? state, int page, int pageSize = 20)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId);
        if (orgId is null) return new PagedResult<IssuerCertificateRow>([], page, pageSize, 0);
        var now = clock.UtcNow;
        var org = await db.Organizations.AsNoTracking().FirstAsync(o => o.Id == orgId);
        var query = db.Certificates.AsNoTracking().Where(c => c.OrganizationId == orgId);
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim().ToLowerInvariant(); var id = PublicIdGenerator.Normalize(q);
            query = query.Where(c => c.RecipientEmail.Contains(t) || c.RecipientName.ToLower().Contains(t) || (id != null && c.PublicId == id));
        }
        query = state switch
        {
            "valid" => query.Where(c => c.RevokedAt == null && (c.ExpiresAt == null || c.ExpiresAt > now)),
            "expired" => query.Where(c => c.RevokedAt == null && c.ExpiresAt != null && c.ExpiresAt <= now),
            "revoked" => query.Where(c => c.RevokedAt != null),
            _ => query
        };
        var total = await query.CountAsync();
        var items = await query.OrderByDescending(c => c.IssuedAt).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<IssuerCertificateRow>(items.Select(c => Row(c, org.Status, now)).ToList(), page, pageSize, total);
    }

    public async Task<IssuerCertificateDetail?> GetAsync(Guid userId, Guid id)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return null;
        var c = await db.Certificates.AsNoTracking().Include(x => x.Organization).FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId);
        if (c?.Organization is null) return null;
        var tpl = c.TemplateId is null ? null : await db.CertificateTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == c.TemplateId);
        var body = tpl is null ? "" : TemplateRenderer.RenderPlain(tpl.BodyText, new Dictionary<string, string>
        { ["RecipientName"] = c.RecipientName, ["IssueDate"] = c.IssuedAt.ToString("d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture), ["CertificateTitle"] = tpl.Name, ["OrganizationName"] = c.Organization.Name });
        return new IssuerCertificateDetail(Row(c, c.Organization.Status, clock.UtcNow), c.Organization.Name, c.RevocationReason, c.RecipientUserId is not null, body, tpl?.AccentColor ?? "#9A3836", c.Organization.LogoPath is not null);
    }

    public async Task<PagedResult<RecipientRow>> RecipientsAsync(Guid userId, int page, int pageSize = 20)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId);
        if (orgId is null) return new PagedResult<RecipientRow>([], page, pageSize, 0);
        var g = db.Certificates.AsNoTracking().Where(c => c.OrganizationId == orgId).GroupBy(c => c.RecipientEmail)
            .Select(x => new { Email = x.Key, Name = x.Max(c => c.RecipientName), Count = x.Count(), Last = x.Max(c => c.IssuedAt) });
        var total = await g.CountAsync();
        var rows = await g.OrderByDescending(x => x.Last).Skip((page - 1) * pageSize).Take(pageSize).ToListAsync();
        return new PagedResult<RecipientRow>(rows.Select(x => new RecipientRow(x.Email, x.Name ?? "", x.Count, x.Last)).ToList(), page, pageSize, total);
    }

    // ======[ Candidate side ]=========
    public async Task<IReadOnlyList<CandidateCertificateRow>> ListForCandidateAsync(Guid userId)
    {
        var now = clock.UtcNow;
        var certs = await db.Certificates.AsNoTracking().Include(c => c.Organization).Where(c => c.RecipientUserId == userId).OrderByDescending(c => c.IssuedAt).ToListAsync();
        var claims = await db.Claims.AsNoTracking().Where(c => c.OwnerId == userId && c.CertificateId != null && !c.IsArchived).Select(c => new { c.Id, c.CertificateId }).ToListAsync();
        return certs.Where(c => c.Organization is not null).Select(c => new CandidateCertificateRow(c.Id, c.PublicId, c.Title, c.Organization!.Name, c.IssuedAt, c.ExpiresAt,
            CertificateStates.Of(c.RevokedAt, c.ExpiresAt, c.Organization.Status, now), claims.FirstOrDefault(x => x.CertificateId == c.Id)?.Id)).ToList();
    }

    public async Task<CandidateCertificateRow?> GetForCandidateAsync(Guid userId, Guid certificateId) =>
        (await ListForCandidateAsync(userId)).FirstOrDefault(c => c.Id == certificateId);
}
