using System.Net;
using Microsoft.Extensions.DependencyInjection;
using ProofCV.Application.Claims;
using ProofCV.Application.Referee;
using ProofCV.Application.Verification;

namespace ProofCV.Tests.Claims;

public class OrchestratorTests
{
    [Fact]
    public async Task ForeignClaim_LooksLikeMissing()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim(owner: null);
        using var s = h.Scope();
        var res = await ClaimsHarness.Get<IVerificationOrchestrator>(s).StartAsync(h.Other, claim, VerificationMethod.LinkCheck, new VerificationInput(Url: "https://udemy.com/c/1"));
        Assert.Equal(ErrorCodes.NotFound, res.ErrorCode);
    }

    [Fact]
    public async Task DisallowedAndMultiFlagMethods_AreRejected()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim("employment", "Dev job", data: new() { ["jobTitle"] = "Dev" });
        using var s = h.Scope(); var o = ClaimsHarness.Get<IVerificationOrchestrator>(s);
        Assert.Equal(ErrorCodes.NotAllowedMethod, (await o.StartAsync(h.Owner, claim, VerificationMethod.LinkCheck, new())).ErrorCode);               // employment has no link check
        Assert.Equal(ErrorCodes.NotAllowedMethod, (await o.StartAsync(h.Owner, claim, VerificationMethod.Email | VerificationMethod.Referee, new())).ErrorCode);
        Assert.Equal(ErrorCodes.NotAllowedMethod, (await o.StartAsync(h.Owner, claim, VerificationMethod.AdminDecision, new())).ErrorCode);
        Assert.Equal(ErrorCodes.Unsupported, (await o.StartAsync(h.Owner, await h.NewClaim("project", "Proj"), VerificationMethod.ExternalApi, new())).ErrorCode);   // C's strategy is not registered here
    }

    [Fact]
    public async Task FourthPendingCheck_IsRefused()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim("education", "BSc", data: new() { ["degree"] = "BSc" });
        using var s = h.Scope(); var o = ClaimsHarness.Get<IVerificationOrchestrator>(s);
        for (var i = 0; i < 3; i++) Assert.True((await o.StartAsync(h.Owner, claim, VerificationMethod.Referee, new(RefereeName: "Ref " + i, RefereeEmail: $"ref{i}@uni.test"))).Succeeded);
        Assert.Equal(ErrorCodes.Conflict, (await o.StartAsync(h.Owner, claim, VerificationMethod.Referee, new(RefereeName: "Ref 4", RefereeEmail: "ref4@uni.test"))).ErrorCode);
    }
}

public class LinkCheckTests
{
    private static async Task<(Result<Guid> Res, ClaimStatus Status, ClaimsHarness H)> Run(string url, Func<HttpRequestMessage, HttpResponseMessage> http)
    {
        var h = new ClaimsHarness(http); var claim = await h.NewClaim();
        using var s = h.Scope();
        var res = await ClaimsHarness.Get<IVerificationOrchestrator>(s).StartAsync(h.Owner, claim, VerificationMethod.LinkCheck, new VerificationInput(Url: url));
        var status = (await ClaimsHarness.Get<AppDbContext>(s).Claims.AsNoTracking().SingleAsync()).Status;
        return (res, status, h);
    }

    [Fact] public async Task KnownProvider_Reachable_IsLinkChecked() { var (r, st, h) = await Run("https://www.udemy.com/certificate/UC-1/", _ => new(HttpStatusCode.OK)); using (h) { Assert.True(r.Succeeded); Assert.Equal(ClaimStatus.Verified, st); } }
    [Fact] public async Task UnknownDomain_Fails() { var (_, st, h) = await Run("https://random-site.example/cert", _ => new(HttpStatusCode.OK)); using (h) Assert.Equal(ClaimStatus.Failed, st); }
    [Fact] public async Task NotFound_Fails() { var (_, st, h) = await Run("https://udemy.com/gone", _ => new(HttpStatusCode.NotFound)); using (h) Assert.Equal(ClaimStatus.Failed, st); }
    [Fact] public async Task Forbidden_IsErrorNotFailure() { var (_, st, h) = await Run("https://udemy.com/c", _ => new(HttpStatusCode.Forbidden)); using (h) Assert.Equal(ClaimStatus.SelfClaimed, st); }   // Error does not demote or fail the claim

