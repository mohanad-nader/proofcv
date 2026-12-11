using System.Net;
using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Claims;
using ProofCV.Application.Profiles;
using ProofCV.Domain.Entities.Claims;
using ProofCV.Domain.Entities.Platform;
using ProofCV.Domain.Enums;

namespace ProofCV.Tests.Integration;

public sealed class RefereeAndFeatureStressTests(TestWebAppFactory factory) : IClassFixture<TestWebAppFactory>
{
    private static string? ExtractAntiforgeryToken(string html)
    {
        var m = Regex.Match(html, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""");
        return m.Success ? m.Groups[1].Value : null;
    }

    [Fact]
    public async Task Referee_Http_Show_Invalid_And_Respond_Render_Views_Without_500()
    {
        var anon = factory.AnonymousClient();

        // 1. Invalid token renders Invalid view (200, not 500) with no-referrer header
        var invalidRes = await anon.GetAsync("/r/not-a-valid-token-xyz");
        Assert.Equal(HttpStatusCode.OK, invalidRes.StatusCode);
        Assert.Equal("no-referrer", invalidRes.Headers.GetValues("Referrer-Policy").Single());

        // 2. Seed a real referee request and exercise GET + POST Confirmed + replay
        string rawToken;
        using (var scope = factory.Services.CreateScope())
        {
            var sp = scope.ServiceProvider;
            var db = sp.GetRequiredService<IAppDbContext>();
            var tokens = sp.GetRequiredService<ITokenService>();
            var clock = sp.GetRequiredService<IClock>();

            var user = new ApplicationUser { UserName = "ref.owner@test.local", Email = "ref.owner@test.local", EmailConfirmed = true, DisplayName = "Ref Owner" };
            db.Users.Add(user);
            var typeId = db.ClaimTypes.Select(t => t.Id).First();
            var claim = new Claim { OwnerId = user.Id, ClaimTypeId = typeId, Title = "Senior Systems Role", Status = ClaimStatus.Pending, CurrentLevel = VerificationLevel.SelfClaimed, StatusChangedAt = clock.UtcNow };
            db.Claims.Add(claim);
            var attempt = new VerificationAttempt { ClaimId = claim.Id, Method = VerificationMethod.Referee, Outcome = AttemptOutcome.Pending, StartedAt = clock.UtcNow };
            db.VerificationAttempts.Add(attempt);
            var gen = tokens.Create();
            rawToken = gen.Raw;
            db.RefereeRequests.Add(new RefereeRequest
            {
                ClaimId = claim.Id, AttemptId = attempt.Id, RequestedByUserId = user.Id,
                RefereeName = "Dr. Ada", RefereeEmail = "ada@stanford.edu",
                TokenHash = gen.Hash, ExpiresAt = clock.UtcNow.AddDays(7)
            });
            await db.SaveChangesAsync();
        }

        // GET /r/{token} -> Show.cshtml
        var showRes = await anon.GetAsync($"/r/{rawToken}");
        Assert.Equal(HttpStatusCode.OK, showRes.StatusCode);
        var showHtml = await showRes.Content.ReadAsStringAsync();
        Assert.Contains("Senior Systems Role", showHtml);
        var af = ExtractAntiforgeryToken(showHtml);
        Assert.False(string.IsNullOrEmpty(af));

        // POST /r/{token} -> Thanks.cshtml
        var postRes = await anon.PostAsync($"/r/{rawToken}", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["__RequestVerificationToken"] = af!,
            ["response"] = "Confirmed",
            ["reason"] = "Verified in integration test"
        }));
        Assert.Equal(HttpStatusCode.OK, postRes.StatusCode);

        // Replay GET /r/{token} -> Invalid.cshtml (not 500)
        var replayRes = await anon.GetAsync($"/r/{rawToken}");
        Assert.Equal(HttpStatusCode.OK, replayRes.StatusCode);
    }

    [Theory]
    [InlineData("classic", true)]
    [InlineData("classic", false)]
    [InlineData("modern", true)]
    [InlineData("modern", false)]
    [InlineData("compact", true)]
    [InlineData("compact", false)]
    public async Task Cv_Pdf_Export_Succeeds_Across_All_Templates_And_Unicode(string templateKey, bool includeScore)
    {
        using var scope = factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<IAppDbContext>();
        var profiles = sp.GetRequiredService<ProfileService>();
        var claims = sp.GetRequiredService<IClaimService>();
        var cv = sp.GetRequiredService<ICvService>();

        var user = new ApplicationUser { UserName = $"cv.{Guid.NewGuid():N}@test.local", Email = $"cv.{Guid.NewGuid():N}@test.local", EmailConfirmed = true, DisplayName = "Test Candidate — مرحبا" };
        db.Users.Add(user);
        await db.SaveChangesAsync();

        await profiles.EnsureProfileAsync(user.Id, user.DisplayName);
        await profiles.UpdateAsync(user.Id, new UpdateProfileRequest("Systems Engineer 🚀", "Summary café naïve 日本語", "Cairo", true, true, "pub@test.local", true));
        await profiles.SetPublicAsync(user.Id, true);

        var typeId = db.ClaimTypes.Select(t => t.Id).First();
        var cr = await claims.CreateAsync(user.Id, new CreateClaimRequest(typeId, "Distributed Systems", "Acme", "Built services", DateTime.UtcNow.AddYears(-1), null, true, null, ["C#", "SQL"], null));
        Assert.True(cr.Succeeded);
        await claims.SetVisibilityAsync(user.Id, cr.Value, true);

        var pdf = await cv.RenderPdfAsync(user.Id, new CvOptions(templateKey, null, null, includeScore, true));
        Assert.True(pdf.Length > 1000);
        Assert.Equal("%PDF-"u8.ToArray(), pdf[..5]);
    }

    [Fact]
    public void Burner_Evidence_Validator_Stress_Check()
    {
        var pdfHead = "%PDF-1.4\n"u8.ToArray();
        var pngHead = new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A };
        var jpgHead = new byte[] { 0xFF, 0xD8, 0xFF, 0xE0 };
        var xssHead = "<script>alert(1)</script>"u8.ToArray();

        for (var i = 0; i < 10; i++)
        {
            Assert.Null(EvidenceValidator.CheckFile($"burner_{i}.pdf", pdfHead).Error);
            Assert.Null(EvidenceValidator.CheckFile($"burner_{i}.png", pngHead).Error);
            Assert.Null(EvidenceValidator.CheckFile($"burner_{i}.jpg", jpgHead).Error);
            Assert.NotNull(EvidenceValidator.CheckFile($"spoof_{i}.pdf", xssHead).Error);
            Assert.NotNull(EvidenceValidator.CheckFile($"spoof_{i}.png", pdfHead).Error);
            Assert.NotNull(EvidenceValidator.CheckFile($"xss_{i}.svg", xssHead).Error);
            Assert.NotNull(EvidenceValidator.CheckFile($"empty_{i}.pdf", []).Error);
        }
    }

    [Theory]
    [InlineData("/account/login", 1)]
    [InlineData("/account/register", 2)]
    [InlineData("/account/reset-password", 2)]
    public async Task Auth_Pages_Include_Password_Visibility_Toggles(string url, int expectedToggles)
    {
        var res = await factory.AnonymousClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Equal(expectedToggles, Regex.Matches(html, "data-password-toggle").Count);
    }
}
