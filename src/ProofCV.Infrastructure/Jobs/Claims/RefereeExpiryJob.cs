using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProofCV.Infrastructure.Jobs.Platform;

namespace ProofCV.Infrastructure.Jobs.Claims;

// ======[ RefereeExpiryJob ]=========  open referee requests and email challenges past their expiry
public sealed class RefereeExpiryJob(IServiceScopeFactory scopes, ILogger<RefereeExpiryJob> log)
    : TimedJob(scopes, log, "referee-expiry", TimeSpan.FromMinutes(30))
{
    protected override async Task<int> RunOnceAsync(IServiceProvider sp, CancellationToken ct) => await RunAsync(sp, ct);

    public static async Task<int> RunAsync(IServiceProvider sp, CancellationToken ct)
    {
        var db = sp.GetRequiredService<IAppDbContext>(); var clock = sp.GetRequiredService<IClock>();
        var recorder = sp.GetRequiredService<IVerificationRecorder>(); var notifications = sp.GetRequiredService<INotificationService>();
        var now = clock.UtcNow; var n = 0;

        var requests = await db.RefereeRequests.Where(r => r.Response == RefereeResponse.Pending && r.ExpiresAt <= now).Select(r => new { r.Id, r.AttemptId, r.ClaimId }).ToListAsync(ct);
        foreach (var r in requests)
        {
            var rows = await db.RefereeRequests.Where(x => x.Id == r.Id && x.Response == RefereeResponse.Pending).ExecuteUpdateAsync(s => s.SetProperty(x => x.Response, RefereeResponse.Expired), ct);
            if (rows == 0) continue;
            try { await recorder.CompleteAsync(r.AttemptId, new CompleteAttemptRequest(AttemptOutcome.Expired, null, null, null, "The referee did not answer in time"), ct); } catch (InvalidOperationException) { }
            var claim = await db.Claims.AsNoTracking().Where(c => c.Id == r.ClaimId).Select(c => new { c.OwnerId, c.Title }).FirstOrDefaultAsync(ct);
            if (claim is not null)
                await notifications.NotifyAsync(new NotificationRequest(claim.OwnerId, NotificationType.RefereeResponse, "A referee request expired",
                    $"Nobody answered the request for \"{claim.Title}\" in time. You can ask again.", $"/candidate/claims/{r.ClaimId}"), ct);
            n++;
        }

        var challenges = await db.EmailChallenges.Where(e => e.ConsumedAt == null && e.ExpiresAt <= now).Select(e => new { e.Id, e.AttemptId }).ToListAsync(ct);
        foreach (var c in challenges)
        {
            var rows = await db.EmailChallenges.Where(x => x.Id == c.Id && x.ConsumedAt == null).ExecuteUpdateAsync(s => s.SetProperty(x => x.ConsumedAt, now), ct);
            if (rows == 0) continue;
            try { await recorder.CompleteAsync(c.AttemptId, new CompleteAttemptRequest(AttemptOutcome.Expired, null, null, null, "The email link expired"), ct); } catch (InvalidOperationException) { }
            n++;
        }
        return n;
    }
}
