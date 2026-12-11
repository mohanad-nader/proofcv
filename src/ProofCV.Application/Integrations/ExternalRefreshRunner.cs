using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Entities.Issuers;
using ProofCV.Domain.Enums;
namespace ProofCV.Application.Integrations;

// ======[ ExternalRefreshRunner ]=========  logic of the scheduled refresh, kept apart from the hosted job so tests can call it
public sealed class ExternalRefreshRunner(IAppDbContext db, IClock clock, ICodeforcesClient cf, IGitHubClient gh, IVerificationRecorder recorder, INotificationService notify)
{
    public const int BatchSize = 50;
    private static readonly TimeSpan ExtendWhenLessThan = TimeSpan.FromDays(14);
    private sealed record ActiveSuccess(Guid ClaimId, string SourceKey, DateTime? ExpiresAt);

    public async Task<int> RunBatchAsync(CancellationToken ct)
    {
        var links = await db.ExternalAccountLinks.Where(l => l.Status == LinkStatus.Linked).OrderBy(l => l.LastSyncAt).Take(BatchSize).ToListAsync(ct);
        var done = 0;
        foreach (var link in links)
        {
            ct.ThrowIfCancellationRequested();
            try { if (link.Provider == ExternalProvider.Codeforces) await RefreshCodeforces(link, ct); else await RefreshGitHub(link, ct); done++; }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                link.LastSyncError = Cut(ex.Message); link.LastSyncAt = clock.UtcNow;       // never abort the batch
                await db.SaveChangesAsync(ct);
            }
        }
        return done;
    }

    private static string Cut(string? s) => string.IsNullOrEmpty(s) ? "Refresh failed." : s.Length <= 500 ? s : s[..500];

    private async Task<List<ActiveSuccess>> ActiveSuccesses(Guid userId, string keyOrPrefix, bool prefix)
    {
        var now = clock.UtcNow;
        var succ = await db.Claims.AsNoTracking().Where(c => c.OwnerId == userId && !c.IsArchived).SelectMany(c => c.Attempts)
            .Where(a => a.Outcome == AttemptOutcome.Succeeded && a.Method == VerificationMethod.ExternalApi && (prefix ? a.SourceKey.StartsWith(keyOrPrefix) : a.SourceKey == keyOrPrefix)
                        && (a.ExpiresAt == null || a.ExpiresAt > now))
            .Select(a => new { a.Id, a.ClaimId, a.SourceKey, a.ExpiresAt }).ToListAsync();
        var ids = succ.Select(s => s.Id).ToList();
        var superseded = (await db.VerificationAttempts.AsNoTracking().Where(a => a.SupersedesAttemptId != null && ids.Contains(a.SupersedesAttemptId.Value))
            .Select(a => a.SupersedesAttemptId!.Value).ToListAsync()).ToHashSet();
        return succ.Where(s => !superseded.Contains(s.Id)).GroupBy(s => new { s.ClaimId, s.SourceKey })
            .Select(g => new ActiveSuccess(g.Key.ClaimId, g.Key.SourceKey, g.Max(x => x.ExpiresAt))).ToList();
    }

    // ======[ Codeforces ]=========
    private async Task RefreshCodeforces(ExternalAccountLink link, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var info = await cf.GetUserInfoAsync(link.Handle, ct);
        if (info.Status == ApiStatus.NotFound)
        {
            link.Status = LinkStatus.Error; link.LastSyncError = "The Codeforces handle no longer exists."; link.LastSyncAt = now;
            await db.SaveChangesAsync(ct);
            await notify.NotifyAsync(new NotificationRequest(link.UserId, NotificationType.ExternalSyncChange, "Codeforces account not found",
                $"The handle {link.Handle} no longer exists on Codeforces. Your link needs attention.", "/candidate/connections"));
            return;
        }
        if (!info.IsOk) { link.LastSyncError = Cut(info.Error ?? "Codeforces is not reachable."); link.LastSyncAt = now; await db.SaveChangesAsync(ct); return; }

        var old = ExternalSnapshots.ParseCodeforces(link.SnapshotJson);
        var changed = ExternalSnapshots.CfChanged(old, info.Value!);
        var key = $"cf:{link.ExternalUserId}";
        foreach (var s in await ActiveSuccesses(link.UserId, key, false))
        {
            var dueSoon = s.ExpiresAt is not null && s.ExpiresAt - now < ExtendWhenLessThan;
            if (!changed && !dueSoon) continue;
            await recorder.AppendAsync(new AppendAttemptRequest(s.ClaimId, VerificationMethod.ExternalApi, AttemptOutcome.Succeeded, VerificationLevel.AccountApiVerified, key,
                ExternalSnapshots.CodeforcesVerifier, ExternalSnapshots.CodeforcesResult(info.Value!, now), now.Add(ExternalApiStrategy.Lifetime)));
        }
        link.SnapshotJson = ExternalSnapshots.Codeforces(info.Value!, now, old?.ChallengeSubmissionId);
        link.LastSyncAt = now; link.LastSyncError = null;
        await db.SaveChangesAsync(ct);
    }

    // ======[ GitHub ]=========
    private async Task RefreshGitHub(ExternalAccountLink link, CancellationToken ct)
    {
        var now = clock.UtcNow;
        var user = await gh.GetUserAsync(link.Handle, ct);
        if (user.Status == ApiStatus.NotFound)
        {
            link.Status = LinkStatus.Error; link.LastSyncError = "The GitHub account no longer exists."; link.LastSyncAt = now;
            await db.SaveChangesAsync(ct);
            await notify.NotifyAsync(new NotificationRequest(link.UserId, NotificationType.ExternalSyncChange, "GitHub account not found",
                $"The account {link.Handle} no longer exists on GitHub. Your link needs attention.", "/candidate/connections"));
            return;
        }
        if (!user.IsOk) { link.LastSyncError = Cut(user.Error ?? "GitHub is not reachable."); link.LastSyncAt = now; await db.SaveChangesAsync(ct); return; }

        foreach (var s in await ActiveSuccesses(link.UserId, $"gh:{link.ExternalUserId}:", true))
        {
            var repoName = s.SourceKey[$"gh:{link.ExternalUserId}:".Length..]; var parts = repoName.Split('/', 2);
            if (parts.Length != 2) continue;
            var still = await StillRelated(link, parts[0], parts[1], ct);
            if (still is null) continue;                                                      // service unavailable, keep as is
            if (still == false)
            {
                await recorder.AppendAsync(new AppendAttemptRequest(s.ClaimId, VerificationMethod.ExternalApi, AttemptOutcome.Failed, null, s.SourceKey,
                    ExternalSnapshots.GitHubVerifier, ErrorMessage: "The repository relationship could not be confirmed again."));
                await notify.NotifyAsync(new NotificationRequest(link.UserId, NotificationType.ExternalSyncChange, "Project verification lost",
                    $"GitHub no longer shows {link.Handle} as owner or contributor of {repoName}.", "/candidate/claims"));
            }
            else if (s.ExpiresAt is not null && s.ExpiresAt - now < ExtendWhenLessThan)
                await recorder.AppendAsync(new AppendAttemptRequest(s.ClaimId, VerificationMethod.ExternalApi, AttemptOutcome.Succeeded, VerificationLevel.AccountApiVerified, s.SourceKey,
                    ExternalSnapshots.GitHubVerifier, ExternalSnapshots.GitHubResult(link.Handle, repoName, now), now.Add(ExternalApiStrategy.Lifetime)));
        }
        link.SnapshotJson = ExternalSnapshots.GitHub(user.Value!, now); link.LastSyncAt = now; link.LastSyncError = null;
        await db.SaveChangesAsync(ct);
    }

    private async Task<bool?> StillRelated(ExternalAccountLink link, string owner, string repo, CancellationToken ct)
    {
        var r = await gh.GetRepoAsync(owner, repo, ct);
        if (r.Status == ApiStatus.NotFound || (r.IsOk && r.Value!.IsPrivate)) return false;
        if (!r.IsOk) return null;
        if (string.Equals(r.Value!.OwnerLogin, link.Handle, StringComparison.OrdinalIgnoreCase) || r.Value.OwnerId.ToString() == link.ExternalUserId) return true;
        var c = await gh.GetContributorsAsync(owner, repo, ct);
        if (!c.IsOk) return null;
        return c.Value!.Any(x => x.Id.ToString() == link.ExternalUserId || string.Equals(x.Login, link.Handle, StringComparison.OrdinalIgnoreCase));
    }
}
