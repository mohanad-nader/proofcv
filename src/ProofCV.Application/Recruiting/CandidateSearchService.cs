using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;

namespace ProofCV.Application.Recruiting;

public sealed class CandidateSearchService(IAppDbContext db) : ICandidateSearchService
{
    public async Task<PagedResult<CandidateCard>> SearchAsync(Guid recruiterId, CandidateSearchFilter f, CancellationToken ct = default)
    {
        var page = Math.Max(1, f.Page); var size = Math.Clamp(f.PageSize, 1, 50);

        // Base set: public profile of an active account
        var q = db.Profiles.AsNoTracking().Where(p => p.IsPublic && p.User!.Status == AccountStatus.Active);

        if (!string.IsNullOrWhiteSpace(f.Keyword))
        {
            var like = "%" + EscapeLike(f.Keyword.Trim()) + "%";
            q = q.Where(p => EF.Functions.Like(p.Headline ?? "", like, "\\") || EF.Functions.Like(p.Summary ?? "", like, "\\")
                          || EF.Functions.Like(p.User!.DisplayName, like, "\\"));
        }
        if (!string.IsNullOrWhiteSpace(f.Location))
        {
            var like = "%" + EscapeLike(f.Location.Trim()) + "%";
            q = q.Where(p => EF.Functions.Like(p.Location ?? "", like, "\\"));
        }

        var hasMin = f.MinLevel.HasValue; var min = f.MinLevel ?? VerificationLevel.SelfClaimed;
        var skills = (f.SkillKeys ?? []).Select(s => (s ?? "").Trim().ToLowerInvariant()).Where(s => s.Length > 0).Distinct().Take(5).ToList();
        foreach (var key in skills)
        {
            var k = key;   // each skill must sit on a public, non-archived, Verified claim (EXISTS subquery)
            q = q.Where(p => db.Claims.Any(c => c.OwnerId == p.UserId && c.IsPublic && !c.IsArchived && c.Status == ClaimStatus.Verified
                                              && (!hasMin || c.CurrentLevel >= min) && c.Skills.Any(s => s.SkillKey == k)));
        }
        if (skills.Count == 0 && hasMin)
            q = q.Where(p => db.Claims.Any(c => c.OwnerId == p.UserId && c.IsPublic && !c.IsArchived && c.Status == ClaimStatus.Verified && c.CurrentLevel >= min));

        if (!string.IsNullOrWhiteSpace(f.ClaimTypeKey))
        {
            var tk = f.ClaimTypeKey.Trim().ToLowerInvariant();
            q = q.Where(p => db.Claims.Any(c => c.OwnerId == p.UserId && c.IsPublic && !c.IsArchived && c.Status == ClaimStatus.Verified && c.ClaimType!.Key == tk));
        }
        // Candidates who hide their score cannot be filtered or ranked by it
        if (f.MinTrustScore is { } ms)
            q = q.Where(p => p.ShowTrustScore && db.TrustScoreSnapshots.Any(s => s.UserId == p.UserId && s.Score >= ms));

        var total = await q.CountAsync(ct);
        var rows = await q
            .OrderByDescending(p => p.ShowTrustScore ? (db.TrustScoreSnapshots.Where(s => s.UserId == p.UserId).Select(s => (int?)s.Score).FirstOrDefault() ?? 0) : 0)
            .ThenByDescending(p => p.UpdatedAt)
            .Skip((page - 1) * size).Take(size)
            .Select(p => new
            {
                p.UserId, p.Slug, p.User!.DisplayName, p.Headline, p.Location, p.ShowTrustScore,
                Score = db.TrustScoreSnapshots.Where(s => s.UserId == p.UserId).Select(s => (int?)s.Score).FirstOrDefault(),
                Band = db.TrustScoreSnapshots.Where(s => s.UserId == p.UserId).Select(s => s.Band).FirstOrDefault()
            }).ToListAsync(ct);

        // One extra query for this page only: verified counts per level and top skills
        var ids = rows.Select(r => r.UserId).ToList();
        var claimRows = await db.Claims.AsNoTracking()
            .Where(c => ids.Contains(c.OwnerId) && c.IsPublic && !c.IsArchived && c.Status == ClaimStatus.Verified)
            .Select(c => new { c.OwnerId, c.CurrentLevel, Skills = c.Skills.Select(s => s.SkillName).ToList() }).ToListAsync(ct);

        var cards = rows.Select(r =>
        {
            var mine = claimRows.Where(c => c.OwnerId == r.UserId).ToList();
            IReadOnlyDictionary<VerificationLevel, int> counts = mine.GroupBy(c => c.CurrentLevel).ToDictionary(g => g.Key, g => g.Count());
            var top = mine.SelectMany(c => c.Skills).GroupBy(s => s.ToLowerInvariant()).OrderByDescending(g => g.Count()).ThenBy(g => g.Key)
                .Take(5).Select(g => g.First()).ToList();
            var show = r.ShowTrustScore && r.Score.HasValue;
            return new CandidateCard(r.UserId, r.Slug, r.DisplayName, r.Headline, r.Location, show ? r.Score!.Value : 0,
                show ? (r.Band ?? "") : "Not shown", counts, top);
        }).ToList();
        return new PagedResult<CandidateCard>(cards, page, size, total);
    }

    // Escape LIKE wildcards so user input is matched literally (escape char is backslash)
    public static string EscapeLike(string s) => s.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_").Replace("[", "\\[");
}
