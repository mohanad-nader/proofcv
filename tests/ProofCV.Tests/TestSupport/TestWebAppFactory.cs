using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ProofCV.Tests.TestSupport;

// ======[ TestAuthHandler ]=========  headers X-Test-User (guid) and X-Test-Roles (comma separated). No header = anonymous.
public sealed class TestAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> o, ILoggerFactory l, UrlEncoder e) : AuthenticationHandler<AuthenticationSchemeOptions>(o, l, e)
{
    public new const string Scheme = "Test";
    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue("X-Test-User", out var id)) return Task.FromResult(AuthenticateResult.NoResult());
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, id.ToString()), new(ClaimTypes.Name, "tester"), new(ClaimTypes.Email, "tester@example.test") };
        foreach (var r in (Request.Headers["X-Test-Roles"].ToString()).Split(',', StringSplitOptions.RemoveEmptyEntries)) claims.Add(new Claim(ClaimTypes.Role, r.Trim()));
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme)), Scheme);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

// ======[ TestWebAppFactory ]=========  file-based SQLite database, file email transport, header-driven authentication
public sealed class TestWebAppFactory : WebApplicationFactory<Program>
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "proofcv-test-" + Guid.NewGuid().ToString("N"));

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        Directory.CreateDirectory(_dir);
        builder.UseEnvironment("Development");
        builder.ConfigureAppConfiguration((_, cfg) => cfg.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Database:Provider"] = "Sqlite", ["Database:Strategy"] = "EnsureCreated",
            ["ConnectionStrings:Default"] = $"Data Source={Path.Combine(_dir, "test.db")}",
            ["Storage:Root"] = Path.Combine(_dir, "uploads"), ["Email:Mode"] = "File", ["Email:FileDirectory"] = Path.Combine(_dir, "emails"),
            ["Seed:AdminEmail"] = "admin@test.local", ["Seed:AdminPassword"] = "Test-Admin-Passw0rd!",
            ["Certificates:SigningKey"] = "test-signing-key", ["Security:IpSalt"] = "test-salt"
        }));
        builder.ConfigureServices(s => s.AddAuthentication(o => { o.DefaultAuthenticateScheme = TestAuthHandler.Scheme; o.DefaultChallengeScheme = TestAuthHandler.Scheme; })
            .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.Scheme, _ => { }));
    }

    // Inserts a user row (the suspended-user middleware looks the id up) and returns a client that authenticates as that user.
    public async Task<HttpClient> ClientAsAsync(params string[] roles)
    {
        var id = Guid.CreateVersion7();
        using (var scope = Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            db.Users.Add(new ApplicationUser { Id = id, UserName = $"{id:N}@test.local", Email = $"{id:N}@test.local", DisplayName = "Tester", EmailConfirmed = true });
            await db.SaveChangesAsync();
        }
        var c = CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        c.DefaultRequestHeaders.Add("X-Test-User", id.ToString());
        c.DefaultRequestHeaders.Add("X-Test-Roles", string.Join(",", roles));
        return c;
    }

    public HttpClient AnonymousClient() => CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        try { Directory.Delete(_dir, true); } catch (IOException) { /* sqlite file may still be locked; temp folder is disposable */ }
    }
}
