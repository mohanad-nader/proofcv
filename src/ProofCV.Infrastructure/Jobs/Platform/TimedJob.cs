using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ProofCV.Infrastructure.Jobs.Platform;

// ======[ TimedJob ]=========
// Base class for every background job (B, C, D inherit it). Each tick runs inside IJobRunLogger; failures never kill the host.
public abstract class TimedJob(IServiceScopeFactory scopes, ILogger log, string name, TimeSpan interval) : BackgroundService
{
    protected abstract Task<int> RunOnceAsync(IServiceProvider sp, CancellationToken ct);   // returns items processed

    protected override async Task ExecuteAsync(CancellationToken stop)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(10), stop); } catch (OperationCanceledException) { return; }   // let the app start
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var runner = scope.ServiceProvider.GetRequiredService<IJobRunLogger>();
                await runner.RunAsync(name, ct => RunOnceAsync(scope.ServiceProvider, ct), stop);
            }
            catch (OperationCanceledException) when (stop.IsCancellationRequested) { return; }
            catch (Exception ex) { log.LogError(ex, "Job {Job} crashed", name); }                   // never kill the host
        } while (await WaitAsync(timer, stop));
    }

    private static async Task<bool> WaitAsync(PeriodicTimer t, CancellationToken ct)
    {
        try { return await t.WaitForNextTickAsync(ct); } catch (OperationCanceledException) { return false; }
    }
}
