using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProofCV.Application.Integrations;
using ProofCV.Infrastructure.Jobs.Platform;
namespace ProofCV.Infrastructure.Jobs.Integrations;

// ======[ ExternalRefreshJob ]=========  every Jobs:ExternalRefresh:IntervalHours (default 6), logged as "external-refresh"
public sealed class ExternalRefreshJob(IServiceScopeFactory scopes, ILogger<ExternalRefreshJob> log, IConfiguration cfg)
    : TimedJob(scopes, log, "external-refresh", TimeSpan.FromHours(Math.Max(1, cfg.GetValue("Jobs:ExternalRefresh:IntervalHours", 6))))
{
    protected override Task<int> RunOnceAsync(IServiceProvider sp, CancellationToken ct) => sp.GetRequiredService<ExternalRefreshRunner>().RunBatchAsync(ct);
}
