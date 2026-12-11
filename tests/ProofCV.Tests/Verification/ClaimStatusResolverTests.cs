using ProofCV.Application.Verification;

namespace ProofCV.Tests.Verification;

// One test per row of the 4.4 / 8.4 table (19 rows) plus the two extra rules from 4.12
public class ClaimStatusResolverTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc);
    private static int _t;
    private static DateTime Tick() => Now.AddMinutes(-1000 + _t++);

    private static AttemptRow S(VerificationLevel lvl, string key, DateTime? exp = null, VerificationMethod? m = null, DateTime? at = null) =>
        new(Guid.NewGuid(), m ?? MethodFor(lvl), AttemptOutcome.Succeeded, lvl, key, at ?? Tick(), at ?? Tick(), exp, null);
    private static AttemptRow P(string key = "p") => new(Guid.NewGuid(), VerificationMethod.Referee, AttemptOutcome.Pending, null, key, Tick(), null, null, null);
    private static AttemptRow F(DateTime? at = null) => new(Guid.NewGuid(), VerificationMethod.LinkCheck, AttemptOutcome.Failed, null, "f", at ?? Tick(), at ?? Tick(), null, null);
    private static AttemptRow R(AttemptRow target) => new(Guid.NewGuid(), target.Method, AttemptOutcome.Revoked, target.Level, target.SourceKey, Tick(), Tick(), null, target.Id);
    private static AttemptRow E(AttemptRow target) => new(Guid.NewGuid(), target.Method, AttemptOutcome.Expired, target.Level, target.SourceKey, Tick(), Tick(), null, target.Id);
    private static VerificationMethod MethodFor(VerificationLevel l) => l switch
    {
        VerificationLevel.LinkChecked => VerificationMethod.LinkCheck, VerificationLevel.EmailVerified => VerificationMethod.Email, VerificationLevel.RefereeConfirmed => VerificationMethod.Referee,
        VerificationLevel.AccountApiVerified => VerificationMethod.ExternalApi, VerificationLevel.IssuerVerified => VerificationMethod.IssuerRecord, _ => VerificationMethod.None
    };
    private static Resolution Go(params AttemptRow[] a) => ClaimStatusResolver.Resolve(a, Now);

    [Fact] public void R01_None_IsSelfClaimed() { var r = Go(); Assert.Equal(ClaimStatus.SelfClaimed, r.Status); Assert.Equal(VerificationLevel.SelfClaimed, r.Level); }
    [Fact] public void R02_LinkSuccess_Verified() { var a = S(VerificationLevel.LinkChecked, "l1"); var r = Go(a); Assert.Equal(ClaimStatus.Verified, r.Status); Assert.Equal(VerificationLevel.LinkChecked, r.Level); Assert.Equal(a.CompletedAt, r.VerifiedAt); }
    [Fact] public void R03_RefereeBeatsLink() { var r = Go(S(VerificationLevel.LinkChecked, "l1"), S(VerificationLevel.RefereeConfirmed, "r1")); Assert.Equal(VerificationLevel.RefereeConfirmed, r.Level); }
    [Fact]
    public void R04_NewerSameSourceReplacesOlder()
    {
        var old = S(VerificationLevel.AccountApiVerified, "cf:x", at: Now.AddDays(-2)); var newer = S(VerificationLevel.AccountApiVerified, "cf:x", at: Now.AddDays(-1));
        var r = Go(old, newer); Assert.Equal(ClaimStatus.Verified, r.Status); Assert.Equal("cf:x", r.WinningSourceKey); Assert.Equal(newer.CompletedAt, r.VerifiedAt);
    }
    [Fact] public void R05_ExpiredSuccess_IsExpired() => Assert.Equal(ClaimStatus.Expired, Go(S(VerificationLevel.EmailVerified, "e1", Now.AddDays(-1))).Status);
    [Fact] public void R06_FutureExpiry_Verified_WithDate() { var d = Now.AddDays(10); var r = Go(S(VerificationLevel.EmailVerified, "e1", d)); Assert.Equal(ClaimStatus.Verified, r.Status); Assert.Equal(d, r.ExpiresAt); }
    [Fact] public void R07_PendingOnly() => Assert.Equal(ClaimStatus.Pending, Go(P()).Status);
    [Fact] public void R08_PendingDoesNotDemote() => Assert.Equal(ClaimStatus.Verified, Go(S(VerificationLevel.LinkChecked, "l1"), P()).Status);
    [Fact] public void R09_FailedOnly() => Assert.Equal(ClaimStatus.Failed, Go(F()).Status);
    [Fact] public void R10_FailedThenSuccess_Verified() => Assert.Equal(ClaimStatus.Verified, Go(F(Now.AddDays(-3)), S(VerificationLevel.LinkChecked, "l1", at: Now.AddDays(-2))).Status);
    [Fact] public void R11_SuccessThenFailed_StillVerified() => Assert.Equal(ClaimStatus.Verified, Go(S(VerificationLevel.LinkChecked, "l1", at: Now.AddDays(-3)), F(Now.AddDays(-1))).Status);
    [Fact] public void R12_RevokedIssuer_IsRevoked() { var s = S(VerificationLevel.IssuerVerified, "cert:1"); Assert.Equal(ClaimStatus.Revoked, Go(s, R(s)).Status); }
    [Fact] public void R13_RevokedIssuerHidesLowerReferee() { var iss = S(VerificationLevel.IssuerVerified, "cert:1"); var r = Go(iss, S(VerificationLevel.RefereeConfirmed, "r1"), R(iss)); Assert.Equal(ClaimStatus.Revoked, r.Status); Assert.Equal(VerificationLevel.SelfClaimed, r.Level); }
    [Fact]
    public void R14_NewIssuerAfterRevocation_Verified()
    {
        var iss1 = S(VerificationLevel.IssuerVerified, "cert:1"); var rev = R(iss1);
        var r = Go(S(VerificationLevel.RefereeConfirmed, "r1"), iss1, rev, S(VerificationLevel.IssuerVerified, "cert:2"));
        Assert.Equal(ClaimStatus.Verified, r.Status); Assert.Equal(VerificationLevel.IssuerVerified, r.Level);
    }
    [Fact] public void R15_NeutralExpiredRow_FallsBackToSelfClaimed() { var l = S(VerificationLevel.LinkChecked, "l1"); Assert.Equal(ClaimStatus.SelfClaimed, Go(l, E(l)).Status); }
    [Fact] public void R16_PendingCompletedAsExpired_SelfClaimed() => Assert.Equal(ClaimStatus.SelfClaimed, Go(new AttemptRow(Guid.NewGuid(), VerificationMethod.Referee, AttemptOutcome.Expired, null, "r", Tick(), Tick(), null, null)).Status);
    [Fact]
    public void R17_AdminDecisionRevokesAll()
    {
        var l = S(VerificationLevel.LinkChecked, "l1"); var e = S(VerificationLevel.EmailVerified, "e1");
        var admin = new AttemptRow(Guid.NewGuid(), VerificationMethod.AdminDecision, AttemptOutcome.Revoked, null, "admin:x", Tick(), Tick(), null, null);
        Assert.Equal(ClaimStatus.Revoked, Go(l, e, R(l), R(e), admin).Status);
    }
    [Fact]
    public void R18_FreshSuccessAfterAdminRevoke_Verified()
    {
        var l = S(VerificationLevel.LinkChecked, "l1");
        var admin = new AttemptRow(Guid.NewGuid(), VerificationMethod.AdminDecision, AttemptOutcome.Revoked, null, "admin:x", Tick(), Tick(), null, null);
        Assert.Equal(ClaimStatus.Verified, Go(l, R(l), admin, S(VerificationLevel.EmailVerified, "e2")).Status);
    }
    [Fact]
    public void R19_DeclinedAndErrorOnly_SelfClaimed()
    {
        var d = new AttemptRow(Guid.NewGuid(), VerificationMethod.Referee, AttemptOutcome.Declined, null, "r", Tick(), Tick(), null, null);
        var e = new AttemptRow(Guid.NewGuid(), VerificationMethod.LinkCheck, AttemptOutcome.Error, null, "l", Tick(), Tick(), null, null);
        Assert.Equal(ClaimStatus.SelfClaimed, Go(d, e).Status);
    }
    [Fact] public void RejectedOnly_IsFailed() => Assert.Equal(ClaimStatus.Failed, Go(new AttemptRow(Guid.NewGuid(), VerificationMethod.Referee, AttemptOutcome.Rejected, null, "r", Tick(), Tick(), null, null)).Status);
}
