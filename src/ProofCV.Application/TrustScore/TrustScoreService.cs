using System.Text.Json;
using ProofCV.Application.Verification;

namespace ProofCV.Application.TrustScore;

// ======[ TrustScoreService ]=========  snapshot per user, recomputed when missing or when FormulaVersion differs from the weight version
public sealed class TrustScoreService(IAppDbContext db, IScoreWeightService weights, IClock clock) : ITrustScoreService
{
    private sealed record Breakdown(IReadOnlyList<TrustScoreLine> Lines, string Disclaimer);

    public async Task<TrustScoreResult> GetAsync(Guid userId, CancellationToken ct = default)
    {
        var version = await weights.GetVersionAsync(ct);
        var snap = await db.TrustScoreSnapshots.AsNoTracking().FirstOrDefaultAsync(s => s.UserId == userId, ct);
        if (snap is null || snap.FormulaVersion != version) return await RecomputeAsync(userId, ct);
        try
        {
            var b = JsonSerializer.Deserialize<Breakdown>(snap.BreakdownJson);
            if (b is not null) return new TrustScoreResult(snap.Score, snap.Band, snap.FormulaVersion, snap.ComputedAt, b.Lines, b.Disclaimer);
        }
        catch (JsonException) { /* corrupt snapshot: recompute */ }
        return await RecomputeAsync(userId, ct);
    }

    public async Task<TrustScoreResult> RecomputeAsync(Guid userId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var claims = await db.Claims.AsNoTracking().Where(c => c.OwnerId == userId && !c.IsArchived).Select(c => new { c.Id, c.Title, c.CreatedAt }).ToListAsync(ct);
        var ids = claims.Select(c => c.Id).ToList();
        var attempts = await db.VerificationAttempts.AsNoTracking().Where(a => ids.Contains(a.ClaimId))
            .Select(a => new { a.ClaimId, Row = new AttemptRow(a.Id, a.Method, a.Outcome, a.ProducedLevel, a.SourceKey, a.StartedAt, a.CompletedAt, a.ExpiresAt, a.SupersedesAttemptId) }).ToListAsync(ct);

        // resolved live (not from Claim.Status) so an expiry that the job has not processed yet is still honoured
        var input = claims.Select(c =>
        {
            var res = ClaimStatusResolver.Resolve(attempts.Where(a => a.ClaimId == c.Id).Select(a => a.Row).ToList(), now);
            return new ScoreInputClaim(c.Id, c.Title, res.Status, res.Level, res.WinningSourceKey, res.VerifiedAt, c.CreatedAt);
        }).ToList();

        var version = await weights.GetVersionAsync(ct);
        var rows = (await weights.GetAsync(ct)).Select(w => new WeightRow(w.Level, w.Points, w.Cap)).ToList();
        var result = TrustScoreCalculator.Calculate(input, rows, version, now);

        var json = JsonSerializer.Serialize(new Breakdown(result.Lines, result.Disclaimer));
        var snap = await db.TrustScoreSnapshots.FirstOrDefaultAsync(s => s.UserId == userId, ct);
        if (snap is null) db.TrustScoreSnapshots.Add(new TrustScoreSnapshot { UserId = userId, Score = result.Score, Band = result.Band, FormulaVersion = version, ComputedAt = now, BreakdownJson = json });
        else { snap.Score = result.Score; snap.Band = result.Band; snap.FormulaVersion = version; snap.ComputedAt = now; snap.BreakdownJson = json; }
        await db.SaveChangesAsync(ct);
        return result;
    }
}
