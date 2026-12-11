namespace ProofCV.Application.Platform;

// ======[ DisputeResolutionService ]=========
// Outcome switch from Part 3.2 and decision 15:
//   ClaimChallenge by the claim owner  -> informational only (upheld = ask the owner to re-run verification)
//   ClaimChallenge by anyone else      -> upheld invalidates the claim (IVerificationRecorder.InvalidateByAdminAsync)
//   ProfileReport / CertificateReport / IssuerReport -> upheld calls D / C services
public sealed class DisputeResolutionService(
    IAppDbContext db, IClock clock, IAuditLogger audit, INotificationService notifications,
    IVerificationRecorder recorder, ICertificateService certificates, IProfileService profiles, IIssuerService issuers)
{
    public async Task<Result> ResolveAsync(Guid adminId, Guid disputeId, bool upheld, string note, CancellationToken ct = default)
    {
        note = note?.Trim() ?? "";
        if (note.Length is < 3 or > 2000) return Result.Fail(ErrorCodes.Validation, "A note of 3 to 2000 characters is required.");

        var d = await db.Disputes.FirstOrDefaultAsync(x => x.Id == disputeId, ct);
        if (d is null) return Result.Fail(ErrorCodes.NotFound, "Dispute not found.");
        if (d.Status is DisputeStatus.Upheld or DisputeStatus.Dismissed) return Result.Fail(ErrorCodes.Conflict, "This dispute is already resolved.");

        if (upheld)
        {
            var outcome = await ApplyUpheldAsync(adminId, d, note, ct);
            if (!outcome.Succeeded) return outcome;        // nothing resolved if the downstream action failed
        }
        else if (d.Type == DisputeType.ClaimChallenge && d.ClaimId is not null)
        {
            var owner = await db.Claims.AsNoTracking().Where(c => c.Id == d.ClaimId).Select(c => (Guid?)c.OwnerId).FirstOrDefaultAsync(ct);
            if (owner == d.RaisedById)   // owner's own challenge dismissed: send the admin note back
                await notifications.NotifyAsync(new NotificationRequest(d.RaisedById, NotificationType.DisputeUpdate, "Your challenge was reviewed", note, $"/candidate/claims/{d.ClaimId}"), ct);
        }

        d.Status = upheld ? DisputeStatus.Upheld : DisputeStatus.Dismissed;
        d.ResolutionNote = note; d.ResolvedById = adminId; d.ResolvedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.DisputeResolved, "Dispute", d.Id.ToString(), new { d.Type, upheld }, ct: ct);

        await notifications.NotifyAsync(new NotificationRequest(d.RaisedById, NotificationType.DisputeUpdate, "Your report was reviewed",
            $"Outcome: {(upheld ? "upheld" : "dismissed")}.", null, "dispute-update",
            new Dictionary<string, string> { ["Status"] = upheld ? "Upheld" : "Dismissed", ["Note"] = note }), ct);
        return Result.Ok();
    }

    private async Task<Result> ApplyUpheldAsync(Guid adminId, Dispute d, string note, CancellationToken ct)
    {
        switch (d.Type)
        {
            case DisputeType.ClaimChallenge:
            {
                if (d.ClaimId is null) return Result.Fail(ErrorCodes.Validation, "Dispute has no claim.");
                var owner = await db.Claims.AsNoTracking().Where(c => c.Id == d.ClaimId).Select(c => (Guid?)c.OwnerId).FirstOrDefaultAsync(ct);
                if (owner is null) return Result.Fail(ErrorCodes.NotFound, "Claim not found.");
                if (owner == d.RaisedById)   // informational: no state change
                {
                    await notifications.NotifyAsync(new NotificationRequest(owner.Value, NotificationType.DisputeUpdate, "Please re-run verification",
                        "An administrator reviewed your challenge. Please re-run verification for this claim.", $"/candidate/claims/{d.ClaimId}"), ct);
                    return Result.Ok();
                }
                await recorder.InvalidateByAdminAsync(adminId, d.ClaimId.Value, note, ct);
                return Result.Ok();
            }
            case DisputeType.ProfileReport:
                return d.TargetUserId is null ? Result.Fail(ErrorCodes.Validation, "Dispute has no target profile.") : await profiles.ForceHideAsync(adminId, d.TargetUserId.Value, note, ct);
            case DisputeType.CertificateReport:
                return d.CertificateId is null ? Result.Fail(ErrorCodes.Validation, "Dispute has no certificate.") : await certificates.RevokeByAdminAsync(adminId, d.CertificateId.Value, note, ct);
            case DisputeType.IssuerReport:
            {
                if (d.CertificateId is null) return Result.Fail(ErrorCodes.Validation, "Dispute has no certificate.");
                var orgId = await db.Certificates.AsNoTracking().Where(c => c.Id == d.CertificateId).Select(c => (Guid?)c.OrganizationId).FirstOrDefaultAsync(ct);
                return orgId is null ? Result.Fail(ErrorCodes.NotFound, "Organization not found.") : await issuers.SuspendAsync(adminId, orgId.Value, note, ct);
            }
            default: return Result.Fail(ErrorCodes.Validation, "Unknown report type.");
        }
    }
}