    [Theory] [InlineData("http://127.0.0.1/x")] [InlineData("http://10.0.0.5/x")] [InlineData("http://[::1]/x")] [InlineData("http://localhost/x")]
    [InlineData("ftp://udemy.com/x")] [InlineData("https://user:pw@udemy.com/x")] [InlineData("https://udemy.com:8443/x")]
    public async Task UnsafeUrls_AreRefusedBeforeAnyRequest(string url)
    {
        var (res, st, h) = await Run(url, _ => new(HttpStatusCode.OK));
        using (h) { Assert.False(res.Succeeded); Assert.Empty(h.Http.Requests); Assert.Equal(ClaimStatus.SelfClaimed, st); }
    }

    [Fact]
    public async Task RedirectToPrivateAddress_IsBlocked()
    {
        var (_, st, h) = await Run("https://udemy.com/a", r => { var m = new HttpResponseMessage(HttpStatusCode.Found); m.Headers.Location = new Uri("http://169.254.169.254/latest/meta-data"); return m; });
        using (h) { Assert.Equal(ClaimStatus.Failed, st); Assert.Single(h.Http.Requests); }
    }

    [Fact]
    public async Task RedirectWithinProvider_IsFollowed()
    {
        var (_, st, h) = await Run("https://udemy.com/a", r => r.RequestUri!.AbsolutePath == "/a" ? Redirect("/b") : new(HttpStatusCode.OK));
        using (h) { Assert.Equal(ClaimStatus.Verified, st); Assert.Equal(2, h.Http.Requests.Count); }
        static HttpResponseMessage Redirect(string to) { var m = new HttpResponseMessage(HttpStatusCode.Moved); m.Headers.Location = new Uri(to, UriKind.Relative); return m; }
    }

    [Fact]
    public async Task HeadNotAllowed_FallsBackToGet()
    {
        var (_, st, h) = await Run("https://udemy.com/a", r => new(r.Method == HttpMethod.Head ? HttpStatusCode.MethodNotAllowed : HttpStatusCode.OK));
        using (h) { Assert.Equal(ClaimStatus.Verified, st); Assert.Equal(2, h.Http.Requests.Count); }
    }
}

public class EmailVerificationTests
{
    private static async Task<(string Token, Guid Claim)> Start(ClaimsHarness h, string typeKey, string address, Dictionary<string, string>? data = null)
    {
        var claim = await h.NewClaim(typeKey, "My claim", data: data);
        using var s = h.Scope();
        var res = await ClaimsHarness.Get<IVerificationOrchestrator>(s).StartAsync(h.Owner, claim, VerificationMethod.Email, new VerificationInput(Email: address));
        Assert.True(res.Succeeded, res.Error);
        var link = h.Email.Sent.Last(m => m.TemplateKey == "email-challenge").Data["Link"];
        return (link[(link.IndexOf("token=", StringComparison.Ordinal) + 6)..], claim);
    }

    [Fact]
    public async Task EducationNeedsAcademicDomain_EmploymentRejectsFreeMail()
    {
        using var h = new ClaimsHarness();
        using var s = h.Scope(); var o = ClaimsHarness.Get<IVerificationOrchestrator>(s);
        var edu = await h.NewClaim("education", "BSc", data: new() { ["degree"] = "BSc" }); var job = await h.NewClaim("employment", "Dev", data: new() { ["jobTitle"] = "Dev" });
        Assert.False((await o.StartAsync(h.Owner, edu, VerificationMethod.Email, new(Email: "me@gmail.com"))).Succeeded);
        Assert.True((await o.StartAsync(h.Owner, edu, VerificationMethod.Email, new(Email: "me@alexu.edu.eg"))).Succeeded);
        Assert.True((await o.StartAsync(h.Owner, edu, VerificationMethod.Email, new(Email: "me@eng.alexu.edu.eg"))).Succeeded);      // sub-domain
        Assert.False((await o.StartAsync(h.Owner, job, VerificationMethod.Email, new(Email: "me@gmail.com"))).Succeeded);
        Assert.True((await o.StartAsync(h.Owner, job, VerificationMethod.Email, new(Email: "me@acme-corp.com"))).Succeeded);
    }

