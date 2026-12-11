namespace ProofCV.Application.Platform;

// ======[ DisputeService ]=========
// IssuerReport carries the offending certificate in CertificateId (the organization is derived from it, see docs/OPEN_QUESTIONS.md OQ-A-3).
public sealed class DisputeService(IAppDbContext db, IAuditLogger audit, INotificationService notifications) : IDisputeService
{
    public const int MaxOpenPerUser = 5;

    public async Task<Result<Guid>> RaiseAsync(Guid raisedById, RaiseDisputeRequest r, CancellationToken ct = default)
    {
        var reason = r.Reason?.Trim() ?? "";
        if (reason.Length is < 10 or > 2000) return Result<Guid>.Fail(ErrorCodes.Validation, "Reason must be between 10 and 2000 characters.");

        var open = await db.Disputes.CountAsync(d => d.RaisedById == raisedById && (d.Status == DisputeStatus.Open || d.Status == DisputeStatus.UnderReview), ct);
        if (open >= MaxOpenPerUser) return Result<Guid>.Fail(ErrorCodes.RateLimited, "You already have the maximum number of open reports.");

        switch (r.Type)
        {
            case DisputeType.ClaimChallenge:
                if (r.ClaimId is null || !await db.Claims.AnyAsync(c => c.Id == r.ClaimId, ct)) return Result<Guid>.Fail(ErrorCodes.NotFound, "Claim not found.");
                break;
            case DisputeType.CertificateReport:
            case DisputeType.IssuerReport:
                if (r.CertificateId is null || !await db.Certificates.AnyAsync(c => c.Id == r.CertificateId, ct)) return Result<Guid>.Fail(ErrorCodes.NotFound, "Certificate not found.");
                break;
            case DisputeType.ProfileReport:
                if (r.TargetUserId is null || !await db.Users.AnyAsync(u => u.Id == r.TargetUserId, ct)) return Result<Guid>.Fail(ErrorCodes.NotFound, "Profile not found.");
                if (r.TargetUserId == raisedById) return Result<Guid>.Fail(ErrorCodes.Validation, "You cannot report your own profile.");
                break;
            default: return Result<Guid>.Fail(ErrorCodes.Validation, "Unknown report type.");
        }

        var dispute = new Dispute
        {
            Type = r.Type, RaisedById = raisedById, ClaimId = r.ClaimId, CertificateId = r.CertificateId, TargetUserId = r.TargetUserId,
            Reason = reason, Status = DisputeStatus.Open
        };
        db.Disputes.Add(dispute);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.DisputeRaised, "Dispute", dispute.Id.ToString(), new { r.Type, r.ClaimId, r.CertificateId, r.TargetUserId }, ct: ct);

        var adminIds = await (from ur in db.UserRoles join role in db.Roles on ur.RoleId equals role.Id
                              where role.Name == RoleNames.Admin select ur.UserId).Distinct().ToListAsync(ct);
        foreach (var adminId in adminIds)
            await notifications.NotifyAsync(new NotificationRequest(adminId, NotificationType.DisputeUpdate, "New report to review",
                $"A {r.Type} report is waiting in the dispute queue.", $"/admin/disputes/{dispute.Id}"), ct);

        return Result<Guid>.Ok(dispute.Id);
    }
}
