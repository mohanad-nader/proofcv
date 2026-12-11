using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;
namespace ProofCV.Application.Integrations;

// ======[ ExternalApiStrategy ]=========  Account/API-verified. States only what was proven: account control and repository relationship.
public sealed class ExternalApiStrategy(IAppDbContext db, IClock clock, ICodeforcesClient cf, IGitHubClient gh) : IVerificationStrategy
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);
    private static readonly Regex RepoRx = new(@"^([A-Za-z0-9_.-]{1,100})/([A-Za-z0-9_.-]{1,100})$", RegexOptions.Compiled);
    private static readonly Regex RepoUrlRx = new(@"^https?://(www\.)?github\.com/([A-Za-z0-9_.-]+)/([A-Za-z0-9_.-]+?)(\.git)?/?$", RegexOptions.Compiled | RegexOptions.IgnoreCase);
    public VerificationMethod Method => VerificationMethod.ExternalApi;

    private static StrategyResult Failed(string key, string display, string msg) => new(AttemptOutcome.Failed, null, key, display, ErrorMessage: msg);
    private static StrategyResult Error(string key, string display) => new(AttemptOutcome.Error, null, key, display, ErrorMessage: "The external service is not reachable right now. Try again later.");

    private static string? DataValue(string? dataJson, string name)
    {
        if (string.IsNullOrWhiteSpace(dataJson)) return null;
        try { using var d = JsonDocument.Parse(dataJson); return d.RootElement.ValueKind == JsonValueKind.Object && d.RootElement.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null; }
        catch (JsonException) { return null; }
    }

    public Task<StrategyResult> StartAsync(VerificationContext ctx, Guid attemptId, CancellationToken ct = default) => ctx.ClaimTypeKey switch
    {
        "competitive" => Competitive(ctx, ct),
        "project" => Project(ctx, ct),
        _ => Task.FromResult(Failed("api:unsupported", "External API check", "This claim type cannot be verified with an external account."))
    };

    // ======[ competitive ]=========
    private async Task<StrategyResult> Competitive(VerificationContext ctx, CancellationToken ct = default)
    {
        var link = await db.ExternalAccountLinks.AsNoTracking().FirstOrDefaultAsync(l => l.UserId == ctx.OwnerId && l.Provider == ExternalProvider.Codeforces && l.Status == LinkStatus.Linked, ct);
        if (link is null) return Failed("cf:none", ExternalSnapshots.CodeforcesVerifier, "Connect your account first.");
        var key = $"cf:{link.ExternalUserId}";
        var wanted = ctx.Input.ExternalHandle ?? DataValue(ctx.DataJson, "handle");
        if (!string.IsNullOrWhiteSpace(wanted) && !string.Equals(wanted.Trim(), link.Handle, StringComparison.OrdinalIgnoreCase))
            return Failed(key, ExternalSnapshots.CodeforcesVerifier, "The handle on this claim does not match your connected Codeforces account.");
        var info = await cf.GetUserInfoAsync(link.Handle, ct);
        if (info.Status == ApiStatus.NotFound) return Failed(key, ExternalSnapshots.CodeforcesVerifier, "That Codeforces handle no longer exists.");
        if (!info.IsOk) return Error(key, ExternalSnapshots.CodeforcesVerifier);
        var now = clock.UtcNow;
        return new StrategyResult(AttemptOutcome.Succeeded, VerificationLevel.AccountApiVerified, key, ExternalSnapshots.CodeforcesVerifier,
            ExternalSnapshots.CodeforcesResult(info.Value!, now), now.Add(Lifetime));
    }

    // ======[ project ]=========
    private async Task<StrategyResult> Project(VerificationContext ctx, CancellationToken ct = default)
    {
        var link = await db.ExternalAccountLinks.AsNoTracking().FirstOrDefaultAsync(l => l.UserId == ctx.OwnerId && l.Provider == ExternalProvider.GitHub && l.Status == LinkStatus.Linked, ct);
        if (link is null) return Failed("gh:none", ExternalSnapshots.GitHubVerifier, "Connect your account first.");
        var repoText = ctx.Input.RepoFullName;
        if (string.IsNullOrWhiteSpace(repoText) && DataValue(ctx.DataJson, "repoUrl") is { } url && RepoUrlRx.Match(url.Trim()) is { Success: true } um)
            repoText = $"{um.Groups[2].Value}/{um.Groups[3].Value}";
        var m = RepoRx.Match((repoText ?? "").Trim());
        if (!m.Success) return Failed($"gh:{link.ExternalUserId}:none", ExternalSnapshots.GitHubVerifier, "Enter the repository as owner/name.");
        string owner = m.Groups[1].Value, name = m.Groups[2].Value;
        var key = $"gh:{link.ExternalUserId}:{owner}/{name}";
        var repo = await gh.GetRepoAsync(owner, name, ct);
        if (repo.Status == ApiStatus.NotFound || (repo.IsOk && repo.Value!.IsPrivate)) return Failed(key, ExternalSnapshots.GitHubVerifier, "The repository was not found or is not public.");
        if (!repo.IsOk) return Error(key, ExternalSnapshots.GitHubVerifier);
        var owns = string.Equals(repo.Value!.OwnerLogin, link.Handle, StringComparison.OrdinalIgnoreCase) || repo.Value.OwnerId.ToString() == link.ExternalUserId;
        if (!owns)
        {
            var contrib = await gh.GetContributorsAsync(owner, name, ct);
            if (!contrib.IsOk) return Error(key, ExternalSnapshots.GitHubVerifier);
            owns = contrib.Value!.Any(c => c.Id.ToString() == link.ExternalUserId || string.Equals(c.Login, link.Handle, StringComparison.OrdinalIgnoreCase));
        }
        if (!owns) return Failed(key, ExternalSnapshots.GitHubVerifier, $"GitHub account {link.Handle} is neither the owner nor a listed contributor of this repository.");
        var now = clock.UtcNow;
        return new StrategyResult(AttemptOutcome.Succeeded, VerificationLevel.AccountApiVerified, key, ExternalSnapshots.GitHubVerifier,
            ExternalSnapshots.GitHubResult(link.Handle, $"{owner}/{name}", now), now.Add(Lifetime));
    }
}
