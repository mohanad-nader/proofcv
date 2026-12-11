using ProofCV.Application.Abstractions;
using ProofCV.Application.Cv;
using ProofCV.Domain.Enums;
using Xunit;

namespace ProofCV.Tests.Profiles;

public class CvModelBuilderTests
{
    private static readonly DateTime Now = new(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Ver = new(2026, 3, 5, 0, 0, 0, DateTimeKind.Utc);

    [Theory]
    [InlineData(ClaimStatus.Verified, "Referee-confirmed · 5 Mar 2026")]
    [InlineData(ClaimStatus.SelfClaimed, "Self-declared")]
    [InlineData(ClaimStatus.Pending, "Verification pending")]
    [InlineData(ClaimStatus.Failed, "Verification failed")]
    [InlineData(ClaimStatus.Expired, "Verification expired")]
    [InlineData(ClaimStatus.Revoked, "REVOKED 1 Jun 2026")]
    public void Chip_text_per_status(ClaimStatus status, string expected) =>
        Assert.Equal(expected, CvChip.Build(status, VerificationLevel.RefereeConfirmed, status == ClaimStatus.Verified ? Ver : null, Now));

    private static CvClaimView C(string type, string title, bool pub, ClaimStatus s = ClaimStatus.SelfClaimed) =>
        new(Guid.NewGuid(), type, title, "Org", null, null, null, false, VerificationLevel.SelfClaimed, s, null, pub, ["C#"]);

    private static CvModel Build(IReadOnlyList<CvClaimView> claims, bool includePrivate = false, TrustScoreResult? trust = null) =>
        CvModelBuilder.Build("Name", "Head", null, null, null, claims, ProofCV.Application.Profiles.SectionCatalog.Normalize(null), trust, "https://x/p/n", Now, includePrivate);

    [Fact]
    public void Sections_follow_default_order_and_skip_empty_ones()
    {
        var m = Build([C("achievement", "A", true), C("education", "E", true), C("project", "P", true)]);
        Assert.Equal(["education", "project", "achievement"], m.Sections.Select(s => s.Key));
        Assert.Equal("Projects", m.Sections[1].Title);
    }

    [Fact]
    public void Custom_order_is_respected()
    {
        var order = ProofCV.Application.Profiles.SectionCatalog.Normalize(["project", "education"]);
        var m = CvModelBuilder.Build("N", null, null, null, null, [C("education", "E", true), C("project", "P", true)], order, null, "u", Now, false);
        Assert.Equal(["project", "education"], m.Sections.Select(s => s.Key));
    }

    [Fact]
    public void Private_claims_are_excluded_by_default_and_included_when_asked()
    {
        var claims = new[] { C("education", "Public", true), C("education", "Private", false) };
        Assert.Single(Build(claims).Sections[0].Items);
        Assert.Equal(2, Build(claims, includePrivate: true).Sections[0].Items.Count);
    }

    [Fact]
    public void Trust_text_always_contains_the_band()
    {
        var t = new TrustScoreResult(42, "Some verified evidence", 1, Now, [], "x");
        Assert.Equal("Trust score 42/100 · Some verified evidence", Build([], trust: t).TrustScoreText);
        Assert.Null(Build([]).TrustScoreText);
    }

    [Fact]
    public void Dates_format()
    {
        Assert.Equal("Jan 2024 - Present", CvModelBuilder.Dates(new DateTime(2024, 1, 5), null, true));
        Assert.Equal("Jan 2024 - Mar 2025", CvModelBuilder.Dates(new DateTime(2024, 1, 5), new DateTime(2025, 3, 1), false));
        Assert.Equal("", CvModelBuilder.Dates(null, null, false));
    }
}