    [Fact]
    public async Task Token_ConsumedOnce_PreviewDoesNotConsume_OtherUserCannotUse()
    {
        using var h = new ClaimsHarness(); var (token, claim) = await Start(h, "education", "me@alexu.edu.eg", new() { ["degree"] = "BSc" });
        using var s = h.Scope(); var svc = ClaimsHarness.Get<EmailChallengeService>(s);
        Assert.True((await svc.PreviewAsync(h.Owner, token)).Succeeded); Assert.True((await svc.PreviewAsync(h.Owner, token)).Succeeded);          // a mail scanner opening the page changes nothing
        Assert.Equal(ErrorCodes.Forbidden, (await svc.ConsumeAsync(h.Other, token)).ErrorCode);
        Assert.True((await svc.ConsumeAsync(h.Owner, token)).Succeeded);
        Assert.Equal(ErrorCodes.TokenUsed, (await svc.ConsumeAsync(h.Owner, token)).ErrorCode);
        var c = await ClaimsHarness.Get<AppDbContext>(s).Claims.AsNoTracking().SingleAsync(x => x.Id == claim);
        Assert.Equal(VerificationLevel.EmailVerified, c.CurrentLevel); Assert.NotNull(c.ExpiresAt);
    }

    [Fact]
    public async Task ExpiredToken_IsRejected()
    {
        using var h = new ClaimsHarness(); var (token, _) = await Start(h, "education", "me@alexu.edu.eg", new() { ["degree"] = "BSc" });
        h.Db.Clock.Advance(TimeSpan.FromHours(2));
        using var s = h.Scope();
        Assert.False((await ClaimsHarness.Get<EmailChallengeService>(s).ConsumeAsync(h.Owner, token)).Succeeded);
    }

    [Fact]
    public async Task StoredTokenIsAHash_NotTheRawValue()
    {
        using var h = new ClaimsHarness(); var (token, _) = await Start(h, "education", "me@alexu.edu.eg", new() { ["degree"] = "BSc" });
        using var s = h.Scope();
        var hash = await ClaimsHarness.Get<AppDbContext>(s).EmailChallenges.Select(e => e.TokenHash).SingleAsync();
        Assert.NotEqual(token, hash); Assert.Equal(64, hash.Length);
    }
}

public class RefereeFlowTests
{
    private static async Task<(string Token, Guid Claim, Guid Request)> Ask(ClaimsHarness h, string email = "boss@acme.test")
    {
        var claim = await h.NewClaim("employment", "Engineer", data: new() { ["jobTitle"] = "Engineer" });
        using var s = h.Scope();
        Assert.True((await ClaimsHarness.Get<IVerificationOrchestrator>(s).StartAsync(h.Owner, claim, VerificationMethod.Referee, new(RefereeName: "Pat Boss", RefereeEmail: email))).Succeeded);
        var link = h.Email.Sent.Last(m => m.TemplateKey == "referee-invitation").Data["Link"];
        var id = await ClaimsHarness.Get<AppDbContext>(s).RefereeRequests.Select(r => r.Id).SingleAsync();
        return (link[(link.LastIndexOf('/') + 1)..], claim, id);
    }

