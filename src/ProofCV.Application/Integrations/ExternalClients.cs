namespace ProofCV.Application.Integrations;

// ======[ Shared client contracts ]=========
public enum ApiStatus { Ok, NotFound, Unavailable, Failed }
public sealed record ApiResult<T>(ApiStatus Status, T? Value = default, string? Error = null)
{
    public bool IsOk => Status == ApiStatus.Ok;
    public static ApiResult<T> Ok(T value) => new(ApiStatus.Ok, value);
    public static ApiResult<T> Of(ApiStatus status, string? error) => new(status, default, error);
}

public sealed record CfUserInfo(string Handle, int? Rating, int? MaxRating, string? Rank, string? MaxRank, int Contribution);
public interface ICodeforcesClient
{
    Task<ApiResult<CfUserInfo>> GetUserInfoAsync(string handle, CancellationToken ct = default);
    Task<ApiResult<IReadOnlyList<CfSubmission>>> GetRecentSubmissionsAsync(string handle, int count, CancellationToken ct = default);
}

public sealed record GhUser(long Id, string Login, int PublicRepos, int Followers, DateTime? CreatedAt, string HtmlUrl);
public sealed record GhRepo(string FullName, bool IsPrivate, string OwnerLogin, long OwnerId);
public sealed record GhContributor(string Login, long Id);
public interface IGitHubClient
{
    Task<ApiResult<GhUser>> GetUserAsync(string login, CancellationToken ct = default);
    Task<ApiResult<GhRepo>> GetRepoAsync(string owner, string repo, CancellationToken ct = default);
    Task<ApiResult<IReadOnlyList<GhContributor>>> GetContributorsAsync(string owner, string repo, CancellationToken ct = default);   // first page only
}
