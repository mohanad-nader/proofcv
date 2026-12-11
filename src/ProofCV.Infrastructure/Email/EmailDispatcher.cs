using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace ProofCV.Infrastructure.Email;

// ======[ EmailDispatcher ]=========
// Claims a batch with a short lock so two dispatchers never double send, renders, sends, retries with backoff.
public sealed class EmailDispatcher(IAppDbContext db, IClock clock, EmailTemplateRenderer renderer, ISmtpTransport transport, ILogger<EmailDispatcher> log)
{
    public static readonly int[] RetryMinutes = [1, 5, 30, 120, 720];
    public const int MaxAttempts = 5;

    public async Task<int> DispatchBatchAsync(CancellationToken ct)
    {
        var now = clock.UtcNow;
        var ids = await db.EmailOutbox
            .Where(e => e.Status == EmailStatus.Pending && e.NextAttemptAt <= now && (e.LockedUntil == null || e.LockedUntil < now))
            .OrderBy(e => e.NextAttemptAt).Select(e => e.Id).Take(20).ToListAsync(ct);

        var sent = 0;
        foreach (var id in ids)
        {
            var lockUntil = now.AddMinutes(2);
            var locked = await db.EmailOutbox.Where(e => e.Id == id && e.Status == EmailStatus.Pending && (e.LockedUntil == null || e.LockedUntil < now))
                .ExecuteUpdateAsync(s => s.SetProperty(e => e.LockedUntil, lockUntil), ct);
            if (locked == 0) continue;                         // someone else took it

            var row = await db.EmailOutbox.AsNoTracking().FirstAsync(e => e.Id == id, ct);
            try
            {
                var data = JsonSerializer.Deserialize<Dictionary<string, string>>(row.DataJson) ?? [];
                var mail = renderer.Render(row.ToEmail, row.ToName, row.TemplateKey, data, row.Subject);
                await transport.SendAsync(mail, ct);
                var sentAt = clock.UtcNow;
                await db.EmailOutbox.Where(e => e.Id == id).ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Status, EmailStatus.Sent).SetProperty(e => e.SentAt, sentAt)
                    .SetProperty(e => e.LockedUntil, (DateTime?)null).SetProperty(e => e.LastError, (string?)null), ct);
                sent++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                var attempts = row.Attempts + 1;
                var failedForGood = attempts >= MaxAttempts;
                var next = now.AddMinutes(RetryMinutes[Math.Min(attempts, RetryMinutes.Length) - 1]);
                var err = ex.Message.Length > 1000 ? ex.Message[..1000] : ex.Message;
                log.LogWarning("Email {Id} attempt {Attempt} failed: {Error}", id, attempts, err);   // no recipient address in logs
                await db.EmailOutbox.Where(e => e.Id == id).ExecuteUpdateAsync(s => s
                    .SetProperty(e => e.Attempts, attempts).SetProperty(e => e.NextAttemptAt, next)
                    .SetProperty(e => e.Status, failedForGood ? EmailStatus.Failed : EmailStatus.Pending)
                    .SetProperty(e => e.LockedUntil, (DateTime?)null).SetProperty(e => e.LastError, err), ct);
            }
        }
        return sent;
    }
}
