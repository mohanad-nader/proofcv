using Microsoft.EntityFrameworkCore;
using NSubstitute;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;
using ProofCV.Domain.Constants;
using Xunit;

namespace ProofCV.Tests.Profiles;

public class ProfileServiceTests
{
    private static ProfileService Create(ProfilesTestEnv env) => new(env.Db, env.Clock, Substitute.For<IAuditLogger>(), Substitute.For<INotificationService>());

    [Fact]
    public async Task Ensure_is_idempotent()
    {
        using var env = new ProfilesTestEnv(); var u = env.AddUser(); var svc = Create(env);
        await svc.EnsureProfileAsync(u.Id, "Test User"); await svc.EnsureProfileAsync(u.Id, "Test User");
        Assert.Equal(1, await env.Db.Profiles.CountAsync(p => p.UserId == u.Id));
    }

    [Fact]
    public async Task Ensure_gives_unique_slugs_for_the_same_name()
    {
        using var env = new ProfilesTestEnv(); var svc = Create(env);
        for (var i = 0; i < 30; i++) await svc.EnsureProfileAsync(env.AddUser("Same Name").Id, "Same Name");
        var slugs = await env.Db.Profiles.Select(p => p.Slug).ToListAsync();
        Assert.Equal(30, slugs.Distinct().Count());
        Assert.All(slugs, s => Assert.True(SlugRules.IsValid(s)));
    }

    [Fact]
    public async Task Publishing_requires_a_headline()
    {
        using var env = new ProfilesTestEnv(); var u = env.AddUser(); env.AddProfile(u, isPublic: false, headline: null); var svc = Create(env);
        var r = await svc.SetPublicAsync(u.Id, true);
        Assert.False(r.Succeeded); Assert.Equal(ErrorCodes.Validation, r.ErrorCode);
    }

    [Fact]
    public async Task Turning_public_off_is_always_allowed()
    {
        using var env = new ProfilesTestEnv(); var u = env.AddUser(); env.AddProfile(u, true, headline: null); var svc = Create(env);
        Assert.True((await svc.SetPublicAsync(u.Id, false)).Succeeded);
    }

    [Fact]
    public async Task ChangeSlug_enforces_cooldown_and_uniqueness()
    {
        using var env = new ProfilesTestEnv(); var a = env.AddUser(); var b = env.AddUser();
        env.AddProfile(a, slug: "alpha-one"); env.AddProfile(b, slug: "beta-one"); var svc = Create(env);

        Assert.Equal(ErrorCodes.Conflict, (await svc.ChangeSlugAsync(a.Id, "beta-one")).ErrorCode);
        Assert.True((await svc.ChangeSlugAsync(a.Id, "alpha-two")).Succeeded);
        env.Clock.UtcNow = env.Clock.UtcNow.AddDays(89);
        Assert.False((await svc.ChangeSlugAsync(a.Id, "alpha-three")).Succeeded);
        env.Clock.UtcNow = env.Clock.UtcNow.AddDays(1);
        Assert.True((await svc.ChangeSlugAsync(a.Id, "alpha-three")).Succeeded);
        Assert.False((await svc.ChangeSlugAsync(b.Id, "admin")).Succeeded);
    }

    [Fact]
    public async Task ForceHide_makes_profile_private()
    {
        using var env = new ProfilesTestEnv(); var u = env.AddUser(); env.AddProfile(u, true); var svc = Create(env);
        Assert.True((await svc.ForceHideAsync(Guid.NewGuid(), u.Id, "policy breach")).Succeeded);
        Assert.False((await env.Db.Profiles.AsNoTracking().FirstAsync(p => p.UserId == u.Id)).IsPublic);
    }
}
