using ProofCV.Application.Abstractions;
using ProofCV.Application.Recruiting;
using ProofCV.Domain.Entities.Claims;
using ProofCV.Domain.Enums;
using ProofCV.Tests.Profiles;
using Xunit;

namespace ProofCV.Tests.Recruiting;

public class CandidateSearchTests
{
    private static CandidateSearchFilter F(string? keyword = null, string[]? skills = null, VerificationLevel? min = null, int? score = null, string? type = null,
        string? loc = null, int page = 1, int size = 12) => new(keyword, skills, min, score, type, loc, page, size);

    [Fact]
    public async Task Skill_filter_matches_only_verified_public_non_archived_claims()
    {
        using var env = new ProfilesTestEnv(); var svc = new CandidateSearchService(env.Db);
        var good = env.AddUser("Good"); env.AddProfile(good, slug: "good-one"); env.AddClaim(good, "skill", true, false, ClaimStatus.Verified, VerificationLevel.RefereeConfirmed, "C#");
        var priv = env.AddUser("Private"); env.AddProfile(priv, slug: "priv-one"); env.AddClaim(priv, "skill", false, false, ClaimStatus.Verified, VerificationLevel.RefereeConfirmed, "C#");
        var arch = env.AddUser("Archived"); env.AddProfile(arch, slug: "arch-one"); env.AddClaim(arch, "skill", true, true, ClaimStatus.Verified, VerificationLevel.RefereeConfirmed, "C#");
        var self = env.AddUser("Self"); env.AddProfile(self, slug: "self-one"); env.AddClaim(self, "skill", true, false, ClaimStatus.SelfClaimed, VerificationLevel.SelfClaimed, "C#");
        var hidden = env.AddUser("Hidden"); env.AddProfile(hidden, isPublic: false, slug: "hid-one"); env.AddClaim(hidden, "skill", true, false, ClaimStatus.Verified, VerificationLevel.RefereeConfirmed, "C#");

        var r = await svc.SearchAsync(Guid.NewGuid(), F(skills: ["c#"]));
        Assert.Equal(["good-one"], r.Items.Select(c => c.Slug));
        Assert.Equal(1, r.Items[0].VerifiedCountByLevel[VerificationLevel.RefereeConfirmed]);
    }

    [Fact]
    public async Task MinLevel_applies_to_the_skill_claim()
    {
        using var env = new ProfilesTestEnv(); var svc = new CandidateSearchService(env.Db);
        var u = env.AddUser(); env.AddProfile(u, slug: "lvl-one"); env.AddClaim(u, "skill", true, false, ClaimStatus.Verified, VerificationLevel.LinkChecked, "Go");
        Assert.Empty((await svc.SearchAsync(Guid.NewGuid(), F(skills: ["go"], min: VerificationLevel.RefereeConfirmed))).Items);
        Assert.Single((await svc.SearchAsync(Guid.NewGuid(), F(skills: ["go"], min: VerificationLevel.LinkChecked))).Items);
    }

    [Fact]
    public async Task Min_trust_score_uses_snapshots_and_respects_ShowTrustScore()
    {
        using var env = new ProfilesTestEnv(); var svc = new CandidateSearchService(env.Db);
        var hi = env.AddUser("Hi"); env.AddProfile(hi, slug: "hi-one"); var lo = env.AddUser("Lo"); env.AddProfile(lo, slug: "lo-one");
        var hid = env.AddUser("Hid"); var hp = env.AddProfile(hid, slug: "hid-two"); hp.ShowTrustScore = false;
        foreach (var (u, s) in new[] { (hi, 80), (lo, 10), (hid, 90) }) env.Db.TrustScoreSnapshots.Add(new TrustScoreSnapshot { UserId = u.Id, Score = s, Band = "b", FormulaVersion = 1, ComputedAt = env.Clock.UtcNow });
        env.Db.SaveChanges();

        var r = await svc.SearchAsync(Guid.NewGuid(), F(score: 50));
        Assert.Equal(["hi-one"], r.Items.Select(c => c.Slug));
        var all = await svc.SearchAsync(Guid.NewGuid(), F());
        Assert.Equal("hi-one", all.Items[0].Slug);                                 // highest visible score first
        Assert.Equal("Not shown", all.Items.First(c => c.Slug == "hid-two").TrustBand);
    }

    [Fact]
    public async Task Paging_bounds_are_clamped()
    {
        using var env = new ProfilesTestEnv(); var svc = new CandidateSearchService(env.Db);
        for (var i = 0; i < 3; i++) env.AddProfile(env.AddUser());
        var r = await svc.SearchAsync(Guid.NewGuid(), F(page: 0, size: 1000));
        Assert.Equal(1, r.Page); Assert.Equal(50, r.PageSize); Assert.Equal(3, r.TotalCount);
        var p2 = await svc.SearchAsync(Guid.NewGuid(), F(page: 2, size: 2));
        Assert.Single(p2.Items);
    }

    [Theory]
    [InlineData("%")] [InlineData("_")] [InlineData("100%")] [InlineData("\\")]
    public async Task Like_wildcards_in_keyword_are_matched_literally(string keyword)
    {
        using var env = new ProfilesTestEnv(); var svc = new CandidateSearchService(env.Db);
        env.AddProfile(env.AddUser("Plain"), headline: "abc developer", slug: "plain-one");
        env.AddProfile(env.AddUser("Percent"), headline: "grew sales 100% and a_b with c\\d", slug: "pct-one");
        var r = await svc.SearchAsync(Guid.NewGuid(), F(keyword: keyword));
        Assert.Equal(["pct-one"], r.Items.Select(c => c.Slug));
    }

    [Fact]
    public async Task Claim_type_and_location_filters()
    {
        using var env = new ProfilesTestEnv(); var svc = new CandidateSearchService(env.Db);
        var a = env.AddUser(); var pa = env.AddProfile(a, slug: "a-one"); pa.Location = "Cairo"; env.Db.SaveChanges();
        env.AddClaim(a, "education", true, false, ClaimStatus.Verified, VerificationLevel.EmailVerified);
        env.AddProfile(env.AddUser(), slug: "b-one");
        Assert.Equal(["a-one"], (await svc.SearchAsync(Guid.NewGuid(), F(type: "education"))).Items.Select(c => c.Slug));
        Assert.Equal(["a-one"], (await svc.SearchAsync(Guid.NewGuid(), F(loc: "cai"))).Items.Select(c => c.Slug));
    }
}
