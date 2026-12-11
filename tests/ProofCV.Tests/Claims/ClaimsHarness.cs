using System.Net;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProofCV.Application.Claims;
using ProofCV.Application.Platform;
using ProofCV.Application.Referee;
using ProofCV.Application.TrustScore;
using ProofCV.Application.Verification;
using ProofCV.Application.Verification.Strategies;
using ProofCV.Infrastructure.Persistence.Seed;
using ProofCV.Infrastructure.Security;

namespace ProofCV.Tests.Claims;

public sealed class CapturingEmailSender : IEmailSender
{
    public List<EmailMessage> Sent { get; } = [];
    public Task EnqueueAsync(EmailMessage m, CancellationToken ct = default) { Sent.Add(m); return Task.CompletedTask; }
}

public sealed class MemoryFileStorage : IFileStorage
{
    public Dictionary<string, byte[]> Files { get; } = [];
    public async Task<StoredFile> SaveAsync(Stream content, string originalName, string contentType, string container, CancellationToken ct = default)
    { using var ms = new MemoryStream(); await content.CopyToAsync(ms, ct); var p = $"{container}/{Guid.NewGuid():N}"; Files[p] = ms.ToArray(); return new(p, originalName, contentType, ms.Length, "00"); }
    public Task<Stream?> OpenReadAsync(string p, CancellationToken ct = default) => Task.FromResult<Stream?>(Files.TryGetValue(p, out var b) ? new MemoryStream(b) : null);
    public Task DeleteAsync(string p, CancellationToken ct = default) { Files.Remove(p); return Task.CompletedTask; }
}

public sealed class FakeHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
{
    public List<Uri> Requests { get; } = [];
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) { Requests.Add(request.RequestUri!); return Task.FromResult(respond(request)); }
}

// ======[ ClaimsHarness ]=========  real B services over SQLite; fakes for e-mail, files and HTTP
public sealed class ClaimsHarness : IDisposable
{
    public TestDb Db { get; } = new();
    public CapturingEmailSender Email { get; } = new();
    public MemoryFileStorage Files { get; } = new();
    public FakeHandler Http { get; set; } = new(_ => new HttpResponseMessage(HttpStatusCode.OK));
    public ServiceProvider Provider { get; private set; } = null!;
    public Guid Owner { get; } = Guid.NewGuid();
    public Guid Other { get; } = Guid.NewGuid();

    public ClaimsHarness(Func<HttpRequestMessage, HttpResponseMessage>? http = null)
    {
        if (http is not null) Http = new FakeHandler(http);
        var s = new ServiceCollection();
        s.AddLogging(); s.AddMemoryCache();
        s.AddSingleton<IClock>(Db.Clock); s.AddSingleton<ICurrentUser>(new FakeCurrentUser());
        s.AddSingleton<IConfiguration>(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["App:PublicBaseUrl"] = "https://test.local", ["Security:IpSalt"] = "salt" }).Build());
        s.AddDbContext<AppDbContext>(o => o.UseSqlite(Db.Connection)); s.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        s.AddScoped<IAuditLogger, AuditLogger>(); s.AddScoped<INotificationService, NotificationService>(); s.AddScoped<IPlatformPolicy, PlatformPolicyService>();
        s.AddSingleton<IEmailSender>(Email); s.AddSingleton<IFileStorage>(Files); s.AddSingleton<ITokenService, TokenService>();
        s.AddScoped<IClaimService, ClaimService>(); s.AddScoped<ClaimQueries>(); s.AddScoped<IClaimPublicQuery, ClaimPublicQuery>();
        s.AddScoped<EvidenceService>(); s.AddScoped<IVerificationRecorder, VerificationRecorder>(); s.AddScoped<IVerificationOrchestrator, VerificationOrchestrator>();
        s.AddScoped<IVerificationStrategy, EmailStrategy>(); s.AddScoped<RefereeStrategy>(); s.AddScoped<IVerificationStrategy>(sp => sp.GetRequiredService<RefereeStrategy>());
        s.AddScoped<IVerificationStrategy, LinkCheckStrategy>();
        s.AddSingleton<IHttpClientFactory>(new FakeFactory(this));
        s.AddScoped<EmailChallengeService>(); s.AddScoped<RefereeService>(); s.AddScoped<IRefereeService>(sp => sp.GetRequiredService<RefereeService>());
        s.AddScoped<ITrustScoreService, TrustScoreService>(); s.AddScoped<IScoreWeightService, ScoreWeightService>();
        Provider = s.BuildServiceProvider();

        using var scope = Provider.CreateScope();
        new ClaimsSeeder().SeedAsync(scope.ServiceProvider, default).GetAwaiter().GetResult();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        foreach (var (id, mail) in new[] { (Owner, "owner@example.test"), (Other, "other@example.test") })
            db.Users.Add(new ApplicationUser { Id = id, UserName = mail, Email = mail, DisplayName = mail.Split('@')[0], EmailConfirmed = true });
        db.SaveChanges();
    }

    private sealed class FakeFactory(ClaimsHarness h) : IHttpClientFactory { public HttpClient CreateClient(string name) => new(h.Http, disposeHandler: false); }

    public IServiceScope Scope() => Provider.CreateScope();
    public static T Get<T>(IServiceScope s) where T : notnull => s.ServiceProvider.GetRequiredService<T>();

    public async Task<int> TypeId(string key) { using var s = Scope(); return await Get<AppDbContext>(s).ClaimTypes.Where(t => t.Key == key).Select(t => t.Id).FirstAsync(); }

    public async Task<Guid> NewClaim(string typeKey = "training", string title = "Cloud course", Guid? owner = null, Dictionary<string, string>? data = null)
    {
        using var s = Scope();
        var res = await Get<IClaimService>(s).CreateAsync(owner ?? Owner, new CreateClaimRequest(await TypeId(typeKey), title, "Org", "Desc", null, null, false, data, ["C#"]));
        Assert.True(res.Succeeded, res.Error); return res.Value;
    }

    public void Dispose() { Provider.Dispose(); Db.Dispose(); }
}
