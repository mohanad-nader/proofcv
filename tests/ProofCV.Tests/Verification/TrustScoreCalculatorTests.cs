using ProofCV.Application.TrustScore;

namespace ProofCV.Tests.Verification;

public class TrustScoreCalculatorTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly WeightRow[] W =
    [new(VerificationLevel.IssuerVerified, 12, 5), new(VerificationLevel.AccountApiVerified, 8, 3), new(VerificationLevel.RefereeConfirmed, 5, 4),
     new(VerificationLevel.EmailVerified, 4, 2), new(VerificationLevel.LinkChecked, 2, 4), new(VerificationLevel.SelfClaimed, 0, 0)];
    private static int _n;
    private static ScoreInputClaim V(VerificationLevel l, string? key = null, ClaimStatus s = ClaimStatus.Verified) =>
        new(Guid.NewGuid(), "c" + _n, s, l, key ?? $"k{_n++}", Now.AddDays(-_n), Now.AddDays(-100 + _n));
    private static IEnumerable<ScoreInputClaim> Many(VerificationLevel l, int n, string? key = null) => Enumerable.Range(0, n).Select(_ => V(l, key));
    private static TrustScoreResult Calc(IEnumerable<ScoreInputClaim> c) => TrustScoreCalculator.Calculate(c.ToList(), W, 1, Now);

    [Fact] public void T01_NoClaims() { var r = Calc([]); Assert.Equal(0, r.Score); Assert.Equal("Little verified evidence", r.Band); }
    [Fact] public void T02_OneIssuer() => Assert.Equal(12, Calc([V(VerificationLevel.IssuerVerified)]).Score);
    [Fact] public void T03_CapReached() { var r = Calc(Many(VerificationLevel.IssuerVerified, 7)); Assert.Equal(60, r.Score); Assert.Equal(2, r.Lines.Count(l => l.Note == "Cap reached for this level")); }
    [Fact] public void T04_SameSourceCountedOnce() { var r = Calc(Many(VerificationLevel.IssuerVerified, 3, "cert:1")); Assert.Equal(12, r.Score); Assert.Equal(2, r.Lines.Count(l => l.Note == "Duplicate source, counted once")); }
    [Fact] public void T05_RefereeLimitOfTwo() => Assert.Equal(10, Calc(Many(VerificationLevel.RefereeConfirmed, 3, "referee:a")).Score);
    [Fact]
    public void T06_Mixed_Strong()
    {
        var r = Calc(Many(VerificationLevel.IssuerVerified, 2).Concat(Many(VerificationLevel.AccountApiVerified, 3)).Concat(Many(VerificationLevel.RefereeConfirmed, 4)).Concat(Many(VerificationLevel.EmailVerified, 2)).Concat(Many(VerificationLevel.LinkChecked, 4)));
        Assert.Equal(84, r.Score); Assert.Equal("Strong verified evidence", r.Band);
    }
    [Fact]
    public void T07_ClampedAt100() =>
        Assert.Equal(100, Calc(Many(VerificationLevel.IssuerVerified, 5).Concat(Many(VerificationLevel.AccountApiVerified, 3)).Concat(Many(VerificationLevel.RefereeConfirmed, 4)).Concat(Many(VerificationLevel.EmailVerified, 2)).Concat(Many(VerificationLevel.LinkChecked, 4))).Score);
    [Fact]
    public void T08_NonVerifiedStatusesScoreZeroWithNotes()
    {
        var statuses = new[] { ClaimStatus.Expired, ClaimStatus.Revoked, ClaimStatus.Pending, ClaimStatus.Failed, ClaimStatus.SelfClaimed };
        var r = Calc(statuses.Select(s => V(VerificationLevel.SelfClaimed, null, s)));
        Assert.Equal(0, r.Score); Assert.Equal(5, r.Lines.Count); Assert.All(r.Lines, l => Assert.NotEqual("Counted", l.Note));
        Assert.Contains(r.Lines, l => l.Note == "Verification expired"); Assert.Contains(r.Lines, l => l.Note == "Revoked");
    }
    [Theory] [InlineData(24, "Little verified evidence")] [InlineData(25, "Some verified evidence")] [InlineData(49, "Some verified evidence")]
    [InlineData(50, "Good verified evidence")] [InlineData(74, "Good verified evidence")] [InlineData(75, "Strong verified evidence")]
    public void T09_BandEdges(int score, string band) => Assert.Equal(band, TrustScoreCalculator.Band(score));
    [Fact] public void T10_MissingWeightRow() { var r = TrustScoreCalculator.Calculate([V(VerificationLevel.EmailVerified)], [], 1, Now); Assert.Equal(0, r.Score); Assert.Equal("No points for this level", r.Lines.Single().Note); }
}
