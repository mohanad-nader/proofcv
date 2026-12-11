using Microsoft.Extensions.DependencyInjection;
using ProofCV.Application.Verification;

namespace ProofCV.Tests.Claims;

public class RecorderTests
{
    private static AppendAttemptRequest Success(Guid claim, string key = "link:1", VerificationLevel lvl = VerificationLevel.LinkChecked, VerificationMethod m = VerificationMethod.LinkCheck, DateTime? exp = null) =>
        new(claim, m, AttemptOutcome.Succeeded, lvl, key, "Test verifier", null, exp);

    [Fact]
    public async Task Append_Success_VerifiesClaim_WritesAudit_Notifies()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim();
        using var s = h.Scope(); var rec = ClaimsHarness.Get<IVerificationRecorder>(s);
        await rec.AppendAsync(Success(claim));
        var db = ClaimsHarness.Get<AppDbContext>(s);
        var c = await db.Claims.AsNoTracking().SingleAsync(x => x.Id == claim);
        Assert.Equal(ClaimStatus.Verified, c.Status); Assert.Equal(VerificationLevel.LinkChecked, c.CurrentLevel);
        Assert.Single(await db.AuditLogEntries.Where(a => a.Action == AuditActions.ClaimStatusChanged).ToListAsync());
        Assert.Single(await db.Notifications.Where(n => n.Type == NotificationType.VerificationResult).ToListAsync());
        Assert.Contains(h.Email.Sent, m => m.TemplateKey == "verification-result");
    }

    [Fact]
    public async Task Recompute_Twice_WritesNoSecondAudit()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim();
        using var s = h.Scope(); var rec = ClaimsHarness.Get<IVerificationRecorder>(s);
        await rec.AppendAsync(Success(claim)); await rec.RecomputeAsync(claim); await rec.RecomputeAsync(claim);
        Assert.Equal(1, await ClaimsHarness.Get<AppDbContext>(s).AuditLogEntries.CountAsync(a => a.Action == AuditActions.ClaimStatusChanged));
    }

    [Fact]
    public async Task Complete_OnlyOnce()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim();
        using var s = h.Scope(); var rec = ClaimsHarness.Get<IVerificationRecorder>(s);
        var id = await rec.AppendAsync(new AppendAttemptRequest(claim, VerificationMethod.Referee, AttemptOutcome.Pending, null, "referee:a", "Referee: A"));
        Assert.Equal(ClaimStatus.Pending, (await ClaimsHarness.Get<AppDbContext>(s).Claims.AsNoTracking().SingleAsync()).Status);
        await rec.CompleteAsync(id, new CompleteAttemptRequest(AttemptOutcome.Succeeded, VerificationLevel.RefereeConfirmed));
        await Assert.ThrowsAsync<InvalidOperationException>(() => rec.CompleteAsync(id, new CompleteAttemptRequest(AttemptOutcome.Failed, null)));
        Assert.Equal(ClaimStatus.Verified, (await ClaimsHarness.Get<AppDbContext>(s).Claims.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task SupersedeBySource_RevokesEveryClaimUsingThatSource_AndIsIdempotent()
    {
        using var h = new ClaimsHarness(); var c1 = await h.NewClaim(); var c2 = await h.NewClaim(title: "Second");
        using var s = h.Scope(); var rec = ClaimsHarness.Get<IVerificationRecorder>(s);
        await rec.AppendAsync(Success(c1, "cert:9", VerificationLevel.IssuerVerified, VerificationMethod.IssuerRecord));
        await rec.AppendAsync(Success(c2, "cert:9", VerificationLevel.IssuerVerified, VerificationMethod.IssuerRecord));
        await rec.SupersedeBySourceAsync("cert:9", AttemptOutcome.Revoked, "certificate revoked");
        await rec.SupersedeBySourceAsync("cert:9", AttemptOutcome.Revoked, "again");
        var db = ClaimsHarness.Get<AppDbContext>(s);
        Assert.All(await db.Claims.AsNoTracking().ToListAsync(), c => Assert.Equal(ClaimStatus.Revoked, c.Status));
        Assert.Equal(2, await db.VerificationAttempts.CountAsync(a => a.SupersedesAttemptId != null));
    }

    [Fact]
    public async Task InvalidateByAdmin_RevokesAll_ThenFreshSuccessRestores()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim();
        using var s = h.Scope(); var rec = ClaimsHarness.Get<IVerificationRecorder>(s); var admin = Guid.NewGuid();
        await rec.AppendAsync(Success(claim, "link:1")); await rec.AppendAsync(Success(claim, "email:1", VerificationLevel.EmailVerified, VerificationMethod.Email));
        await rec.InvalidateByAdminAsync(admin, claim, "fraud suspected");
        var db = ClaimsHarness.Get<AppDbContext>(s);
        Assert.Equal(ClaimStatus.Revoked, (await db.Claims.AsNoTracking().SingleAsync()).Status);
        Assert.Contains(await db.AuditLogEntries.ToListAsync(), a => a.Action == AuditActions.ClaimInvalidatedAdmin && a.ActorUserId == admin);
        await rec.AppendAsync(Success(claim, "link:2"));
        Assert.Equal(ClaimStatus.Verified, (await db.Claims.AsNoTracking().SingleAsync()).Status);
    }

    [Fact]
    public async Task ExpiredSuccess_BecomesExpiredOnRecompute()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim();
        using var s = h.Scope(); var rec = ClaimsHarness.Get<IVerificationRecorder>(s);
        await rec.AppendAsync(Success(claim, exp: h.Db.Clock.UtcNow.AddDays(1)));
        h.Db.Clock.Advance(TimeSpan.FromDays(2));
        await rec.RecomputeAsync(claim);
        Assert.Equal(ClaimStatus.Expired, (await ClaimsHarness.Get<AppDbContext>(s).Claims.AsNoTracking().SingleAsync()).Status);
    }
}
