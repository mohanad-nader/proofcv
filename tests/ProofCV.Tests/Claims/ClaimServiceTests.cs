using Microsoft.Extensions.DependencyInjection;
using ProofCV.Application.Claims;
using ProofCV.Application.Verification;

namespace ProofCV.Tests.Claims;

public class ClaimServiceTests
{
    [Fact]
    public async Task OtherUsersCannotReadOrChangeAClaim_Idor()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim();
        using var s = h.Scope(); var svc = ClaimsHarness.Get<IClaimService>(s); var q = ClaimsHarness.Get<ClaimQueries>(s);
        Assert.Null(await q.GetDetailAsync(h.Other, claim));
        Assert.Equal(ErrorCodes.NotFound, (await svc.UpdateAsync(h.Other, claim, new("Hijacked", null, null, null, null, false, null, null))).ErrorCode);
        Assert.Equal(ErrorCodes.NotFound, (await svc.ArchiveAsync(h.Other, claim, true)).ErrorCode);
        Assert.Equal(ErrorCodes.NotFound, (await svc.SetVisibilityAsync(h.Other, claim, true)).ErrorCode);
        Assert.Equal(ErrorCodes.NotFound, (await ClaimsHarness.Get<EvidenceService>(s).AddUrlAsync(h.Other, claim, "x", "https://x.test", false)).ErrorCode);
        Assert.False((await q.ListAsync(h.Other, null, null, false, 1)).Items.Any());
    }

    [Fact]
    public async Task Create_ValidatesAndStartsSelfClaimedPrivate()
    {
        using var h = new ClaimsHarness(); using var s = h.Scope(); var svc = ClaimsHarness.Get<IClaimService>(s);
        var type = await h.TypeId("education");
        Assert.False((await svc.CreateAsync(h.Owner, new(type, "ab", null, null, null, null, false, new Dictionary<string, string> { ["degree"] = "BSc" }, null))).Succeeded);                       // title too short
        Assert.False((await svc.CreateAsync(h.Owner, new(type, "BSc", null, null, DateTime.UtcNow, DateTime.UtcNow.AddYears(-1), false, new Dictionary<string, string> { ["degree"] = "BSc" }, null))).Succeeded);   // end before start
        Assert.False((await svc.CreateAsync(h.Owner, new(type, "BSc CS", null, null, null, null, false, new Dictionary<string, string>(), null))).Succeeded);                                          // required field missing
        var id = await h.NewClaim("education", "BSc CS", data: new() { ["degree"] = "BSc" });
        var c = await ClaimsHarness.Get<AppDbContext>(s).Claims.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Equal(ClaimStatus.SelfClaimed, c.Status); Assert.False(c.IsPublic);
    }

    [Fact]
    public async Task EditingIdentityFields_ResetsVerification_ButDescriptionDoesNot()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim(title: "Cloud course");
        using var s = h.Scope(); var svc = ClaimsHarness.Get<IClaimService>(s); var rec = ClaimsHarness.Get<IVerificationRecorder>(s); var db = ClaimsHarness.Get<AppDbContext>(s);
        await rec.AppendAsync(new AppendAttemptRequest(claim, VerificationMethod.LinkCheck, AttemptOutcome.Succeeded, VerificationLevel.LinkChecked, "link:1", "Link check"));
        Assert.Equal(ClaimStatus.Verified, (await db.Claims.AsNoTracking().SingleAsync()).Status);

        Assert.True((await svc.UpdateAsync(h.Owner, claim, new("Cloud course", "Org", "A new description", null, null, false, null, ["C#", "Azure"]))).Succeeded);
        Assert.Equal(ClaimStatus.Verified, (await db.Claims.AsNoTracking().SingleAsync()).Status);                    // non-identity edit keeps the status

        Assert.True((await svc.UpdateAsync(h.Owner, claim, new("Different title", "Org", "A new description", null, null, false, null, ["C#"]))).Succeeded);
        var after = await db.Claims.AsNoTracking().SingleAsync();
        Assert.Equal(ClaimStatus.SelfClaimed, after.Status); Assert.Equal(VerificationLevel.SelfClaimed, after.CurrentLevel);
        Assert.Contains(await db.VerificationAttempts.ToListAsync(), a => a.SupersedesAttemptId != null && a.Outcome == AttemptOutcome.Expired);
    }

    [Fact]
    public async Task Reorder_IgnoresForeignIds()
    {
        using var h = new ClaimsHarness(); var a = await h.NewClaim(title: "First"); var b = await h.NewClaim(title: "Second"); var foreign = await h.NewClaim(title: "Theirs", owner: h.Other);
        using var s = h.Scope();
        await ClaimsHarness.Get<IClaimService>(s).ReorderAsync(h.Owner, [b, foreign, a]);
        var db = ClaimsHarness.Get<AppDbContext>(s);
        Assert.Equal(0, (await db.Claims.AsNoTracking().SingleAsync(c => c.Id == b)).SortOrder);
        Assert.Equal(2, (await db.Claims.AsNoTracking().SingleAsync(c => c.Id == a)).SortOrder);
        Assert.Equal(0, (await db.Claims.AsNoTracking().SingleAsync(c => c.Id == foreign)).SortOrder);          // someone else's claim is untouched
    }

    [Fact]
    public async Task PublicQuery_HidesPrivateClaims_FilesAndRefereeNames()
    {
        using var h = new ClaimsHarness(); var pub = await h.NewClaim(title: "Public one"); var priv = await h.NewClaim(title: "Private one");
        using var s = h.Scope(); var svc = ClaimsHarness.Get<IClaimService>(s); var ev = ClaimsHarness.Get<EvidenceService>(s);
        await svc.SetVisibilityAsync(h.Owner, pub, true);
        await ev.AddUrlAsync(h.Owner, pub, "Certificate", "https://udemy.com/c/1", true);
        await ev.AddUrlAsync(h.Owner, pub, "Hidden link", "https://secret.test/x", false);
        await ev.AddFileAsync(h.Owner, pub, "Scan", new MemoryStream([0x25, 0x50, 0x44, 0x46, 0x2D, 1, 2, 3]), "scan.pdf");
        await ClaimsHarness.Get<IVerificationOrchestrator>(s).StartAsync(h.Owner, pub, VerificationMethod.Referee, new(RefereeName: "Pat Private", RefereeEmail: "pat@acme.test"));

        var view = (await ClaimsHarness.Get<IClaimPublicQuery>(s).GetPublicClaimsAsync(h.Owner)).Single();
        Assert.Equal("Public one", view.Title);
        Assert.Single(view.Evidence); Assert.Equal("Certificate", view.Evidence[0].Label);
        Assert.DoesNotContain(view.History, a => a.VerifierDisplay.Contains("Pat") );
        Assert.DoesNotContain("pat@acme.test", System.Text.Json.JsonSerializer.Serialize(view));
    }
}

