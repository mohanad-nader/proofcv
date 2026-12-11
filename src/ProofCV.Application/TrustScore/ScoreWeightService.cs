namespace ProofCV.Application.TrustScore;

// ======[ ScoreWeightService ]=========  six rows, one per level; Version bumps on every save so snapshots know they are stale
public sealed class ScoreWeightService(IAppDbContext db, IAuditLogger audit, IClock clock) : IScoreWeightService
{
    public async Task<IReadOnlyList<ScoreWeightView>> GetAsync(CancellationToken ct = default)
    {
        var rows = await db.ScoreWeights.AsNoTracking().ToListAsync(ct);
        return Enum.GetValues<VerificationLevel>().OrderByDescending(l => l)
            .Select(l => rows.FirstOrDefault(r => r.Level == l) is { } r ? new ScoreWeightView(l, r.Points, r.Cap) : new ScoreWeightView(l, 0, 0)).ToList();
    }

    public async Task<int> GetVersionAsync(CancellationToken ct = default) => await db.ScoreWeights.AsNoTracking().MaxAsync(w => (int?)w.Version, ct) ?? 1;

    public async Task<Result> SaveAsync(Guid adminId, IReadOnlyList<ScoreWeightView> weights, CancellationToken ct = default)
    {
        var levels = Enum.GetValues<VerificationLevel>();
        if (weights.Select(w => w.Level).Distinct().Count() != levels.Length || weights.Count != levels.Length) return Result.Fail(ErrorCodes.Validation, "Provide exactly one row per verification level.");
        if (weights.Any(w => w.Points is < 0 or > 50 || w.Cap is < 0 or > 20)) return Result.Fail(ErrorCodes.Validation, "Points must be 0 to 50 and caps 0 to 20.");

        var before = await GetAsync(ct);
        var version = await GetVersionAsync(ct) + 1;
        var now = clock.UtcNow;
        var existing = await db.ScoreWeights.ToListAsync(ct);
        foreach (var w in weights)
        {
            var row = existing.FirstOrDefault(e => e.Level == w.Level);
            if (row is null) db.ScoreWeights.Add(new ScoreWeight { Level = w.Level, Points = w.Points, Cap = w.Cap, Version = version, UpdatedAt = now, UpdatedById = adminId });
            else { row.Points = w.Points; row.Cap = w.Cap; row.Version = version; row.UpdatedAt = now; row.UpdatedById = adminId; }
        }
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.ScoreWeightsUpdated, "ScoreWeight", version.ToString(), new { before, after = weights, version }, adminId, ct);
        return Result.Ok();
    }
}
