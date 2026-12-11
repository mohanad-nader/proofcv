using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Profiles;
using ProofCV.Domain.Enums;

namespace ProofCV.Application.Recruiting;

public sealed record SavedCandidateView(Guid Id, Guid CandidateId, string? Slug, string DisplayName, string? Headline, string? ShortlistName, string? Note, DateTime SavedAt);
public sealed record AcceptedContact(string CandidateName, string? Slug, string? SharedEmail, DateTime At);
public sealed record RecruiterDashboard(int Saved, int Pending, int AcceptedThisMonth, IReadOnlyList<AcceptedContact> RecentAccepted, bool HasCompany);

public sealed class RecruiterService(IAppDbContext db, IClock clock)
{
    // Every query filters by RecruiterId of the caller: notes and shortlists are private
    public async Task<IReadOnlyList<SavedCandidateView>> ListSavedAsync(Guid recruiterId, CancellationToken ct = default) =>
        await db.SavedCandidates.AsNoTracking().Where(s => s.RecruiterId == recruiterId)
            .Join(db.Users, s => s.CandidateId, u => u.Id, (s, u) => new { s, u })
            .OrderBy(x => x.s.ShortlistName ?? "~").ThenByDescending(x => x.s.CreatedAt)
            .Select(x => new SavedCandidateView(x.s.Id, x.s.CandidateId,
                db.Profiles.Where(p => p.UserId == x.s.CandidateId && p.IsPublic && x.u.Status == AccountStatus.Active).Select(p => p.Slug).FirstOrDefault(),
                x.u.DisplayName,
                db.Profiles.Where(p => p.UserId == x.s.CandidateId && p.IsPublic && x.u.Status == AccountStatus.Active).Select(p => p.Headline).FirstOrDefault(),
                x.s.ShortlistName, x.s.Note, x.s.CreatedAt)).ToListAsync(ct);

    public async Task<IReadOnlyList<string>> ShortlistNamesAsync(Guid recruiterId, CancellationToken ct = default) =>
        await db.SavedCandidates.AsNoTracking().Where(s => s.RecruiterId == recruiterId && s.ShortlistName != null)
            .Select(s => s.ShortlistName!).Distinct().OrderBy(n => n).ToListAsync(ct);

    public async Task<Result> SaveAsync(Guid recruiterId, Guid candidateId, string? shortlistName, CancellationToken ct = default)
    {
        var name = Clean(shortlistName);
        if (name?.Length > 80) return Result.Fail(ErrorCodes.Validation, "Shortlist name is limited to 80 characters.");
        if (candidateId == recruiterId) return Result.Fail(ErrorCodes.Validation, "You cannot save yourself.");
        var visible = await db.Profiles.AsNoTracking().AnyAsync(p => p.UserId == candidateId && p.IsPublic && p.User!.Status == AccountStatus.Active, ct);
        if (!visible) return Result.Fail(ErrorCodes.NotFound, "Candidate not found.");

        var existing = await db.SavedCandidates.FirstOrDefaultAsync(s => s.RecruiterId == recruiterId && s.CandidateId == candidateId, ct);
        if (existing is not null)                                    // idempotent: saving twice only updates the shortlist name
        {
            if (name is not null) { existing.ShortlistName = name; await db.SaveChangesAsync(ct); }
            return Result.Ok();
        }
        var row = new SavedCandidate { RecruiterId = recruiterId, CandidateId = candidateId, ShortlistName = name };
        db.SavedCandidates.Add(row);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { db.SavedCandidates.Remove(row); }    // lost a race with the unique index: already saved
        return Result.Ok();
    }

    public async Task<Result> UpdateAsync(Guid recruiterId, Guid id, string? shortlistName, string? note, CancellationToken ct = default)
    {
        var name = Clean(shortlistName); var text = Clean(note);
        if (name?.Length > 80) return Result.Fail(ErrorCodes.Validation, "Shortlist name is limited to 80 characters.");
        if (text?.Length > 1000) return Result.Fail(ErrorCodes.Validation, "Note is limited to 1000 characters.");
        var row = await db.SavedCandidates.FirstOrDefaultAsync(s => s.Id == id && s.RecruiterId == recruiterId, ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Saved candidate not found.");
        row.ShortlistName = name; row.Note = text;
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> RemoveAsync(Guid recruiterId, Guid id, CancellationToken ct = default)
    {
        var row = await db.SavedCandidates.FirstOrDefaultAsync(s => s.Id == id && s.RecruiterId == recruiterId, ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Saved candidate not found.");
        db.SavedCandidates.Remove(row);
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<RecruiterDashboard> GetDashboardAsync(Guid recruiterId, CancellationToken ct = default)
    {
        var now = clock.UtcNow; var monthStart = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var saved = await db.SavedCandidates.AsNoTracking().CountAsync(s => s.RecruiterId == recruiterId, ct);
        var pending = await db.ContactRequests.AsNoTracking().CountAsync(c => c.RecruiterId == recruiterId && c.Status == ContactRequestStatus.Pending, ct);
        var accepted = db.ContactRequests.AsNoTracking().Where(c => c.RecruiterId == recruiterId && c.Status == ContactRequestStatus.Accepted);
        var month = await accepted.CountAsync(c => c.RespondedAt >= monthStart, ct);
        var recent = await accepted.OrderByDescending(c => c.RespondedAt).Take(5)
            .Select(c => new AcceptedContact(c.Candidate!.DisplayName,
                db.Profiles.Where(p => p.UserId == c.CandidateId && p.IsPublic).Select(p => p.Slug).FirstOrDefault(), c.SharedEmail, c.RespondedAt ?? c.CreatedAt)).ToListAsync(ct);
        var hasCompany = await db.RecruiterProfiles.AsNoTracking().AnyAsync(r => r.UserId == recruiterId, ct);
        return new RecruiterDashboard(saved, pending, month, recent, hasCompany);
    }

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