public class EvidenceServiceTests
{
    private static readonly byte[] Pdf = [0x25, 0x50, 0x44, 0x46, 0x2D, 1, 2, 3];

    [Fact]
    public async Task File_AcceptedWhenMagicMatches_RejectedOtherwise()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim(); using var s = h.Scope(); var ev = ClaimsHarness.Get<EvidenceService>(s);
        Assert.True((await ev.AddFileAsync(h.Owner, claim, "Certificate", new MemoryStream(Pdf), "cert.pdf")).Succeeded);
        Assert.False((await ev.AddFileAsync(h.Owner, claim, "Fake", new MemoryStream([0x4D, 0x5A, 0, 0]), "cert.pdf")).Succeeded);
        Assert.False((await ev.AddFileAsync(h.Owner, claim, "Exe", new MemoryStream([0x4D, 0x5A, 0, 0]), "setup.exe")).Succeeded);
        Assert.False((await ev.AddFileAsync(h.Owner, claim, "Empty", new MemoryStream([]), "e.pdf")).Succeeded);
        Assert.Single(h.Files.Files);
    }

    [Fact]
    public async Task OversizeFile_IsRefused()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim(); using var s = h.Scope();
        var big = new byte[6 * 1024 * 1024]; Array.Copy(Pdf, big, Pdf.Length);
        Assert.False((await ClaimsHarness.Get<EvidenceService>(s).AddFileAsync(h.Owner, claim, "Big", new MemoryStream(big), "big.pdf")).Succeeded);
    }

    [Fact]
    public async Task PerClaimLimit_Enforced()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim(); using var s = h.Scope(); var ev = ClaimsHarness.Get<EvidenceService>(s);
        for (var i = 0; i < 10; i++) Assert.True((await ev.AddUrlAsync(h.Owner, claim, "L" + i, "https://x.test/" + i, false)).Succeeded);
        Assert.False((await ev.AddUrlAsync(h.Owner, claim, "L11", "https://x.test/11", false)).Succeeded);
    }

    [Fact]
    public async Task Files_NeverPublic_Remove_DeletesStoredFile()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim(); using var s = h.Scope(); var ev = ClaimsHarness.Get<EvidenceService>(s);
        var id = (await ev.AddFileAsync(h.Owner, claim, "Certificate", new MemoryStream(Pdf), "cert.pdf")).Value;
        Assert.False((await ev.SetPublicAsync(h.Owner, claim, id, true)).Succeeded);
        Assert.Equal(ErrorCodes.NotFound, (await ev.RemoveAsync(h.Other, claim, id)).ErrorCode);
        Assert.NotNull(await ev.FindForDownloadAsync(id));
        Assert.True((await ev.RemoveAsync(h.Owner, claim, id)).Succeeded);
        Assert.Empty(h.Files.Files); Assert.Null(await ev.FindForDownloadAsync(id));
    }

    [Fact]
    public async Task NonHttpUrl_IsRefused()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim(); using var s = h.Scope();
        Assert.False((await ClaimsHarness.Get<EvidenceService>(s).AddUrlAsync(h.Owner, claim, "x", "javascript:alert(1)", true)).Succeeded);
    }
}
