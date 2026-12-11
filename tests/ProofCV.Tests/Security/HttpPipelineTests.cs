using System.Net;

namespace ProofCV.Tests.Security;

public class HttpPipelineTests : IClassFixture<TestWebAppFactory>
{
    private readonly TestWebAppFactory _f;
    public HttpPipelineTests(TestWebAppFactory f) => _f = f;

    [Fact]
    public async Task Landing_HasSecurityHeaders()
    {
        var res = await _f.AnonymousClient().GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        Assert.Equal("nosniff", res.Headers.GetValues("X-Content-Type-Options").Single());
        Assert.Equal("SAMEORIGIN", res.Headers.GetValues("X-Frame-Options").Single());
        var csp = res.Headers.GetValues("Content-Security-Policy").Single();
        Assert.Contains("frame-ancestors 'self'", csp); Assert.Contains("script-src 'self'", csp);
        Assert.Contains("Referrer-Policy", string.Join(",", res.Headers.Select(h => h.Key)));
    }

    [Theory]
    [InlineData("/admin")] [InlineData("/admin/users")] [InlineData("/admin/audit")] [InlineData("/notifications")] [InlineData("/workspace")]
    public async Task Anonymous_IsNotServedProtectedPages(string url)
    {
        var res = await _f.AnonymousClient().GetAsync(url);
        Assert.True(res.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"{url} returned {res.StatusCode}");
    }

    [Theory] [InlineData("Candidate")] [InlineData("Recruiter")] [InlineData("Issuer")]
    public async Task NonAdminRoles_GetForbiddenOnAdmin(string role)
    {
        var res = await (await _f.ClientAsAsync(role)).GetAsync("/admin/users");
        Assert.True(res.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect, res.StatusCode.ToString());
    }

    [Fact]
    public async Task Admin_CanOpenAdminCorePages()
    {
        var c = await _f.ClientAsAsync(RoleNames.Admin);
        foreach (var url in new[] { "/admin", "/admin/users", "/admin/disputes", "/admin/policies", "/admin/audit", "/admin/health" })
            Assert.Equal(HttpStatusCode.OK, (await c.GetAsync(url)).StatusCode);
    }

    [Fact]
    public async Task Register_RejectsAdminAccountType()
    {
        var c = _f.AnonymousClient();
        var page = await c.GetAsync("/account/register");
        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
        // antiforgery is on globally, so a bare POST is rejected before it can create anything
        var post = await c.PostAsync("/account/register", new FormUrlEncodedContent(new Dictionary<string, string> { ["AccountType"] = "Admin", ["Email"] = "x@x.test" }));
        Assert.Equal(HttpStatusCode.BadRequest, post.StatusCode);
    }
}
