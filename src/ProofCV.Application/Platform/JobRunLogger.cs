using Microsoft.Extensions.Logging;

namespace ProofCV.Application.Platform;

// ======[ JobRunLogger ]=========
// Wraps a job run: start row, work, finish update. Exceptions are recorded, never rethrown (the host must not crash).
public sealed class JobRunLogger(IAppDbContext db, IClock clock, ILogger<JobRunLogger> log) : IJobRunLogger
{
    public async Task<int> RunAsync(string jobName, Func<CancellationToken, Task<int>> work, CancellationToken ct)
    {
        var row = new JobRunLog { JobName = jobName, StartedAt = clock.UtcNow };
        db.JobRunLogs.Add(row);
        await db.SaveChangesAsync(ct);
        var id = row.Id;
        int items = 0; string? error = null; var ok = true;
        try { items = await work(ct); }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { ok = false; error = "Cancelled"; }
        catch (Exception ex)
        {
            ok = false; error = ex.Message.Length > 2000 ? ex.Message[..2000] : ex.Message;
            log.LogError(ex, "Job {Job} failed", jobName);
            if (db is DbContext c) c.ChangeTracker.Clear();      // drop whatever half-finished state the work left behind
        }
        var finished = clock.UtcNow;
        await db.JobRunLogs.Where(x => x.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.FinishedAt, finished).SetProperty(x => x.Success, ok)
                .SetProperty(x => x.ItemsProcessed, items).SetProperty(x => x.Error, error), CancellationToken.None);
        return items;
    }
}
