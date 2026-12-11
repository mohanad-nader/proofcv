using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;

namespace ProofCV.Application.Recruiting;

public sealed record InboxItem(Guid Id, string RecruiterName, string? Company, string? Website, string Subject, string Message,
    ContactRequestStatus Status, DateTime CreatedAt, DateTime? RespondedAt);
public sealed record OutboxItem(Guid Id, string CandidateName, string? CandidateSlug, string Subject, ContactRequestStatus Status,
    DateTime CreatedAt, DateTime? RespondedAt, string? SharedEmail);

// ======[ Read models for the two contact-request pages ]=========
public sealed class ContactRequestQueries(IAppDbContext db)
{
    public async Task<PagedResult<InboxItem>> InboxAsync(Guid candidateId, int page, int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var q = db.ContactRequests.AsNoTracking().Where(c => c.CandidateId == candidateId);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(c => c.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new InboxItem(c.Id, c.Recruiter!.DisplayName,
                db.RecruiterProfiles.Where(r => r.UserId == c.RecruiterId).Select(r => r.CompanyName).FirstOrDefault(),
                db.RecruiterProfiles.Where(r => r.UserId == c.RecruiterId).Select(r => r.CompanyWebsite).FirstOrDefault(),
                c.Subject, c.Message, c.Status, c.CreatedAt, c.RespondedAt)).ToListAsync(ct);
        return new PagedResult<InboxItem>(items, page, pageSize, total);
    }

    public async Task<PagedResult<OutboxItem>> OutboxAsync(Guid recruiterId, int page, int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var q = db.ContactRequests.AsNoTracking().Where(c => c.RecruiterId == recruiterId);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(c => c.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(c => new OutboxItem(c.Id, c.Candidate!.DisplayName,
                db.Profiles.Where(p => p.UserId == c.CandidateId && p.IsPublic).Select(p => p.Slug).FirstOrDefault(),
                c.Subject, c.Status, c.CreatedAt, c.RespondedAt,
                c.Status == ContactRequestStatus.Accepted ? c.SharedEmail : null)).ToListAsync(ct);   // email only after consent
        return new PagedResult<OutboxItem>(items, page, pageSize, total);
    }
}
