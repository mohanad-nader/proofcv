using Microsoft.Extensions.Configuration;
using NSubstitute;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;
using ProofCV.Domain.Enums;
using Xunit;

namespace ProofCV.Tests.Profiles;

public class PublicProfileQueryTests
{
    private static (PublicProfileQuery Query, ITrustScoreService Trust, IClaimPublicQuery Claims) Create(ProfilesTestEnv env, params PublicClaimView[] claims)
    {
        var claimQuery = Substitute.For<IClaimPublicQuery>();
        claimQuery.GetPublicClaimsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(claims);
        var trust = Substitute.For<ITrustScoreService>();
        trust.GetAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new TrustScoreResult(60, "Good verified evidence", 1, env.Clock.UtcNow, [], "x"));
        var accounts = Substitute.For<IExternalAccountService>();
        accounts.ListAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>()).Returns(new List<ExternalAccountView>
        {
            new(ExternalProvider.GitHub, "pub", "https://github.com/pub", LinkStatus.Linked, null, null, true),
            new(ExternalProvider.Codeforces, "priv", "https://codeforces.com/profile/priv", LinkStatus.Linked, null, null, false)
        });
        var cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["App:PublicBaseUrl"] = "https://pcv.test/" }).Build();
        var builder = new PublicProfileViewBuilder(claimQuery, trust, accounts, env.Clock, cfg);
        return (new PublicProfileQuery(env.Db, builder), trust, claimQuery);
    }

    [Fact]
    public async Task Private_missing_and_suspended_return_null()
    {
        using var env = new ProfilesTestEnv();
        env.AddProfile(env.AddUser(), isPublic: false, slug: "private-one");
        env.AddProfile(env.AddUser(status: AccountStatus.Suspended), isPublic: true, slug: "suspended-one");
        var (q, _, _) = Create(env);
        Assert.Null(await q.GetBySlugAsync("private-one"));
        Assert.Null(await q.GetBySlugAsync("suspended-one"));
        Assert.Null(await q.GetBySlugAsync("missing-one"));
    }

    [Fact]
    public async Task Public_profile_builds_url_and_filters_accounts()
    {
        using var env = new ProfilesTestEnv(); env.AddProfile(env.AddUser("Sara"), slug: "sara-one");
        var (q, _, _) = Create(env);
        var v = await q.GetBySlugAsync("SARA-ONE");
        Assert.NotNull(v);
        Assert.Equal("https://pcv.test/p/sara-one", v!.ProfileUrl);
        Assert.Single(v.Accounts);
        Assert.Equal(env.Clock.UtcNow, v.AsOf);
    }

    [Fact]
    public async Task ShowTrustScore_false_hides_score_and_skips_the_call()
    {
        using var env = new ProfilesTestEnv(); var p = env.AddProfile(env.AddUser(), slug: "no-score"); p.ShowTrustScore = false; env.Db.SaveChanges();
        var (q, trust, _) = Create(env);
        Assert.Null((await q.GetBySlugAsync("no-score"))!.TrustScore);
        await trust.DidNotReceiveWithAnyArgs().GetAsync(default, default);
    }

    [Fact]
    public async Task ShowPublicEmail_false_hides_email_and_true_shows_it()
    {
        using var env = new ProfilesTestEnv(); var p = env.AddProfile(env.AddUser(), slug: "mail-one"); p.PublicEmail = "me@example.com"; env.Db.SaveChanges();
        var (q, _, _) = Create(env);
        Assert.Null((await q.GetBySlugAsync("mail-one"))!.PublicEmail);
        p.ShowPublicEmail = true; env.Db.SaveChanges();
        Assert.Equal("me@example.com", (await q.GetBySlugAsync("mail-one"))!.PublicEmail);
    }

    [Fact]
    public async Task Account_email_never_appears_in_the_view()
    {
        using var env = new ProfilesTestEnv(); var u = env.AddUser(); env.AddProfile(u, slug: "leak-check");
        var (q, _, _) = Create(env);
        var json = System.Text.Json.JsonSerializer.Serialize(await q.GetBySlugAsync("leak-check"));
        Assert.DoesNotContain(u.Email!, json);
    }

    [Fact]
    public async Task Only_what_the_claim_query_returns_is_shown()
    {
        using var env = new ProfilesTestEnv(); env.AddProfile(env.AddUser(), slug: "claims-one");
        var visible = Claim("Public claim", ClaimStatus.Verified);
        var (q, _, claims) = Create(env, visible);
        var v = await q.GetBySlugAsync("claims-one");
        Assert.Single(v!.Claims); Assert.Equal("Public claim", v.Claims[0].Title);
        await claims.Received(1).GetPublicClaimsAsync(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public void Revoked_claim_gets_a_revoked_banner_with_date_and_expired_gets_amber()
    {
        var at = new DateTime(2026, 5, 3, 0, 0, 0, DateTimeKind.Utc);
        var revoked = Claim("R", ClaimStatus.Revoked) with { History = [new PublicAttemptView(VerificationMethod.IssuerRecord, AttemptOutcome.Revoked, VerificationLevel.IssuerVerified, at, "Org", "Revoked.")] };
        var b = ClaimBanner.For(revoked)!;
        Assert.Equal("revoked", b.Kind); Assert.Equal("Revoked on 3 May 2026", b.Text);
        Assert.Equal("expired", ClaimBanner.For(Claim("E", ClaimStatus.Expired))!.Kind);
        Assert.Null(ClaimBanner.For(Claim("V", ClaimStatus.Verified)));
    }

    internal static PublicClaimView Claim(string title, ClaimStatus status) => new(Guid.NewGuid(), "training", "Training", title, null, null, null, null, false,
        status, VerificationLevel.LinkChecked, null, null, [], [], [], "limit", null);
}
