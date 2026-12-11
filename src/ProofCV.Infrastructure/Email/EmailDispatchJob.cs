using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProofCV.Infrastructure.Jobs.Platform;

namespace ProofCV.Infrastructure.Email;

// ======[ EmailDispatchJob ]=========
public sealed class EmailDispatchJob(IServiceScopeFactory scopes, ILogger<EmailDispatchJob> log, IConfiguration cfg)
    : TimedJob(scopes, log, "email-dispatch", TimeSpan.FromSeconds(cfg.GetValue("Jobs:EmailDispatch:IntervalSeconds", 15)))
{
    protected override Task<int> RunOnceAsync(IServiceProvider sp, CancellationToken ct) =>
        sp.GetRequiredService<EmailDispatcher>().DispatchBatchAsync(ct);
}
