using ProofCV.Application.Profiles;
using Xunit;

namespace ProofCV.Tests.Profiles;

public class SlugRulesTests
{
    [Fact]
    public void Generate_ascii_name_gets_four_char_suffix() =>
        Assert.Matches("^mohanad-nader-[a-z0-9]{4}$", SlugRules.Generate("Mohanad Nader"));

    [Fact]
    public void Generate_arabic_only_name_falls_back_to_candidate() =>
        Assert.StartsWith("candidate-", SlugRules.Generate("محمد أحمد"));

    [Theory]
    [InlineData("ab")] [InlineData("-ab")] [InlineData("a--b")] [InlineData("Admin")] [InlineData("admin")] [InlineData("a b")]
    [InlineData("how-verification-works")] [InlineData("signin-github")] [InlineData("error")] [InlineData(null)]
    public void IsValid_rejects(string? slug) => Assert.False(SlugRules.IsValid(slug));

    [Fact] public void IsValid_rejects_61_chars() => Assert.False(SlugRules.IsValid(new string('a', 61)));
    [Fact] public void IsValid_accepts_60_chars() => Assert.True(SlugRules.IsValid(new string('a', 60)));

    [Theory]
    [InlineData("abc")] [InlineData("a-b-c")] [InlineData("mohanad-nader-7k2q")]
    public void IsValid_accepts(string slug) => Assert.True(SlugRules.IsValid(slug));

    [Fact]
    public void CanChange_boundary_at_90_days()
    {
        var now = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc);
        Assert.True(SlugRules.CanChange(null, now));
        Assert.False(SlugRules.CanChange(now.AddDays(-89), now));
        Assert.True(SlugRules.CanChange(now.AddDays(-90), now));
    }
}
