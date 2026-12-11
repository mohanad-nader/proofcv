using System.Globalization;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Issuers;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Issuers;
using ProofCV.Domain.Enums;
namespace ProofCV.Application.Certificates;

public sealed class CertificateService(IAppDbContext db, IClock clock, CertificateSigner signer, IAuditLogger audit, INotificationService notify,
    IEmailSender email, IVerificationRecorder recorder, IConfiguration cfg) : ICertificateService
{
    public const int DailyLimitPerOrganization = 200;
    private string Base => (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/');
    private static DateTime Trunc(DateTime d) => new(d.Ticks - d.Ticks % TimeSpan.TicksPerSecond, DateTimeKind.Utc);
    private static DateTime AsUtc(DateTime d) => d.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(d, DateTimeKind.Utc) : d.ToUniversalTime();

    // ======[ Issue ]=========
    public async Task<Result<CertificateIssued>> IssueAsync(Guid issuerUserId, IssueCertificateRequest request, CancellationToken ct = default)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, issuerUserId, ct);
        if (orgId is null) return Result<CertificateIssued>.Fail(ErrorCodes.Forbidden, "Your organization is not approved to issue credentials.");
        var tpl = await db.CertificateTemplates.AsNoTracking().FirstOrDefaultAsync(t => t.Id == request.TemplateId && t.OrganizationId == orgId && t.IsActive, ct);
        if (tpl is null) return Result<CertificateIssued>.Fail(ErrorCodes.NotFound, "Template not found.");
        var name = (request.RecipientName ?? "").Trim();
        if (name.Length is < 2 or > 120) return Result<CertificateIssued>.Fail(ErrorCodes.Validation, "Recipient name must be 2 to 120 characters.");
        var mail = (request.RecipientEmail ?? "").Trim().ToLowerInvariant();
        if (!OrganizationValidator.IsEmail(mail)) return Result<CertificateIssued>.Fail(ErrorCodes.Validation, "Recipient email is not valid.");
        var now = Trunc(clock.UtcNow);
        DateTime? expires = request.ExpiresAt is { } e ? Trunc(AsUtc(e)) : tpl.ValidityMonths is { } m ? Trunc(now.AddMonths(m)) : null;
        if (expires is not null && expires <= now) return Result<CertificateIssued>.Fail(ErrorCodes.Validation, "Expiry date must be in the future.");
        var issuedToday = await db.Certificates.CountAsync(c => c.OrganizationId == orgId && c.IssuedAt > now.AddDays(-1), ct);
        if (issuedToday >= DailyLimitPerOrganization) return Result<CertificateIssued>.Fail(ErrorCodes.RateLimited, "Daily issuing limit reached for your organization.");
        var org = await db.Organizations.AsNoTracking().FirstAsync(o => o.Id == orgId, ct);

        var values = new Dictionary<string, string>
        { ["RecipientName"] = name, ["IssueDate"] = now.ToString("d MMMM yyyy", CultureInfo.InvariantCulture), ["CertificateTitle"] = tpl.Name, ["OrganizationName"] = org.Name };
        var title = TemplateRenderer.RenderPlain(tpl.TitleText, values).Trim();
        if (title.Length > 200) title = title[..200];

        Certificate? cert = null;
        for (var attempt = 0; attempt < 5 && cert is null; attempt++)         // retry on unique violation of PublicId
        {
            var candidate = new Certificate
            {
                PublicId = PublicIdGenerator.Create(), OrganizationId = org.Id, TemplateId = tpl.Id, Title = title, RecipientName = name, RecipientEmail = mail,
                IssuedAt = now, ExpiresAt = expires
            };
            candidate.Signature = signer.Sign(candidate);
            db.Certificates.Add(candidate);
            try { await db.SaveChangesAsync(ct); cert = candidate; }
            catch (DbUpdateException) { db.Certificates.Remove(candidate); }
        }
        if (cert is null) return Result<CertificateIssued>.Fail(ErrorCodes.Conflict, "Could not allocate a credential id. Please try again.");

        var user = await db.Users.AsNoTracking().Where(u => u.EmailConfirmed && u.Email != null && u.Email.ToLower() == mail).Select(u => new { u.Id }).FirstOrDefaultAsync(ct);
        if (user is not null)
        {
            var tracked = await db.Certificates.FirstAsync(c => c.Id == cert.Id, ct);
            tracked.RecipientUserId = user.Id; await db.SaveChangesAsync(ct);                      // not part of the signature
        }
        var verifyUrl = $"{Base}/verify/{cert.PublicId}";
        var data = new Dictionary<string, string>
        { ["RecipientName"] = name, ["CertificateTitle"] = title, ["OrganizationName"] = org.Name, ["VerifyUrl"] = verifyUrl, ["ClaimLink"] = Base + "/candidate/certificates" };
        if (user is not null)
            await notify.NotifyAsync(new NotificationRequest(user.Id, NotificationType.CertificateIssued, "New credential issued", $"{org.Name} issued you \"{title}\".", "/candidate/certificates", "certificate-issued", data));
        else
            await email.EnqueueAsync(new EmailMessage(mail, name, "certificate-issued", data));
        await audit.LogAsync(AuditActions.CertificateIssued, "Certificate", cert.Id.ToString(), new { cert.PublicId, OrganizationId = org.Id }, issuerUserId);
        return Result<CertificateIssued>.Ok(new CertificateIssued(cert.Id, cert.PublicId, verifyUrl));
    }

    // ======[ Revoke ]=========
    public async Task<Result> RevokeAsync(Guid issuerUserId, Guid certificateId, string reason, CancellationToken ct = default)
    {
        var cert = await db.Certificates.Include(c => c.Organization).FirstOrDefaultAsync(c => c.Id == certificateId, ct);
        if (cert is null) return Result.Fail(ErrorCodes.NotFound, "Credential not found.");
        var member = await db.OrganizationMembers.AnyAsync(m => m.UserId == issuerUserId && m.OrganizationId == cert.OrganizationId, ct);
        if (!member) return Result.Fail(ErrorCodes.NotFound, "Credential not found.");                 // do not reveal other organizations' ids
        return await RevokeCore(cert, issuerUserId, reason, AuditActions.CertificateRevoked, ct);
    }

    public async Task<Result> RevokeByAdminAsync(Guid adminId, Guid certificateId, string reason, CancellationToken ct = default)
    {
        var cert = await db.Certificates.Include(c => c.Organization).FirstOrDefaultAsync(c => c.Id == certificateId, ct);
        if (cert is null) return Result.Fail(ErrorCodes.NotFound, "Credential not found.");
        return await RevokeCore(cert, adminId, reason, AuditActions.CertificateRevokedAdmin, ct);
    }

    private async Task<Result> RevokeCore(Certificate cert, Guid actorId, string reason, string action, CancellationToken ct)
    {
        reason = (reason ?? "").Trim();
        if (reason.Length is < 5 or > 500) return Result.Fail(ErrorCodes.Validation, "A reason of 5 to 500 characters is required.");
        if (cert.RevokedAt is not null) return Result.Ok();                                           // idempotent
        cert.RevokedAt = clock.UtcNow; cert.RevokedById = actorId; cert.RevocationReason = reason;
        await db.SaveChangesAsync(ct);
        await recorder.SupersedeBySourceAsync($"cert:{cert.Id}", AttemptOutcome.Revoked, reason);
        var orgName = cert.Organization?.Name ?? "";
        var data = new Dictionary<string, string> { ["RecipientName"] = cert.RecipientName, ["CertificateTitle"] = cert.Title, ["OrganizationName"] = orgName, ["Reason"] = reason };
        if (cert.RecipientUserId is { } uid)
            await notify.NotifyAsync(new NotificationRequest(uid, NotificationType.CertificateRevoked, "Credential revoked", $"\"{cert.Title}\" was revoked by {orgName}.", "/candidate/certificates", "certificate-revoked", data));
        else
            await email.EnqueueAsync(new EmailMessage(cert.RecipientEmail, cert.RecipientName, "certificate-revoked", data));
        await audit.LogAsync(action, "Certificate", cert.Id.ToString(), new { cert.PublicId, reason }, actorId);
        return Result.Ok();
    }

    // ======[ Claim ]=========
    public async Task<Result<Guid>> ClaimForCandidateAsync(Guid candidateId, string publicId, CancellationToken ct = default)
    {
        var id = PublicIdGenerator.Normalize(publicId);
        if (id is null) return Result<Guid>.Fail(ErrorCodes.Validation, "That credential id is not valid.");
        var cert = await db.Certificates.FirstOrDefaultAsync(c => c.PublicId == id, ct);
        if (cert is null) return Result<Guid>.Fail(ErrorCodes.NotFound, "No credential with this id.");
        var user = await db.Users.AsNoTracking().Where(u => u.Id == candidateId).Select(u => new { u.Email, u.EmailConfirmed }).FirstOrDefaultAsync(ct);
        const string deny = "This credential was not issued to the email address on your account.";
        if (user is null || !user.EmailConfirmed || user.Email is null || !string.Equals(user.Email.Trim(), cert.RecipientEmail, StringComparison.OrdinalIgnoreCase))
            return Result<Guid>.Fail(ErrorCodes.Forbidden, deny);
        if (cert.RecipientUserId is { } bound && bound != candidateId) return Result<Guid>.Fail(ErrorCodes.Forbidden, deny);
        if (cert.RecipientUserId is null)
        {
            cert.RecipientUserId = candidateId; await db.SaveChangesAsync(ct);
            await audit.LogAsync(AuditActions.CertificateClaimed, "Certificate", cert.Id.ToString(), new { cert.PublicId }, candidateId);
        }
        return Result<Guid>.Ok(cert.Id);
    }
}
