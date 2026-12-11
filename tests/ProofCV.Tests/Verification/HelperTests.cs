using System.Net;
using ProofCV.Application.Claims;
using ProofCV.Application.Verification;

namespace ProofCV.Tests.Verification;

public class IpAddressGuardTests
{
    [Theory]
    [InlineData("127.0.0.1")] [InlineData("10.1.2.3")] [InlineData("172.16.0.1")] [InlineData("172.31.255.255")] [InlineData("192.168.1.1")] [InlineData("169.254.169.254")]
    [InlineData("100.64.0.1")] [InlineData("0.0.0.0")] [InlineData("224.0.0.1")] [InlineData("::1")] [InlineData("fe80::1")] [InlineData("fc00::1")] [InlineData("fd12::1")]
    [InlineData("::ffff:10.0.0.1")] [InlineData("2002::1")]
    public void NotPublic(string ip) => Assert.False(IpAddressGuard.IsPublic(IPAddress.Parse(ip)));

    [Theory] [InlineData("8.8.8.8")] [InlineData("1.1.1.1")] [InlineData("172.32.0.1")] [InlineData("2606:4700:4700::1111")]
    public void Public(string ip) => Assert.True(IpAddressGuard.IsPublic(IPAddress.Parse(ip)));
}

public class SmallHelperTests
{
    [Fact] public void Skills_NormalizedDedupedAndLimited() =>
        Assert.Equal(["c#", "sql"], SkillNormalizer.NormalizeMany(["  C#  ", "c#", "SQL", " "]).Select(s => s.Key));
    [Fact] public void Skills_MaxTen() => Assert.Equal(10, SkillNormalizer.NormalizeMany(Enumerable.Range(0, 20).Select(i => "s" + i)).Count);
    [Fact] public void Skill_Trimmed60() => Assert.Equal(60, SkillNormalizer.Normalize(new string('a', 100))!.Value.Name.Length);

    [Fact] public void Note_UsesSummary_NeverErrorMessage() => Assert.Equal("Custom summary.", AttemptNoteBuilder.Build(VerificationMethod.LinkCheck, AttemptOutcome.Succeeded, "{\"summary\":\"Custom summary.\"}"));
    [Fact] public void Note_FallsBackOnBadJson() => Assert.Equal("A referee confirmed this claim.", AttemptNoteBuilder.Build(VerificationMethod.Referee, AttemptOutcome.Succeeded, "{not json"));

    [Theory] [InlineData("https://www.Example.com/path", "example.com")] [InlineData("EXAMPLE.org", "example.org")] [InlineData("http://learn.microsoft.com:8080/x?y", "learn.microsoft.com")]
    public void Domain_Normalized(string raw, string expected) => Assert.Equal(expected, CatalogService.NormalizeDomain(raw));
    [Theory] [InlineData("not a domain")] [InlineData("")] [InlineData("localhost")]
    public void Domain_Rejected(string raw) => Assert.Null(CatalogService.NormalizeDomain(raw));

    [Fact] public void Evidence_MagicBytesMustMatchExtension()
    {
        Assert.Null(EvidenceValidator.CheckFile("a.pdf", [0x25, 0x50, 0x44, 0x46, 0x2D, 0x31]).Error);
        Assert.NotNull(EvidenceValidator.CheckFile("a.pdf", [0x4D, 0x5A, 0x90, 0x00]).Error);          // exe renamed .pdf
        Assert.NotNull(EvidenceValidator.CheckFile("a.exe", [0x4D, 0x5A]).Error);
        Assert.Null(EvidenceValidator.CheckFile("a.JPG", [0xFF, 0xD8, 0xFF, 0xE0]).Error);
    }

    [Fact] public void Schema_DropsUnknownKeys_ValidatesTypes()
    {
        var schema = ClaimFieldSchema.Parse("""[{"key":"degree","label":"Degree","type":"text","required":true,"max":10},{"key":"url","label":"Link","type":"url"},{"key":"lvl","label":"Level","type":"select","options":["A","B"]}]""");
        var (clean, errors) = ClaimFieldSchema.Validate(schema, new Dictionary<string, string> { ["degree"] = "BSc", ["url"] = "https://x.test/a", ["lvl"] = "A", ["evil"] = "x" });
        Assert.Empty(errors); Assert.False(clean.ContainsKey("evil"));
        Assert.Contains("url", ClaimFieldSchema.Validate(schema, new Dictionary<string, string> { ["degree"] = "BSc", ["url"] = "javascript:alert(1)" }).Errors.Keys);
        Assert.Contains("degree", ClaimFieldSchema.Validate(schema, new Dictionary<string, string>()).Errors.Keys);
        Assert.Contains("lvl", ClaimFieldSchema.Validate(schema, new Dictionary<string, string> { ["degree"] = "BSc", ["lvl"] = "Z" }).Errors.Keys);
    }
}
