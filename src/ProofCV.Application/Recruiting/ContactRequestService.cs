using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Profiles;
using ProofCV.Domain.Enums;

namespace ProofCV.Application.Recruiting;

public sealed class ContactRequestService(IAppDbContext db, IClock clock, IPlatformPolicy policy, INotificationService notifications,
    IAuditLogger audit, IConfiguration cfg) : IContactRequestService
{
    private const int RejectCooldownDays = 30;

    // ======[ Send ]=========
    public async Task<Result<Guid>> SendAsync(Guid recruiterId, Guid candidateId, string subject, string message, CancellationToken ct = default)
    {
        var subj = (subject ?? "").Trim(); var msg = (message ?? "").Trim();
        if (subj.Length is < 3 or > 150) return Result<Guid>.Fail(ErrorCodes.Validation, "Subject must be 3 to 150 characters.");
        if (msg.Length is < 20 or > 1500) return Result<Guid>.Fail(ErrorCodes.Validation, "Message must be 20 to 1500 characters.");
        if (recruiterId == candidateId) return Result<Guid>.Fail(ErrorCodes.Validation, "You cannot contact yourself.");

        var company = await db.RecruiterProfiles.AsNoTracking().Where(r => r.UserId == recruiterId).Select(r => r.CompanyName).FirstOrDefaultAsync(ct);
        if (company is null) return Result<Guid>.Fail(ErrorCodes.Forbidden, "Complete your company profile before contacting candidates.");

        var candidate = await db.Profiles.AsNoTracking().Where(p => p.UserId == candidateId && p.IsPublic && p.User!.Status == AccountStatus.Active)
            .Select(p => new { p.User!.DisplayName }).FirstOrDefaultAsync(ct);
        if (candidate is null) return Result<Guid>.Fail(ErrorCodes.NotFound, "Candidate not found.");

        var now = clock.UtcNow; var values = await policy.GetAsync();
        if (await db.ContactRequests.AnyAsync(c => c.RecruiterId == recruiterId && c.CandidateId == candidateId && c.Status == ContactRequestStatus.Pending, ct))
            return Result<Guid>.Fail(ErrorCodes.Conflict, "You already have a pending request to this candidate.");
        var cutoff = now.AddDays(-RejectCooldownDays);
        if (await db.ContactRequests.AnyAsync(c => c.RecruiterId == recruiterId && c.CandidateId == candidateId
                && c.Status == ContactRequestStatus.Rejected && c.RespondedAt > cutoff, ct))
            return Result<Guid>.Fail(ErrorCodes.Conflict, "This candidate declined recently. You can write again after 30 days.");
        var since = now.AddHours(-24);
        if (await db.ContactRequests.CountAsync(c => c.RecruiterId == recruiterId && c.CreatedAt >= since, ct) >= values.MaxContactRequestsPerDay)
            return Result<Guid>.Fail(ErrorCodes.RateLimited, "Daily limit of contact requests reached. Try again tomorrow.");

        var row = new ContactRequest { RecruiterId = recruiterId, CandidateId = candidateId, Subject = subj, Message = msg, Status = ContactRequestStatus.Pending };
        db.ContactRequests.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)                                         // filtered unique index: a concurrent duplicate
        {
            db.ContactRequests.Remove(row);
            return Result<Guid>.Fail(ErrorCodes.Conflict, "You already have a pending request to this candidate.");
        }

        var recruiterName = await db.Users.AsNoTracking().Where(u => u.Id == recruiterId).Select(u => u.DisplayName).FirstAsync(ct);
        var link = PublicUrls.Abs(cfg, "/candidate/contact-requests");
        await notifications.NotifyAsync(new NotificationRequest(candidateId, NotificationType.ContactRequestReceived,
            "New contact request", $"{recruiterName} from {company} wrote to you.", "/candidate/contact-requests", "contact-request",
            new Dictionary<string, string> { ["DisplayName"] = candidate.DisplayName, ["RecruiterName"] = recruiterName, ["Company"] = company, ["Subject"] = subj, ["Link"] = link }));
        await audit.LogAsync(AuditActions.ContactSent, "ContactRequest", row.Id.ToString(), new { candidateId });
        return Result<Guid>.Ok(row.Id);
    }

    // ======[ Respond ]=========
    public async Task<Result> RespondAsync(Guid candidateId, Guid requestId, bool accept, CancellationToken ct = default)
    {
        // Filtering by CandidateId makes a foreign id look like a missing one (no IDOR)
        var row = await db.ContactRequests.FirstOrDefaultAsync(c => c.Id == requestId && c.CandidateId == candidateId, ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Request not found.");
        if (row.Status != ContactRequestStatus.Pending) return Result.Fail(ErrorCodes.Conflict, "This request was already answered, withdrawn or expired.");
        var now = clock.UtcNow; var values = await policy.GetAsync();
        if (row.CreatedAt.AddDays(values.ContactRequestExpiryDays) <= now) return Result.Fail(ErrorCodes.Conflict, "This request has expired.");

        var me = await db.Users.AsNoTracking().Where(u => u.Id == candidateId).Select(u => new { u.DisplayName, u.Email }).FirstAsync(ct);
        row.Status = accept ? ContactRequestStatus.Accepted : ContactRequestStatus.Rejected;
        row.RespondedAt = now;
        row.SharedEmail = accept ? me.Email?.Trim().ToLowerInvariant() : null;      // snapshot only on accept
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Result.Fail(ErrorCodes.Conflict, "This request was already answered."); }

        var recruiter = await db.Users.AsNoTracking().Where(u => u.Id == row.RecruiterId).Select(u => u.DisplayName).FirstAsync(ct);
        await notifications.NotifyAsync(new NotificationRequest(row.RecruiterId, NotificationType.ContactRequestAnswered,
            accept ? "Contact request accepted" : "Contact request declined", $"{me.DisplayName} {(accept ? "accepted" : "declined")} your request: {row.Subject}",
            "/recruiter/contact-requests", "contact-response",
            new Dictionary<string, string> { ["DisplayName"] = recruiter, ["CandidateName"] = me.DisplayName, ["Accepted"] = accept ? "accepted" : "declined",
                ["Link"] = PublicUrls.Abs(cfg, "/recruiter/contact-requests") }));
        await audit.LogAsync(accept ? AuditActions.ContactAccepted : AuditActions.ContactRejected, "ContactRequest", row.Id.ToString(), new { row.RecruiterId });
        return Result.Ok();
    }

    // ======[ Withdraw ]=========
    public async Task<Result> WithdrawAsync(Guid recruiterId, Guid requestId, CancellationToken ct = default)
    {
        var row = await db.ContactRequests.FirstOrDefaultAsync(c => c.Id == requestId && c.RecruiterId == recruiterId, ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Request not found.");
        if (row.Status != ContactRequestStatus.Pending) return Result.Fail(ErrorCodes.Conflict, "Only pending requests can be withdrawn.");
        row.Status = ContactRequestStatus.Withdrawn; row.RespondedAt = clock.UtcNow;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Result.Fail(ErrorCodes.Conflict, "This request was just answered."); }
        return Result.Ok();
    }
}
