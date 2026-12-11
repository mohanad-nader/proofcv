using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProofCV.Infrastructure.Jobs.Platform;

namespace ProofCV.Infrastructure.Jobs.Claims;

// ======[ ClaimExpiryJob ]=========  appends no rows (decision 9): recompute lets the resolver see ExpiresAt <= now
public sealed class ClaimExpiryJob(IServiceScopeFactory scopes, ILogger<ClaimExpiryJob> log)
    : TimedJob(scopes, log, "claim-expiry", TimeSpan.FromMinutes(15))
{
    protected override async Task<int> RunOnceAsync(IServiceProvider sp, CancellationToken ct) => await RunAsync(sp, ct);

    public static async Task<int> RunAsync(IServiceProvider sp, CancellationToken ct)
    {
        var db = sp.GetRequiredService<IAppDbContext>(); var clock = sp.GetRequiredService<IClock>();
        var recorder = sp.GetRequiredService<IVerificationRecorder>(); var notifications = sp.GetRequiredService<INotificationService>();
        var now = clock.UtcNow;

        var due = await db.Claims.AsNoTracking().Where(c => c.Status == ClaimStatus.Verified && c.ExpiresAt != null && c.ExpiresAt <= now).Select(c => c.Id).ToListAsync(ct);
        foreach (var id in due) await recorder.RecomputeAsync(id, ct);

        // one ClaimExpiring notification per claim per 30 days, for claims expiring within 14 days
        var horizon = now.AddDays(14); var recent = now.AddDays(-30);
        var soon = await db.Claims.AsNoTracking().Where(c => c.Status == ClaimStatus.Verified && c.ExpiresAt != null && c.ExpiresAt > now && c.ExpiresAt <= horizon)
            .Select(c => new { c.Id, c.OwnerId, c.Title, c.ExpiresAt }).ToListAsync(ct);
        foreach (var c in soon)
        {
            var link = $"/candidate/claims/{c.Id}";
            if (await db.Notifications.AnyAsync(n => n.UserId == c.OwnerId && n.Type == NotificationType.ClaimExpiring && n.LinkUrl == link && n.CreatedAt > recent, ct)) continue;
            await notifications.NotifyAsync(new NotificationRequest(c.OwnerId, NotificationType.ClaimExpiring, "A verification is about to expire",
                $"The verification of \"{c.Title}\" expires on {c.ExpiresAt:d MMM yyyy}. Run a new check to keep it.", link), ct);
        }
        return due.Count + soon.Count;
    }
}
