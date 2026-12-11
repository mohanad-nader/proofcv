using System.Net;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Integrations;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Claims;
using ProofCV.Domain.Entities.Issuers;
using ProofCV.Domain.Enums;
using ProofCV.Infrastructure.Integrations.Codeforces;
using ProofCV.Infrastructure.Integrations.GitHub;
namespace ProofCV.Tests.Issuers;

internal sealed class CannedHandler(params (HttpStatusCode Code, string Body)[] responses) : HttpMessageHandler
{
    private int _i; public List<string> Requests { get; } = [];
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        Requests.Add(request.RequestUri!.ToString());
        var (code, body) = responses[Math.Min(_i++, responses.Length - 1)];
        return Task.FromResult(new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") });
    }
}

public class CodeforcesClientTests
{
    private static CodeforcesClient Client(CannedHandler h) => new(new HttpClient(h) { BaseAddress = new("https://codeforces.com/api/") },
        new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Integrations:Codeforces:MinIntervalMs"] = "0", ["Integrations:Codeforces:RetryDelayMs"] = "0" }).Build(), NullLogger<CodeforcesClient>.Instance);

    private const string Info = """{"status":"OK","result":[{"handle":"tourist","contribution":79,"rank":"legendary grandmaster","rating":3800,"maxRank":"tourist","maxRating":4009}]}""";
    private const string Status = """
        {"status":"OK","result":[
         {"id":260000001,"contestId":4,"creationTimeSeconds":1765000000,"problem":{"contestId":4,"index":"A","name":"Watermelon"},"verdict":"COMPILATION_ERROR"},
         {"id":259999999,"contestId":1,"creationTimeSeconds":1764990000,"problem":{"contestId":1,"index":"A"},"verdict":"OK"},
         {"id":1,"creationTimeSeconds":1764980000,"problem":{"index":"X"},"verdict":"OK"},
         {"id":2,"contestId":9,"creationTimeSeconds":1764970000,"problem":{"contestId":9,"index":"B"}}]}
        """;

    [Fact] public async Task User_info_is_parsed() { var r = await Client(new(( HttpStatusCode.OK, Info))).GetUserInfoAsync("tourist"); Assert.True(r.IsOk); Assert.Equal(3800, r.Value!.Rating); Assert.Equal("tourist", r.Value.MaxRank); }
    [Fact] public async Task Unrated_user_has_null_rating() { var r = await Client(new((HttpStatusCode.OK, """{"status":"OK","result":[{"handle":"x","contribution":0}]}"""))).GetUserInfoAsync("x"); Assert.Null(r.Value!.Rating); Assert.Null(r.Value.Rank); }
    [Fact] public async Task Unknown_handle_is_not_found() { var r = await Client(new((HttpStatusCode.OK, """{"status":"FAILED","comment":"handles: User with handle nobody123 not found"}"""))).GetUserInfoAsync("nobody123"); Assert.Equal(ApiStatus.NotFound, r.Status); }

    [Fact]
    public async Task Call_limit_is_retried_then_succeeds()
    {
        var h = new CannedHandler((HttpStatusCode.OK, """{"status":"FAILED","comment":"Call limit exceeded"}"""), (HttpStatusCode.OK, Info));
        Assert.True((await Client(h).GetUserInfoAsync("tourist")).IsOk); Assert.Equal(2, h.Requests.Count);
    }
    [Fact] public async Task Persistent_call_limit_is_unavailable() { var r = await Client(new((HttpStatusCode.OK, """{"status":"FAILED","comment":"Call limit exceeded"}"""))).GetUserInfoAsync("x"); Assert.Equal(ApiStatus.Unavailable, r.Status); }
    [Fact] public async Task Server_error_is_unavailable() { var r = await Client(new((HttpStatusCode.BadGateway, "bad"))).GetUserInfoAsync("x"); Assert.Equal(ApiStatus.Unavailable, r.Status); }

    [Fact]
    public async Task Submissions_skip_entries_without_verdict_or_contest()
    {
        var r = await Client(new((HttpStatusCode.OK, Status))).GetRecentSubmissionsAsync("x", 20);
        Assert.Equal([260000001L, 259999999L], r.Value!.Select(s => s.Id));
        Assert.Equal("COMPILATION_ERROR", r.Value![0].Verdict); Assert.Equal("A", r.Value![0].Index);
    }
}

public class GitHubClientTests
{
    private static GitHubClient Client(CannedHandler h) => new(new HttpClient(h) { BaseAddress = new("https://api.github.com/") }, new ConfigurationBuilder().Build());
    [Fact] public async Task Repo_is_parsed() { var r = await Client(new((HttpStatusCode.OK, """{"full_name":"octocat/Hello-World","private":false,"owner":{"login":"octocat","id":583231}}"""))).GetRepoAsync("octocat", "Hello-World"); Assert.Equal("octocat", r.Value!.OwnerLogin); Assert.False(r.Value.IsPrivate); Assert.Equal(583231, r.Value.OwnerId); }
    [Fact] public async Task Missing_repo_is_not_found() => Assert.Equal(ApiStatus.NotFound, (await Client(new((HttpStatusCode.NotFound, "{}"))).GetRepoAsync("a", "b")).Status);
    [Fact] public async Task Rate_limit_403_is_unavailable() => Assert.Equal(ApiStatus.Unavailable, (await Client(new((HttpStatusCode.Forbidden, "{}"))).GetRepoAsync("a", "b")).Status);
    [Fact] public async Task Empty_repository_contributors_204_is_an_empty_list() { var r = await Client(new((HttpStatusCode.NoContent, ""))).GetContributorsAsync("a", "b"); Assert.True(r.IsOk); Assert.Empty(r.Value!); }
}

public class CodeforcesLinkTests
{
    private static long Ts(DateTime d) => new DateTimeOffset(d).ToUnixTimeSeconds();
    private static (ExternalAccountService Svc, ICodeforcesClient Cf) Make(IssuerTestKit k)
    {
        var cf = Substitute.For<ICodeforcesClient>();
        cf.GetUserInfoAsync(default!, default).ReturnsForAnyArgs(ApiResult<CfUserInfo>.Ok(new CfUserInfo("Tourist", 3800, 4009, "legendary grandmaster", "tourist", 79)));
        return (new ExternalAccountService(k.Db, k.Clock, k.Audit, cf, Substitute.For<IGitHubClient>(), k.Recorder, k.Cfg), cf);
    }
    private static void Submissions(ICodeforcesClient cf, params CfSubmission[] subs) =>
        cf.GetRecentSubmissionsAsync(default!, default, default).ReturnsForAnyArgs(ApiResult<IReadOnlyList<CfSubmission>>.Ok(subs));

