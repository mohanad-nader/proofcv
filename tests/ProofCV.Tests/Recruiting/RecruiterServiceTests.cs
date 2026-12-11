using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Recruiting;
using ProofCV.Domain.Constants;
using ProofCV.Tests.Profiles;
using Xunit;

namespace ProofCV.Tests.Recruiting;

public class RecruiterServiceTests
{
    [Fact]
    public async Task Notes_are_isolated_between_recruiters()
    {
        using var env = new ProfilesTestEnv(); var svc = new RecruiterService(env.Db, env.Clock);
        var cand = env.AddUser("Cand"); env.AddProfile(cand, slug: "cand-one");
        var r1 = env.AddUser("R1"); var r2 = env.AddUser("R2");
        await svc.SaveAsync(r1.Id, cand.Id, "Top"); await svc.SaveAsync(r2.Id, cand.Id, null);
        var mine = (await svc.ListSavedAsync(r1.Id)).Single();
        await svc.UpdateAsync(r1.Id, mine.Id, "Top", "secret note");

        Assert.Equal("secret note", (await svc.ListSavedAsync(r1.Id)).Single().Note);
        Assert.Null((await svc.ListSavedAsync(r2.Id)).Single().Note);
        Assert.Equal(ErrorCodes.NotFound, (await svc.UpdateAsync(r2.Id, mine.Id, "x", "hijack")).ErrorCode);       // cannot touch another recruiter's row
        Assert.Equal(ErrorCodes.NotFound, (await svc.RemoveAsync(r2.Id, mine.Id)).ErrorCode);
        Assert.Equal("secret note", (await svc.ListSavedAsync(r1.Id)).Single().Note);
    }

    [Fact]
    public async Task Saving_twice_is_idempotent()
    {
        using var env = new ProfilesTestEnv(); var svc = new RecruiterService(env.Db, env.Clock);
        var cand = env.AddUser(); env.AddProfile(cand); var r = env.AddUser();
        Assert.True((await svc.SaveAsync(r.Id, cand.Id, "A")).Succeeded);
        Assert.True((await svc.SaveAsync(r.Id, cand.Id, "B")).Succeeded);
        Assert.Equal(1, await env.Db.SavedCandidates.CountAsync());
        Assert.Equal("B", (await svc.ListSavedAsync(r.Id)).Single().ShortlistName);
    }

    [Fact]
    public async Task Private_candidates_cannot_be_saved()
    {
        using var env = new ProfilesTestEnv(); var svc = new RecruiterService(env.Db, env.Clock);
        var cand = env.AddUser(); env.AddProfile(cand, isPublic: false);
        Assert.Equal(ErrorCodes.NotFound, (await svc.SaveAsync(env.AddUser().Id, cand.Id, null)).ErrorCode);
    }

    [Fact]
    public async Task Company_profile_validation()
    {
        using var env = new ProfilesTestEnv(); var svc = new RecruiterProfileService(env.Db); var u = env.AddUser();
        Assert.False((await svc.SaveAsync(u.Id, new("A", null, null, null))).Succeeded);
        Assert.False((await svc.SaveAsync(u.Id, new("Acme", "javascript:alert(1)", null, null))).Succeeded);
        Assert.True((await svc.SaveAsync(u.Id, new("Acme", "https://acme.example", "HR", null))).Succeeded);
        Assert.True((await svc.SaveAsync(u.Id, new("Acme 2", null, null, null))).Succeeded);               // update path
        Assert.Equal("Acme 2", (await svc.GetAsync(u.Id))!.CompanyName);
    }

    [Fact]
    public async Task Dashboard_counts()
    {
        using var env = new ProfilesTestEnv(); var svc = new RecruiterService(env.Db, env.Clock);
        var r = env.AddUser(); var c = env.AddUser(); env.AddProfile(c);
        await svc.SaveAsync(r.Id, c.Id, null);
        var d = await svc.GetDashboardAsync(r.Id);
        Assert.Equal(1, d.Saved); Assert.False(d.HasCompany); Assert.Equal(0, d.Pending);
    }
}
