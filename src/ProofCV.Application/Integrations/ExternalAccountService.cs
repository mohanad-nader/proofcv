using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Issuers;
using ProofCV.Domain.Enums;
using CfChallengeView = ProofCV.Application.Abstractions.CodeforcesChallenge;
namespace ProofCV.Application.Integrations;

public sealed class ExternalAccountService(IAppDbContext db, IClock clock, IAuditLogger audit, ICodeforcesClient cf, IGitHubClient gh,
    IVerificationRecorder recorder, IConfiguration cfg) : IExternalAccountService
{
    private static readonly Regex HandleRx = new(@"^[A-Za-z0-9_.-]{3,24}$", RegexOptions.Compiled);
    private string ProblemKey => cfg["Integrations:Codeforces:ChallengeProblem"] is { Length: > 0 } k ? k.Trim() : "4A";
    private int Minutes => int.TryParse(cfg["Integrations:Codeforces:ChallengeMinutes"], out var m) && m > 0 ? m : 20;

    // ======[ Reads ]=========
    public async Task<IReadOnlyList<ExternalAccountView>> ListAsync(Guid userId, CancellationToken ct = default) =>
        await db.ExternalAccountLinks.AsNoTracking().Where(l => l.UserId == userId).OrderBy(l => l.Provider)
            .Select(l => new ExternalAccountView(l.Provider, l.Handle, l.ProfileUrl, l.Status, l.LastSyncAt, l.SnapshotJson, l.IsPublic)).ToListAsync(ct);

    public async Task<ExternalAccountLink?> GetLinkAsync(Guid userId, ExternalProvider provider) =>
        await db.ExternalAccountLinks.AsNoTracking().FirstOrDefaultAsync(l => l.UserId == userId && l.Provider == provider);

    // ======[ Codeforces ]=========
    public async Task<Result<CfChallengeView>> BeginCodeforcesLinkAsync(Guid userId, string handle, CancellationToken ct = default)
    {
        handle = (handle ?? "").Trim();
        if (!HandleRx.IsMatch(handle)) return Result<CfChallengeView>.Fail(ErrorCodes.Validation, "Enter a valid Codeforces handle.");
        if (CodeforcesChallenge.ParseKey(ProblemKey) is null) return Result<CfChallengeView>.Fail(ErrorCodes.Unsupported, "The challenge problem is not configured correctly.");
        var mine = await db.ExternalAccountLinks.FirstOrDefaultAsync(l => l.UserId == userId && l.Provider == ExternalProvider.Codeforces, ct);
        if (mine?.Status == LinkStatus.Linked) return Result<CfChallengeView>.Fail(ErrorCodes.Conflict, "A Codeforces account is already linked. Disconnect it first.");
        var info = await cf.GetUserInfoAsync(handle, ct);
        if (info.Status == ApiStatus.NotFound) return Result<CfChallengeView>.Fail(ErrorCodes.Validation, "No Codeforces user with that handle was found.");
        if (!info.IsOk) return Result<CfChallengeView>.Fail(ErrorCodes.ExternalUnavailable, "Codeforces is not reachable right now. Try again in a minute.");
        var key = info.Value!.Handle.ToLowerInvariant();

        var other = await db.ExternalAccountLinks.FirstOrDefaultAsync(l => l.Provider == ExternalProvider.Codeforces && l.ExternalUserId == key && l.UserId != userId, ct);
        if (other is not null)
        {
            if (other.Status == LinkStatus.Linked) return Result<CfChallengeView>.Fail(ErrorCodes.Conflict, "This Codeforces handle is already linked to another account.");
            db.ExternalAccountLinks.Remove(other); await db.SaveChangesAsync(ct);       // abandoned, never-verified claim on the handle
        }
        var now = clock.UtcNow;
        var link = mine ?? new ExternalAccountLink { UserId = userId, Provider = ExternalProvider.Codeforces };
        link.ExternalUserId = key; link.Handle = info.Value.Handle; link.ProfileUrl = $"https://codeforces.com/profile/{info.Value.Handle}";
        link.Status = LinkStatus.PendingChallenge; link.ChallengeCode = ProblemKey.ToUpperInvariant(); link.ChallengeExpiresAt = now.AddMinutes(Minutes);
        link.LastSyncError = null; link.SnapshotJson = null; link.LinkedAt = null;
        if (mine is null) db.ExternalAccountLinks.Add(link);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Result<CfChallengeView>.Fail(ErrorCodes.Conflict, "This Codeforces handle is already linked to another account."); }
        var text = $"Open the problem on Codeforces while logged in as {link.Handle}. Submit a solution that does not compile (for example a file containing only pcv, language C++). " +
                   $"Wait for the verdict Compilation error, then press Verify here. You have {Minutes} minutes.";
        return Result<CfChallengeView>.Ok(new CfChallengeView(link.Handle, link.ChallengeCode, link.ChallengeExpiresAt.Value, text));
    }

    public async Task<Result> ConfirmCodeforcesLinkAsync(Guid userId, CancellationToken ct = default)
    {
        var link = await db.ExternalAccountLinks.FirstOrDefaultAsync(l => l.UserId == userId && l.Provider == ExternalProvider.Codeforces, ct);
        if (link is null || link.Status != LinkStatus.PendingChallenge || link.ChallengeExpiresAt is null || link.ChallengeCode is null)
            return Result.Fail(ErrorCodes.NotFound, "There is no pending Codeforces link. Start again.");
        var now = clock.UtcNow; var end = link.ChallengeExpiresAt.Value;
        if (now > end.AddMinutes(2)) return Result.Fail(ErrorCodes.TokenExpired, "The time window has ended. Start again to get a new window.");
        var subs = await cf.GetRecentSubmissionsAsync(link.Handle, 20, ct);
        if (!subs.IsOk) return Result.Fail(ErrorCodes.ExternalUnavailable, "Codeforces is not reachable right now. Try again in a minute.");

        var others = await db.ExternalAccountLinks.AsNoTracking().Where(l => l.Id != link.Id && l.SnapshotJson != null).Select(l => l.SnapshotJson).ToListAsync(ct);
        var used = others.Select(ExternalSnapshots.ParseCodeforces).Where(s => s?.ChallengeSubmissionId is not null).Select(s => s!.ChallengeSubmissionId!.Value).ToHashSet();
        var hit = CodeforcesChallenge.Find(subs.Value!, link.ChallengeCode, end.AddMinutes(-Minutes), end, used.Contains);
        if (hit is null)
            return Result.Fail(ErrorCodes.Validation, $"No compilation-error submission to {link.ChallengeCode} found in the last {Minutes} minutes. It can take a few seconds to appear.");

        var info = await cf.GetUserInfoAsync(link.Handle, ct);
        if (!info.IsOk) return Result.Fail(ErrorCodes.ExternalUnavailable, "Codeforces is not reachable right now. Try again in a minute.");
        link.Status = LinkStatus.Linked; link.LinkedAt = now; link.LastSyncAt = now; link.LastSyncError = null;
        link.ChallengeCode = null; link.ChallengeExpiresAt = null; link.SnapshotJson = ExternalSnapshots.Codeforces(info.Value!, now, hit.Id);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.ExternalLinked, "ExternalAccountLink", link.Id.ToString(), new { provider = "Codeforces", handle = link.Handle, submissionId = hit.Id }, userId);
        return Result.Ok();
    }

    // ======[ GitHub ]=========
    public async Task<Result> CompleteGitHubLinkAsync(Guid userId, string githubUserId, string login, CancellationToken ct = default)
    {
        githubUserId = (githubUserId ?? "").Trim(); login = (login ?? "").Trim();
        if (githubUserId.Length is 0 or > 100 || !githubUserId.All(char.IsDigit) || login.Length is 0 or > 100)
            return Result.Fail(ErrorCodes.Validation, "GitHub did not return a valid account.");
        var taken = await db.ExternalAccountLinks.AnyAsync(l => l.Provider == ExternalProvider.GitHub && l.ExternalUserId == githubUserId && l.UserId != userId, ct);
        if (taken) return Result.Fail(ErrorCodes.Conflict, "This GitHub account is already linked to another user.");
        var link = await db.ExternalAccountLinks.FirstOrDefaultAsync(l => l.UserId == userId && l.Provider == ExternalProvider.GitHub, ct);
        if (link is not null && link.ExternalUserId != githubUserId) return Result.Fail(ErrorCodes.Conflict, "A different GitHub account is already linked. Disconnect it first.");
        var now = clock.UtcNow;
        var user = await gh.GetUserAsync(login, ct);                                  // best effort, link works without a snapshot
        var isNew = link is null;
        link ??= new ExternalAccountLink { UserId = userId, Provider = ExternalProvider.GitHub, ExternalUserId = githubUserId };
        link.Handle = login; link.ProfileUrl = $"https://github.com/{login}"; link.Status = LinkStatus.Linked; link.LinkedAt ??= now;
        link.ChallengeCode = null; link.ChallengeExpiresAt = null;
        if (user.IsOk) { link.SnapshotJson = ExternalSnapshots.GitHub(user.Value!, now); link.LastSyncAt = now; link.LastSyncError = null; }
        else link.LastSyncError = "Could not read GitHub profile data yet.";
        if (isNew) db.ExternalAccountLinks.Add(link);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Result.Fail(ErrorCodes.Conflict, "This GitHub account is already linked to another user."); }
        await audit.LogAsync(AuditActions.ExternalLinked, "ExternalAccountLink", link.Id.ToString(), new { provider = "GitHub", login }, userId);
        return Result.Ok();
    }

    // ======[ Unlink and visibility ]=========
    public async Task<Result> UnlinkAsync(Guid userId, ExternalProvider provider, CancellationToken ct = default)
    {
        var link = await db.ExternalAccountLinks.FirstOrDefaultAsync(l => l.UserId == userId && l.Provider == provider, ct);
        if (link is null) return Result.Fail(ErrorCodes.NotFound, "That account is not connected.");
        var wasLinked = link.Status == LinkStatus.Linked; var ext = link.ExternalUserId; var handle = link.Handle;
        db.ExternalAccountLinks.Remove(link); await db.SaveChangesAsync(ct);
        if (wasLinked)
        {
            var prefix = provider == ExternalProvider.GitHub ? $"gh:{ext}:" : $"cf:{ext}";
            var keys = await db.Claims.AsNoTracking().Where(c => c.OwnerId == userId).SelectMany(c => c.Attempts)
                .Where(a => a.SourceKey.StartsWith(prefix)).Select(a => a.SourceKey).Distinct().ToListAsync(ct);
            foreach (var k in keys) await recorder.SupersedeBySourceAsync(k, AttemptOutcome.Expired, "account unlinked");
        }
        await audit.LogAsync(AuditActions.ExternalUnlinked, "ExternalAccountLink", link.Id.ToString(), new { provider = provider.ToString(), handle }, userId);
        return Result.Ok();
    }

    public async Task<Result> SetPublicAsync(Guid userId, ExternalProvider provider, bool isPublic)
    {
        var link = await db.ExternalAccountLinks.FirstOrDefaultAsync(l => l.UserId == userId && l.Provider == provider);
        if (link is null || link.Status != LinkStatus.Linked) return Result.Fail(ErrorCodes.NotFound, "That account is not connected.");
        link.IsPublic = isPublic; await db.SaveChangesAsync(); return Result.Ok();
    }
}