    [Fact]
    public async Task Matching_compile_error_links_the_account()
    {
        using var k = new IssuerTestKit(); var (svc, cf) = Make(k); var u = k.AddUser("u@x.test");
        var ch = await svc.BeginCodeforcesLinkAsync(u.Id, "tourist");
        Assert.True(ch.Succeeded); Assert.Equal("4A", ch.Value!.Code); Assert.Equal(k.Clock.UtcNow.AddMinutes(20), ch.Value.ExpiresAt);
        Submissions(cf, new CfSubmission(555, 4, "A", "COMPILATION_ERROR", Ts(k.Clock.UtcNow.AddMinutes(2))));
        k.Clock.UtcNow = k.Clock.UtcNow.AddMinutes(3);
        Assert.True((await svc.ConfirmCodeforcesLinkAsync(u.Id)).Succeeded);
        var link = await k.Db.ExternalAccountLinks.AsNoTracking().SingleAsync();
        Assert.Equal(LinkStatus.Linked, link.Status); Assert.Null(link.ChallengeCode); Assert.Equal("tourist", link.ExternalUserId);
        Assert.Equal(555, ExternalSnapshots.ParseCodeforces(link.SnapshotJson)!.ChallengeSubmissionId); Assert.Equal(3800, ExternalSnapshots.ParseCodeforces(link.SnapshotJson)!.Rating);
    }

