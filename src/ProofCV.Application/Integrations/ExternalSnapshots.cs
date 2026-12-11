using System.Globalization;
using System.Text.Json.Nodes;
namespace ProofCV.Application.Integrations;

public sealed record CfSnapshot(int? Rating, int? MaxRating, string? Rank, string? MaxRank, int Contribution, long? ChallengeSubmissionId, DateTime? FetchedAt);

// ======[ ExternalSnapshots ]=========  JSON shapes stored in ExternalAccountLink.SnapshotJson and attempt ResultJson
public static class ExternalSnapshots
{
    public const string CodeforcesVerifier = "Codeforces account (API)";
    public const string GitHubVerifier = "GitHub account (API)";
    private static string Iso(DateTime d) => DateTime.SpecifyKind(d, DateTimeKind.Utc).ToString("O", CultureInfo.InvariantCulture);

    public static string Codeforces(CfUserInfo i, DateTime now, long? challengeSubmissionId) =>
        new JsonObject
        {
            ["rating"] = i.Rating, ["maxRating"] = i.MaxRating, ["rank"] = i.Rank, ["maxRank"] = i.MaxRank, ["contribution"] = i.Contribution,
            ["fetchedAt"] = Iso(now), ["challengeSubmissionId"] = challengeSubmissionId
        }.ToJsonString();

    public static CfSnapshot? ParseCodeforces(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return null;
        try
        {
            var o = JsonNode.Parse(json)?.AsObject(); if (o is null) return null;
            return new CfSnapshot((int?)o["rating"], (int?)o["maxRating"], (string?)o["rank"], (string?)o["maxRank"], (int?)o["contribution"] ?? 0,
                (long?)o["challengeSubmissionId"], DateTime.TryParse((string?)o["fetchedAt"], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var f) ? f : null);
        }
        catch (Exception) { return null; }                   // corrupt snapshot is treated as missing
    }

    public static bool CfChanged(CfSnapshot? old, CfUserInfo now) => old is null || old.Rating != now.Rating || old.MaxRating != now.MaxRating || old.Rank != now.Rank;

    public static string CodeforcesSummary(CfUserInfo i, DateTime now) =>
        (i.Rating is null ? $"Codeforces account {i.Handle} is linked and unrated." : $"Codeforces rating {i.Rating} (max {i.MaxRating}, {i.Rank}).") + $" Read on {now:yyyy-MM-dd}.";

    public static string CodeforcesResult(CfUserInfo i, DateTime now) =>
        new JsonObject { ["summary"] = CodeforcesSummary(i, now), ["rating"] = i.Rating, ["maxRating"] = i.MaxRating, ["rank"] = i.Rank }.ToJsonString();

    public static string GitHub(GhUser u, DateTime now) =>
        new JsonObject { ["login"] = u.Login, ["publicRepos"] = u.PublicRepos, ["followers"] = u.Followers, ["createdAt"] = u.CreatedAt is null ? null : Iso(u.CreatedAt.Value), ["fetchedAt"] = Iso(now) }.ToJsonString();

    public static string GitHubSummary(string login, string repo, DateTime now) => $"GitHub account {login} owns or contributed to {repo}. Read on {now:yyyy-MM-dd}.";
    public static string GitHubResult(string login, string repo, DateTime now) => new JsonObject { ["summary"] = GitHubSummary(login, repo, now), ["login"] = login, ["repo"] = repo }.ToJsonString();
}
