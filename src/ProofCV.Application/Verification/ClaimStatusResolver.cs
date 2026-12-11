namespace ProofCV.Application.Verification;

// ======[ ClaimStatusResolver ]=========  pure function, spec 4.4 / 8.4
public sealed record AttemptRow(Guid Id, VerificationMethod Method, AttemptOutcome Outcome, VerificationLevel? Level,
    string SourceKey, DateTime StartedAt, DateTime? CompletedAt, DateTime? ExpiresAt, Guid? SupersedesId);
public sealed record Resolution(ClaimStatus Status, VerificationLevel Level, DateTime? VerifiedAt, DateTime? ExpiresAt, string? WinningSourceKey);

public static class ClaimStatusResolver
{
    private static VerificationLevel Lvl(AttemptRow a) => a.Level ?? VerificationLevel.SelfClaimed;
    private static Resolution Plain(ClaimStatus s) => new(s, VerificationLevel.SelfClaimed, null, null, null);

    public static Resolution Resolve(IReadOnlyList<AttemptRow> attempts, DateTime now)
    {
        var superseded = attempts.Where(a => a.SupersedesId.HasValue).Select(a => a.SupersedesId!.Value).ToHashSet();

        // newest success per source key, superseded ones removed
        var latestPerSource = attempts
            .Where(a => a.Outcome == AttemptOutcome.Succeeded && !superseded.Contains(a.Id))
            .GroupBy(a => a.SourceKey)
            .Select(g => g.OrderByDescending(a => a.StartedAt).ThenByDescending(a => a.Id).First())
            .ToList();
        var active = latestPerSource.Where(a => a.ExpiresAt is null || a.ExpiresAt > now).ToList();
        var expired = latestPerSource.Where(a => a.ExpiresAt is not null && a.ExpiresAt <= now).ToList();

        var revokedIssuer = attempts.Where(a => a.Outcome == AttemptOutcome.Revoked && a.Method == VerificationMethod.IssuerRecord).ToList();

        if (active.Count > 0)
        {
            var best = active.OrderByDescending(Lvl).ThenByDescending(a => a.StartedAt).First();
            var bestLevel = Lvl(best);
            if (revokedIssuer.Count > 0 && revokedIssuer.Max(Lvl) > bestLevel) return Plain(ClaimStatus.Revoked);
            var exps = active.Where(a => Lvl(a) == bestLevel && a.ExpiresAt.HasValue).Select(a => a.ExpiresAt!.Value).ToList();
            DateTime? exp = exps.Count > 0 ? exps.Min() : null;
            return new(ClaimStatus.Verified, bestLevel, best.CompletedAt ?? best.StartedAt, exp, best.SourceKey);
        }
        if (attempts.Any(a => a.Outcome == AttemptOutcome.Pending)) return Plain(ClaimStatus.Pending);
        if (attempts.Any(a => a.Outcome == AttemptOutcome.Revoked)) return Plain(ClaimStatus.Revoked);
        if (expired.Count > 0) return Plain(ClaimStatus.Expired);

        var latest = attempts
            .Where(a => a.SupersedesId is null && a.Outcome is (AttemptOutcome.Succeeded or AttemptOutcome.Failed or AttemptOutcome.Rejected))
            .OrderByDescending(a => a.StartedAt).FirstOrDefault();
        if (latest is { Outcome: AttemptOutcome.Failed or AttemptOutcome.Rejected }) return Plain(ClaimStatus.Failed);
        return Plain(ClaimStatus.SelfClaimed);
    }
}
