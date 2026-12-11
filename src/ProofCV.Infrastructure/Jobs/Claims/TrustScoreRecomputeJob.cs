using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProofCV.Infrastructure.Jobs.Platform;

namespace ProofCV.Infrastructure.Jobs.Claims;

// ======[ TrustScoreRecomputeJob ]=========  refreshes up to 200 snapshots whose FormulaVersion is older than the current weights
public sealed class TrustScoreRecomputeJob(IServiceScopeFactory scopes, ILogger<TrustScoreRecomputeJob> log)
    : TimedJob(scopes, log, "trust-score-recompute", TimeSpan.FromMinutes(5))
{
    protected override async Task<int> RunOnceAsync(IServiceProvider sp, CancellationToken ct) => await RunAsync(sp, ct);

    public static async Task<int> RunAsync(IServiceProvider sp, CancellationToken ct)
    {
        var db = sp.GetRequiredService<IAppDbContext>(); var weights = sp.GetRequiredService<IScoreWeightService>(); var scores = sp.GetRequiredService<ITrustScoreService>();
        var version = await weights.GetVersionAsync(ct);
        var stale = await db.TrustScoreSnapshots.AsNoTracking().Where(s => s.FormulaVersion != version).OrderBy(s => s.ComputedAt).Select(s => s.UserId).Take(200).ToListAsync(ct);
        foreach (var id in stale) await scores.RecomputeAsync(id, ct);
        return stale.Count;
    }
}