    [Fact]
    public async Task Confirm_VerifiesClaim_NotifiesOwner_TokenIsSingleUse()
    {
        using var h = new ClaimsHarness(); var (token, claim, _) = await Ask(h);
        using var s = h.Scope(); var svc = ClaimsHarness.Get<IRefereeService>(s);
        Assert.True((await svc.PreviewAsync(token)).Succeeded);                                                            // preview never consumes
        Assert.True((await svc.PreviewAsync(token)).Succeeded);
        Assert.True((await svc.RespondAsync(token, RefereeResponse.Confirmed, "I managed her", "203.0.113.9")).Succeeded);
        Assert.False((await svc.RespondAsync(token, RefereeResponse.Rejected, null, null)).Succeeded);
        Assert.False((await svc.PreviewAsync(token)).Succeeded);
        var db = ClaimsHarness.Get<AppDbContext>(s);
        Assert.Equal(VerificationLevel.RefereeConfirmed, (await db.Claims.AsNoTracking().SingleAsync(c => c.Id == claim)).CurrentLevel);
        Assert.Contains(h.Email.Sent, m => m.TemplateKey == "referee-response");
        var ipHash = await db.RefereeRequests.Select(r => r.ResponderIpHash).SingleAsync();
        Assert.DoesNotContain("203.0.113.9", ipHash); Assert.Equal(64, ipHash!.Length);
    }

    [Fact]
    public async Task Reject_FailsClaim() { using var h = new ClaimsHarness(); var (t, claim, _) = await Ask(h); using var s = h.Scope();
        await ClaimsHarness.Get<IRefereeService>(s).RespondAsync(t, RefereeResponse.Rejected, null, null);
        Assert.Equal(ClaimStatus.Failed, (await ClaimsHarness.Get<AppDbContext>(s).Claims.AsNoTracking().SingleAsync(c => c.Id == claim)).Status); }

    [Fact]
    public async Task ExpiredToken_IsRefused() { using var h = new ClaimsHarness(); var (t, _, _) = await Ask(h); h.Db.Clock.Advance(TimeSpan.FromDays(10)); using var s = h.Scope();
        Assert.False((await ClaimsHarness.Get<IRefereeService>(s).RespondAsync(t, RefereeResponse.Confirmed, null, null)).Succeeded); }

    [Fact]
    public async Task OwnEmail_AndDuplicate_AreRefused()
    {
        using var h = new ClaimsHarness(); var claim = await h.NewClaim("employment", "Engineer", data: new() { ["jobTitle"] = "Engineer" });
        using var s = h.Scope(); var o = ClaimsHarness.Get<IVerificationOrchestrator>(s);
        Assert.False((await o.StartAsync(h.Owner, claim, VerificationMethod.Referee, new(RefereeName: "Me", RefereeEmail: "owner@example.test"))).Succeeded);
        Assert.True((await o.StartAsync(h.Owner, claim, VerificationMethod.Referee, new(RefereeName: "Pat", RefereeEmail: "pat@acme.test"))).Succeeded);
        Assert.Equal(ErrorCodes.Conflict, (await o.StartAsync(h.Owner, claim, VerificationMethod.Referee, new(RefereeName: "Pat", RefereeEmail: "PAT@acme.test"))).ErrorCode);
    }

    [Fact]
    public async Task ResendIsLimitedToTwo_AndIssuesNewToken()
    {
        using var h = new ClaimsHarness(); var (token, _, req) = await Ask(h); using var s = h.Scope(); var svc = ClaimsHarness.Get<RefereeService>(s);
        Assert.True((await svc.ResendAsync(h.Owner, req)).Succeeded); Assert.True((await svc.ResendAsync(h.Owner, req)).Succeeded);
        Assert.False((await svc.ResendAsync(h.Owner, req)).Succeeded);
        Assert.False((await svc.PreviewAsync(token)).Succeeded);                                                          // old link no longer works
        Assert.Equal(ErrorCodes.NotFound, (await svc.ResendAsync(h.Other, req)).ErrorCode);
    }

    [Fact]
    public async Task Cancel_ClosesRequest_AndOnlyForOwner()
    {
        using var h = new ClaimsHarness(); var (token, _, req) = await Ask(h); using var s = h.Scope(); var svc = ClaimsHarness.Get<RefereeService>(s);
        Assert.Equal(ErrorCodes.NotFound, (await svc.CancelAsync(h.Other, req)).ErrorCode);
        Assert.True((await svc.CancelAsync(h.Owner, req)).Succeeded);
        Assert.False((await svc.PreviewAsync(token)).Succeeded);
    }
}
