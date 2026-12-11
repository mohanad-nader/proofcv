namespace ProofCV.Application.TrustScore;

// ======[ TrustScoreCalculator ]=========  pure function, spec 4.6 / 8.4
public sealed record ScoreInputClaim(Guid ClaimId, string Title, ClaimStatus Status, VerificationLevel Level, string? SourceKey, DateTime? VerifiedAt, DateTime CreatedAt);
public sealed record WeightRow(VerificationLevel Level, int Points, int Cap);

public static class TrustScoreCalculator
{
    public const string Disclaimer = "This score summarises how many claims have independent checks. It does not measure candidate quality. Read the individual claims.";
    public static string Band(int score) => score switch
    { < 25 => "Little verified evidence", < 50 => "Some verified evidence", < 75 => "Good verified evidence", _ => "Strong verified evidence" };

    public static TrustScoreResult Calculate(IReadOnlyList<ScoreInputClaim> claims, IReadOnlyList<WeightRow> weights, int formulaVersion, DateTime now)
    {
        var pts = new Dictionary<Guid, (int Points, string Note)>();
        foreach (var c in claims.Where(c => c.Status != ClaimStatus.Verified))
            pts[c.ClaimId] = (0, c.Status switch
            {
                ClaimStatus.Pending => "Verification pending", ClaimStatus.Failed => "Last check failed",
                ClaimStatus.Expired => "Verification expired", ClaimStatus.Revoked => "Revoked",
                _ => "Self-claimed, no independent check"
            });

        // one claim per source (two per referee)
        var kept = new List<ScoreInputClaim>();
        foreach (var g in claims.Where(c => c.Status == ClaimStatus.Verified).GroupBy(c => c.SourceKey ?? $"claim:{c.ClaimId}"))
        {
            var limit = g.Key.StartsWith("referee:", StringComparison.Ordinal) ? 2 : 1;
            var ordered = g.OrderByDescending(c => c.Level).ThenBy(c => c.VerifiedAt ?? DateTime.MaxValue).ThenBy(c => c.CreatedAt).ToList();
            kept.AddRange(ordered.Take(limit));
            foreach (var d in ordered.Skip(limit)) pts[d.ClaimId] = (0, "Duplicate source, counted once");
        }

        // per-level caps
        var weightByLevel = weights.ToDictionary(w => w.Level);
        foreach (var lg in kept.GroupBy(c => c.Level))
        {
            weightByLevel.TryGetValue(lg.Key, out var w);
            var ordered = lg.OrderBy(c => c.VerifiedAt ?? DateTime.MaxValue).ThenBy(c => c.CreatedAt).ToList();
            for (var i = 0; i < ordered.Count; i++)
                pts[ordered[i].ClaimId] =
                    w is null || w.Points <= 0 ? (0, "No points for this level")
                    : i < w.Cap ? (w.Points, "Counted")
                    : (0, "Cap reached for this level");
        }

        var lines = claims.Select(c => new TrustScoreLine(c.ClaimId, c.Title, c.Level, pts[c.ClaimId].Points, pts[c.ClaimId].Note)).ToList();
        var score = Math.Min(100, lines.Sum(l => l.Points));
        return new TrustScoreResult(score, Band(score), formulaVersion, now, lines, Disclaimer);
    }
}
