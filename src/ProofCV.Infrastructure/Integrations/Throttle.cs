namespace ProofCV.Infrastructure.Integrations;

// ======[ Throttle ]=========  process-wide gate, one call at a time with a minimum gap
public sealed class Throttle
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private DateTime _last = DateTime.MinValue;
    public async Task<T> RunAsync<T>(int minIntervalMs, Func<Task<T>> call, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            var wait = _last.AddMilliseconds(minIntervalMs) - DateTime.UtcNow;
            if (wait > TimeSpan.Zero) await Task.Delay(wait, ct);
            try { return await call(); } finally { _last = DateTime.UtcNow; }
        }
        finally { _gate.Release(); }
    }
}