    [Theory] [InlineData("OK", 4, "A")] [InlineData("COMPILATION_ERROR", 4, "B")] [InlineData("COMPILATION_ERROR", 5, "A")]
    public async Task Wrong_verdict_or_problem_is_rejected(string verdict, int contest, string index)
    {
        using var k = new IssuerTestKit(); var (svc, cf) = Make(k); var u = k.AddUser("u@x.test");
        await svc.BeginCodeforcesLinkAsync(u.Id, "tourist");
        Submissions(cf, new CfSubmission(1, contest, index, verdict, Ts(k.Clock.UtcNow.AddMinutes(1))));
        var r = await svc.ConfirmCodeforcesLinkAsync(u.Id);
        Assert.False(r.Succeeded); Assert.Contains("No compilation-error submission", r.Error);
        Assert.Equal(LinkStatus.PendingChallenge, (await k.Db.ExternalAccountLinks.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task Submission_older_than_the_window_is_rejected()
    {
        using var k = new IssuerTestKit(); var (svc, cf) = Make(k); var u = k.AddUser("u@x.test");
        await svc.BeginCodeforcesLinkAsync(u.Id, "tourist");
        Submissions(cf, new CfSubmission(1, 4, "A", "COMPILATION_ERROR", Ts(k.Clock.UtcNow.AddMinutes(-5))));
        Assert.False((await svc.ConfirmCodeforcesLinkAsync(u.Id)).Succeeded);
    }

    [Fact]
    public async Task Submission_already_used_by_another_link_is_rejected()
    {
        using var k = new IssuerTestKit(); var (svc, cf) = Make(k); var first = k.AddUser("a@x.test"); var second = k.AddUser("b@x.test");
        k.Db.ExternalAccountLinks.Add(new ExternalAccountLink { UserId = first.Id, Provider = ExternalProvider.Codeforces, ExternalUserId = "someoneelse", Handle = "SomeoneElse", Status = LinkStatus.Linked,
            SnapshotJson = ExternalSnapshots.Codeforces(new CfUserInfo("SomeoneElse", 1, 1, "x", "x", 0), k.Clock.UtcNow, 555) });
        await k.Db.SaveChangesAsync();
        await svc.BeginCodeforcesLinkAsync(second.Id, "tourist");
        Submissions(cf, new CfSubmission(555, 4, "A", "COMPILATION_ERROR", Ts(k.Clock.UtcNow.AddMinutes(1))));
        Assert.False((await svc.ConfirmCodeforcesLinkAsync(second.Id)).Succeeded);
    }

    [Fact]
    public async Task Confirm_after_window_plus_grace_is_expired()
    {
        using var k = new IssuerTestKit(); var (svc, cf) = Make(k); var u = k.AddUser("u@x.test");
        await svc.BeginCodeforcesLinkAsync(u.Id, "tourist");
        Submissions(cf, new CfSubmission(1, 4, "A", "COMPILATION_ERROR", Ts(k.Clock.UtcNow.AddMinutes(1))));
        k.Clock.UtcNow = k.Clock.UtcNow.AddMinutes(22).AddSeconds(1);
        Assert.Equal(ErrorCodes.TokenExpired, (await svc.ConfirmCodeforcesLinkAsync(u.Id)).ErrorCode);
    }

    [Fact]
    public async Task Handle_linked_to_another_user_is_refused()
    {
        using var k = new IssuerTestKit(); var (svc, _) = Make(k); var a = k.AddUser("a@x.test"); var b = k.AddUser("b@x.test");
        k.Db.ExternalAccountLinks.Add(new ExternalAccountLink { UserId = a.Id, Provider = ExternalProvider.Codeforces, ExternalUserId = "tourist", Handle = "Tourist", Status = LinkStatus.Linked });
        await k.Db.SaveChangesAsync();
        Assert.Equal(ErrorCodes.Conflict, (await svc.BeginCodeforcesLinkAsync(b.Id, "tourist")).ErrorCode);
    }

    [Fact]
    public async Task Unknown_handle_and_api_down_are_reported()
    {
        using var k = new IssuerTestKit(); var (svc, cf) = Make(k); var u = k.AddUser("u@x.test");
        cf.GetUserInfoAsync(default!, default).ReturnsForAnyArgs(ApiResult<CfUserInfo>.Of(ApiStatus.NotFound, "nf"));
        Assert.Equal(ErrorCodes.Validation, (await svc.BeginCodeforcesLinkAsync(u.Id, "nobody123")).ErrorCode);
        cf.GetUserInfoAsync(default!, default).ReturnsForAnyArgs(ApiResult<CfUserInfo>.Of(ApiStatus.Unavailable, "down"));
        Assert.Equal(ErrorCodes.ExternalUnavailable, (await svc.BeginCodeforcesLinkAsync(u.Id, "nobody123")).ErrorCode);
    }

    [Fact]
    public async Task Unlink_supersedes_attempts_by_source_key()
    {
        using var k = new IssuerTestKit(); var (svc, _) = Make(k); var u = k.AddUser("u@x.test"); var claim = k.AddClaim(u.Id);
        k.Db.ExternalAccountLinks.Add(new ExternalAccountLink { UserId = u.Id, Provider = ExternalProvider.Codeforces, ExternalUserId = "tourist", Handle = "Tourist", Status = LinkStatus.Linked });
        k.Db.VerificationAttempts.Add(new VerificationAttempt { ClaimId = claim.Id, Method = VerificationMethod.ExternalApi, Outcome = AttemptOutcome.Succeeded, SourceKey = "cf:tourist", VerifierDisplay = "x", StartedAt = k.Clock.UtcNow });
        await k.Db.SaveChangesAsync();
        Assert.True((await svc.UnlinkAsync(u.Id, ExternalProvider.Codeforces)).Succeeded);
        await k.Recorder.Received(1).SupersedeBySourceAsync("cf:tourist", AttemptOutcome.Expired, "account unlinked");
        Assert.Empty(await k.Db.ExternalAccountLinks.ToListAsync());
    }
}

public class ExternalApiStrategyTests
{
    private static VerificationContext Ctx(Guid owner, string type, VerificationInput input, string? data = null) => new(Guid.NewGuid(), owner, 1, type, "T", data, input);
    private static (ExternalApiStrategy S, IGitHubClient Gh, ICodeforcesClient Cf) Make(IssuerTestKit k)
    {
        var gh = Substitute.For<IGitHubClient>(); var cf = Substitute.For<ICodeforcesClient>();
        return (new ExternalApiStrategy(k.Db, k.Clock, cf, gh), gh, cf);
    }
    private static async Task<Guid> LinkGitHub(IssuerTestKit k, string email = "u@x.test")
    {
        var u = k.AddUser(email);
        k.Db.ExternalAccountLinks.Add(new ExternalAccountLink { UserId = u.Id, Provider = ExternalProvider.GitHub, ExternalUserId = "583231", Handle = "octocat", Status = LinkStatus.Linked });
        await k.Db.SaveChangesAsync(); return u.Id;
    }
    private static ApiResult<GhRepo> Repo(string owner = "octocat", bool priv = false) => ApiResult<GhRepo>.Ok(new GhRepo($"{owner}/Hello-World", priv, owner, owner == "octocat" ? 583231 : 1));

    [Fact]
    public async Task Owner_of_public_repo_succeeds_with_90_day_expiry()
    {
        using var k = new IssuerTestKit(); var (s, gh, _) = Make(k); var uid = await LinkGitHub(k);
        gh.GetRepoAsync("octocat", "Hello-World", default).ReturnsForAnyArgs(Repo());
        var r = await s.StartAsync(Ctx(uid, "project", new VerificationInput(RepoFullName: "octocat/Hello-World")), Guid.NewGuid());
        Assert.Equal(AttemptOutcome.Succeeded, r.Outcome); Assert.Equal(VerificationLevel.AccountApiVerified, r.Level);
        Assert.Equal("gh:583231:octocat/Hello-World", r.SourceKey); Assert.Equal(k.Clock.UtcNow.AddDays(90), r.ExpiresAt);
        Assert.Contains("owns or contributed to", r.ResultJson);
    }

    [Fact]
    public async Task Contributor_succeeds_stranger_fails()
    {
        using var k = new IssuerTestKit(); var (s, gh, _) = Make(k); var uid = await LinkGitHub(k);
        gh.GetRepoAsync("other", "Hello-World", default).ReturnsForAnyArgs(Repo("other"));
        gh.GetContributorsAsync("other", "Hello-World", default).ReturnsForAnyArgs(ApiResult<IReadOnlyList<GhContributor>>.Ok([new GhContributor("octocat", 583231)]));
        Assert.Equal(AttemptOutcome.Succeeded, (await s.StartAsync(Ctx(uid, "project", new VerificationInput(RepoFullName: "other/Hello-World")), Guid.NewGuid())).Outcome);
        gh.GetContributorsAsync("other", "Hello-World", default).ReturnsForAnyArgs(ApiResult<IReadOnlyList<GhContributor>>.Ok([new GhContributor("someone", 9)]));
        Assert.Equal(AttemptOutcome.Failed, (await s.StartAsync(Ctx(uid, "project", new VerificationInput(RepoFullName: "other/Hello-World")), Guid.NewGuid())).Outcome);
    }

    [Fact]
    public async Task Private_missing_and_rate_limited_repositories()
    {
        using var k = new IssuerTestKit(); var (s, gh, _) = Make(k); var uid = await LinkGitHub(k);
        var input = new VerificationInput(RepoFullName: "octocat/Hello-World");
        gh.GetRepoAsync("octocat", "Hello-World", default).ReturnsForAnyArgs(Repo(priv: true));
        Assert.Equal(AttemptOutcome.Failed, (await s.StartAsync(Ctx(uid, "project", input), Guid.NewGuid())).Outcome);
        gh.GetRepoAsync("octocat", "Hello-World", default).ReturnsForAnyArgs(ApiResult<GhRepo>.Of(ApiStatus.NotFound, "nf"));
        Assert.Equal(AttemptOutcome.Failed, (await s.StartAsync(Ctx(uid, "project", input), Guid.NewGuid())).Outcome);
        gh.GetRepoAsync("octocat", "Hello-World", default).ReturnsForAnyArgs(ApiResult<GhRepo>.Of(ApiStatus.Unavailable, "403"));
        Assert.Equal(AttemptOutcome.Error, (await s.StartAsync(Ctx(uid, "project", input), Guid.NewGuid())).Outcome);
    }

    [Fact]
    public async Task No_link_gives_connect_first_message()
    {
        using var k = new IssuerTestKit(); var (s, _, _) = Make(k); var u = k.AddUser("u@x.test");
        var r = await s.StartAsync(Ctx(u.Id, "project", new VerificationInput(RepoFullName: "a/b")), Guid.NewGuid());
        Assert.Equal(AttemptOutcome.Failed, r.Outcome); Assert.Equal("Connect your account first.", r.ErrorMessage);
        Assert.Equal("Connect your account first.", (await s.StartAsync(Ctx(u.Id, "competitive", new VerificationInput()), Guid.NewGuid())).ErrorMessage);
    }

    [Fact]
    public async Task Codeforces_success_and_handle_mismatch()
    {
        using var k = new IssuerTestKit(); var (s, _, cf) = Make(k); var u = k.AddUser("u@x.test");
        k.Db.ExternalAccountLinks.Add(new ExternalAccountLink { UserId = u.Id, Provider = ExternalProvider.Codeforces, ExternalUserId = "tourist", Handle = "Tourist", Status = LinkStatus.Linked });
        await k.Db.SaveChangesAsync();
        cf.GetUserInfoAsync(default!, default).ReturnsForAnyArgs(ApiResult<CfUserInfo>.Ok(new CfUserInfo("Tourist", 3800, 4009, "legendary grandmaster", "tourist", 79)));
        var ok = await s.StartAsync(Ctx(u.Id, "competitive", new VerificationInput(), """{"handle":"tourist"}"""), Guid.NewGuid());
        Assert.Equal(AttemptOutcome.Succeeded, ok.Outcome); Assert.Equal("cf:tourist", ok.SourceKey); Assert.Contains("3800", ok.ResultJson);
        var bad = await s.StartAsync(Ctx(u.Id, "competitive", new VerificationInput(), """{"handle":"someone"}"""), Guid.NewGuid());
        Assert.Equal(AttemptOutcome.Failed, bad.Outcome);
    }
}

public class ExternalRefreshRunnerTests
{
    private static (ExternalRefreshRunner R, ICodeforcesClient Cf, IGitHubClient Gh) Make(IssuerTestKit k)
    {
        var cf = Substitute.For<ICodeforcesClient>(); var gh = Substitute.For<IGitHubClient>();
        return (new ExternalRefreshRunner(k.Db, k.Clock, cf, gh, k.Recorder, k.Notify), cf, gh);
    }

    private static async Task<Guid> Arrange(IssuerTestKit k, int rating)
    {
        var u = k.AddUser("u@x.test"); var claim = k.AddClaim(u.Id);
        k.Db.ExternalAccountLinks.Add(new ExternalAccountLink
        {
            UserId = u.Id, Provider = ExternalProvider.Codeforces, ExternalUserId = "tourist", Handle = "Tourist", Status = LinkStatus.Linked,
            SnapshotJson = ExternalSnapshots.Codeforces(new CfUserInfo("Tourist", rating, rating, "master", "master", 0), k.Clock.UtcNow.AddDays(-1), 555)
        });
        k.Db.VerificationAttempts.Add(new VerificationAttempt { ClaimId = claim.Id, Method = VerificationMethod.ExternalApi, Outcome = AttemptOutcome.Succeeded, SourceKey = "cf:tourist",
            VerifierDisplay = "x", StartedAt = k.Clock.UtcNow.AddDays(-1), ExpiresAt = k.Clock.UtcNow.AddDays(80) });
        await k.Db.SaveChangesAsync(); return claim.Id;
    }
    private static CfUserInfo Info(int rating) => new("Tourist", rating, rating, "master", "master", 0);

    [Fact]
    public async Task Unchanged_rating_adds_no_attempt_but_updates_sync_time()
    {
        using var k = new IssuerTestKit(); var (r, cf, _) = Make(k); await Arrange(k, 2000);
        cf.GetUserInfoAsync(default!, default).ReturnsForAnyArgs(ApiResult<CfUserInfo>.Ok(Info(2000)));
        Assert.Equal(1, await r.RunBatchAsync(CancellationToken.None));
        await k.Recorder.DidNotReceiveWithAnyArgs().AppendAsync(default!);
        var link = await k.Db.ExternalAccountLinks.AsNoTracking().SingleAsync();
        Assert.Equal(k.Clock.UtcNow, link.LastSyncAt); Assert.Equal(555, ExternalSnapshots.ParseCodeforces(link.SnapshotJson)!.ChallengeSubmissionId);
    }

    [Fact]
    public async Task Changed_rating_appends_one_same_source_attempt()
    {
        using var k = new IssuerTestKit(); var (r, cf, _) = Make(k); var claimId = await Arrange(k, 2000);
        cf.GetUserInfoAsync(default!, default).ReturnsForAnyArgs(ApiResult<CfUserInfo>.Ok(Info(2100)));
        await r.RunBatchAsync(CancellationToken.None);
        await k.Recorder.Received(1).AppendAsync(Arg.Is<AppendAttemptRequest>(a => a.ClaimId == claimId && a.SourceKey == "cf:tourist" && a.Outcome == AttemptOutcome.Succeeded
            && a.Method == VerificationMethod.ExternalApi && a.Level == VerificationLevel.AccountApiVerified && a.ExpiresAt == k.Clock.UtcNow.AddDays(90)));
    }

    [Fact]
    public async Task Vanished_handle_sets_error_and_notifies_without_touching_history()
    {
        using var k = new IssuerTestKit(); var (r, cf, _) = Make(k); await Arrange(k, 2000);
        cf.GetUserInfoAsync(default!, default).ReturnsForAnyArgs(ApiResult<CfUserInfo>.Of(ApiStatus.NotFound, "gone"));
        await r.RunBatchAsync(CancellationToken.None);
        var link = await k.Db.ExternalAccountLinks.AsNoTracking().SingleAsync();
        Assert.Equal(LinkStatus.Error, link.Status); Assert.False(string.IsNullOrEmpty(link.LastSyncError));
        await k.Notify.Received(1).NotifyAsync(Arg.Is<NotificationRequest>(n => n.Type == NotificationType.ExternalSyncChange));
        await k.Recorder.DidNotReceiveWithAnyArgs().AppendAsync(default!);
        Assert.Equal(1, await k.Db.VerificationAttempts.CountAsync());
    }

    [Fact]
    public async Task Api_outage_records_error_text_and_keeps_the_link()
    {
        using var k = new IssuerTestKit(); var (r, cf, _) = Make(k); await Arrange(k, 2000);
        cf.GetUserInfoAsync(default!, default).ReturnsForAnyArgs(ApiResult<CfUserInfo>.Of(ApiStatus.Unavailable, "Codeforces is not reachable."));
        await r.RunBatchAsync(CancellationToken.None);
        var link = await k.Db.ExternalAccountLinks.AsNoTracking().SingleAsync();
        Assert.Equal(LinkStatus.Linked, link.Status); Assert.Equal("Codeforces is not reachable.", link.LastSyncError);
    }

    [Fact]
    public async Task One_failing_account_does_not_abort_the_batch()
    {
        using var k = new IssuerTestKit(); var (r, cf, _) = Make(k); await Arrange(k, 2000);
        var other = k.AddUser("o@x.test");
        k.Db.ExternalAccountLinks.Add(new ExternalAccountLink { UserId = other.Id, Provider = ExternalProvider.Codeforces, ExternalUserId = "other", Handle = "Other", Status = LinkStatus.Linked });
        await k.Db.SaveChangesAsync();
        cf.GetUserInfoAsync("Tourist", default).ReturnsForAnyArgs<Task<ApiResult<CfUserInfo>>>(_ => throw new InvalidOperationException("boom"));
        var n = await r.RunBatchAsync(CancellationToken.None);
        Assert.Equal(0, n);                                                                           // both threw, batch still completed
        Assert.All(await k.Db.ExternalAccountLinks.AsNoTracking().ToListAsync(), l => Assert.Equal("boom", l.LastSyncError));
    }
}
