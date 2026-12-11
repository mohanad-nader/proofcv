using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using ProofCV.Domain.Entities.Issuers;

namespace ProofCV.Tests.Integration;

// ======[ Cross-module checks for the merged A+B+C+D app ]=========  real services, SQLite file db, header-driven auth
public class CrossModuleTests : IClassFixture<TestWebAppFactory>
{
    private readonly TestWebAppFactory _f;
    public CrossModuleTests(TestWebAppFactory f) => _f = f;

    private static async Task<ApplicationUser> NewUserAsync(IServiceScope scope, string email, params string[] roles)
    {
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = email.Split('@')[0] };
        var r = await um.CreateAsync(u, "Str0ng-Passw0rd!");
        Assert.True(r.Succeeded, string.Join(",", r.Errors.Select(e => e.Code)));
        foreach (var role in roles) await um.AddToRoleAsync(u, role);
        return u;
    }

    // ======[ Composition: no stub survives, all five strategies are present ]=========
    [Fact]
    public void RealModulesReplaceEveryStub()
    {
        using var scope = _f.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var contracts = new[]
        {
            typeof(IClaimService), typeof(IClaimPublicQuery), typeof(IVerificationOrchestrator), typeof(IVerificationRecorder),
            typeof(IRefereeService), typeof(ITrustScoreService), typeof(IScoreWeightService), typeof(IIssuerService),
            typeof(ICertificateService), typeof(ICertificatePublicQuery), typeof(IExternalAccountService), typeof(IProfileService),
            typeof(IPublicProfileQuery), typeof(ICvService), typeof(ICandidateSearchService), typeof(IContactRequestService)
        };
        var stubs = contracts.Where(c => sp.GetRequiredService(c).GetType().Namespace == "ProofCV.Infrastructure.Stubs").Select(c => c.Name).ToList();
        Assert.True(stubs.Count == 0, "Still resolved to a stub: " + string.Join(", ", stubs));
    }

    [Fact]
    public void EveryVerificationMethod_HasExactlyOneStrategy()
    {
        using var scope = _f.Services.CreateScope();
        var methods = scope.ServiceProvider.GetServices<IVerificationStrategy>().Select(s => s.Method).ToList();
        foreach (var m in new[] { VerificationMethod.LinkCheck, VerificationMethod.Email, VerificationMethod.Referee, VerificationMethod.ExternalApi, VerificationMethod.IssuerRecord })
            Assert.Single(methods, x => x == m);
    }

    // ======[ E2E-5 / E2E-6: issue, claim, verify, revoke ]=========
    [Fact]
    public async Task IssuedCertificate_VerifiesClaim_ThenRevocationFlipsClaimAndKeepsHistory()
    {
        using var scope = _f.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var admin = await NewUserAsync(scope, $"adm{tag}@x.test", RoleNames.Admin);
        var issuerUser = await NewUserAsync(scope, $"iss{tag}@x.test");
        var candidate = await NewUserAsync(scope, $"cand{tag}@x.test", RoleNames.Candidate);

        // issuer applies, admin approves
        var issuers = sp.GetRequiredService<IIssuerService>();
        var applied = await issuers.ApplyAsync(issuerUser.Id, new IssuerApplicationRequest($"Org {tag}", "Courses", "https://org.example", issuerUser.Email!, "We issue course certificates for learners.", [$"org{tag}.example"]));
        Assert.True(applied.Succeeded, applied.Error);
        var approved = await issuers.ApproveAsync(admin.Id, applied.Value);
        Assert.True(approved.Succeeded, approved.Error);
        Assert.True(await db.UserRoles.AnyAsync(r => r.UserId == issuerUser.Id), "Issuer role not granted");

        // template + issue
        var tpl = new CertificateTemplate { OrganizationId = applied.Value, Name = "Course", TitleText = "Course {{CertificateTitle}}", BodyText = "Awarded to {{RecipientName}} by {{OrganizationName}} on {{IssueDate}}.", IsActive = true };
        db.CertificateTemplates.Add(tpl); await db.SaveChangesAsync();
        var certs = sp.GetRequiredService<ICertificateService>();
        var issued = await certs.IssueAsync(issuerUser.Id, new IssueCertificateRequest(tpl.Id, "Cand Name", candidate.Email!, null));
        Assert.True(issued.Succeeded, issued.Error);

        // candidate claims it, adds a training claim linked to it, starts IssuerRecord verification
        var claimed = await certs.ClaimForCandidateAsync(candidate.Id, issued.Value!.PublicId);
        Assert.True(claimed.Succeeded, claimed.Error);
        var types = await sp.GetRequiredService<IClaimService>().GetTypesAsync();
        var trainingId = types.Single(t => t.Key == "training").Id;
        var created = await sp.GetRequiredService<IClaimService>().CreateAsync(candidate.Id,
            new CreateClaimRequest(trainingId, "Cloud course", $"Org {tag}", null, null, null, false, null, null, claimed.Value));
        Assert.True(created.Succeeded, created.Error);
        var started = await sp.GetRequiredService<IVerificationOrchestrator>().StartAsync(candidate.Id, created.Value, VerificationMethod.IssuerRecord, new VerificationInput(CertificatePublicId: issued.Value.PublicId));
        Assert.True(started.Succeeded, started.Error);

        var claim = await db.Claims.AsNoTracking().SingleAsync(c => c.Id == created.Value);
        Assert.Equal(ClaimStatus.Verified, claim.Status);
        Assert.Equal(VerificationLevel.IssuerVerified, claim.CurrentLevel);

        // revoke: claim becomes Revoked, original success row stays
        var revoked = await certs.RevokeAsync(issuerUser.Id, issued.Value.CertificateId, "Issued in error");
        Assert.True(revoked.Succeeded, revoked.Error);
        db.ChangeTracker.Clear();
        claim = await db.Claims.AsNoTracking().SingleAsync(c => c.Id == created.Value);
        Assert.Equal(ClaimStatus.Revoked, claim.Status);
        var attempts = await db.VerificationAttempts.AsNoTracking().Where(a => a.ClaimId == created.Value).ToListAsync();
        Assert.Contains(attempts, a => a.Outcome == AttemptOutcome.Succeeded && a.Method == VerificationMethod.IssuerRecord);
        Assert.Contains(attempts, a => a.Outcome == AttemptOutcome.Revoked);
        Assert.True(await db.AuditLogEntries.AnyAsync(a => a.Action == AuditActions.CertificateRevoked && a.TargetId == issued.Value.CertificateId.ToString()));
        Assert.True(await db.AuditLogEntries.AnyAsync(a => a.Action == AuditActions.ClaimStatusChanged && a.TargetId == created.Value.ToString()));

        // public verification page shows the revoked state, without the recipient email
        var res = await _f.AnonymousClient().GetAsync("/verify/" + issued.Value.PublicId);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains("Revoked", html);
        Assert.DoesNotContain(candidate.Email!, html);
    }

    // ======[ E2E-7: public profile shows public claims only, unpublish gives 404 ]=========
    [Fact]
    public async Task PublicProfile_ShowsOnlyPublicClaims_AndUnpublishGives404()
    {
        using var scope = _f.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var tag = Guid.NewGuid().ToString("N")[..8];
        var user = await NewUserAsync(scope, $"pub{tag}@x.test", RoleNames.Candidate);
        var profiles = sp.GetRequiredService<IProfileService>();
        await profiles.EnsureProfileAsync(user.Id, "Public Person");
        var profile = await db.Profiles.SingleAsync(p => p.UserId == user.Id);
        profile.Headline = "Software engineer"; await db.SaveChangesAsync();
        Assert.True((await profiles.SetPublicAsync(user.Id, true)).Succeeded);

        var claims = sp.GetRequiredService<IClaimService>();
        var typeId = (await claims.GetTypesAsync()).Single(t => t.Key == "skill").Id;
        var pub = await claims.CreateAsync(user.Id, new CreateClaimRequest(typeId, $"PublicSkill{tag}", null, null, null, null, false, null, null));
        var priv = await claims.CreateAsync(user.Id, new CreateClaimRequest(typeId, $"PrivateSkill{tag}", null, null, null, null, false, null, null));
        Assert.True(pub.Succeeded && priv.Succeeded);
        Assert.True((await claims.SetVisibilityAsync(user.Id, pub.Value, true)).Succeeded);

        var client = _f.AnonymousClient();
        var res = await client.GetAsync("/p/" + profile.Slug);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
        var html = await res.Content.ReadAsStringAsync();
        Assert.Contains($"PublicSkill{tag}", html);
        Assert.DoesNotContain($"PrivateSkill{tag}", html);
        Assert.DoesNotContain(user.Email!, html);

        Assert.True((await profiles.SetPublicAsync(user.Id, false)).Succeeded);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/p/" + profile.Slug)).StatusCode);
    }

    // ======[ E2E-12: authorization sweep over the merged route map ]=========
    [Theory]
    [InlineData("/candidate")] [InlineData("/candidate/claims")] [InlineData("/candidate/referees")] [InlineData("/candidate/trust-score")]
    [InlineData("/candidate/profile")] [InlineData("/candidate/cv")] [InlineData("/candidate/contact-requests")]
    [InlineData("/candidate/certificates")] [InlineData("/candidate/connections")]
    [InlineData("/issuer")] [InlineData("/issuer/templates")] [InlineData("/issuer/certificates")] [InlineData("/issuer/recipients")]
    [InlineData("/recruiter")] [InlineData("/recruiter/search")] [InlineData("/recruiter/saved")] [InlineData("/recruiter/contact-requests")] [InlineData("/recruiter/company")]
    [InlineData("/admin")] [InlineData("/admin/issuers")] [InlineData("/admin/score-weights")] [InlineData("/admin/providers")] [InlineData("/admin/email-domains")]
    public async Task ProtectedRoutes_RejectAnonymous(string url)
    {
        var res = await _f.AnonymousClient().GetAsync(url);
        Assert.True(res.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden, $"{url} returned {res.StatusCode}");
    }

    [Theory]
    [InlineData("/", "Candidate")] [InlineData("/how-verification-works", "Candidate")] [InlineData("/privacy", "Candidate")] [InlineData("/terms", "Candidate")]
    public async Task PublicPages_RenderForAnonymous(string url, string _)
    {
        var res = await _f.AnonymousClient().GetAsync(url);
        Assert.Equal(HttpStatusCode.OK, res.StatusCode);
    }

    [Theory]
    [InlineData("/recruiter/search", "Candidate")] [InlineData("/candidate/claims", "Recruiter")] [InlineData("/issuer/certificates", "Candidate")]
    [InlineData("/admin/score-weights", "Candidate")] [InlineData("/admin/issuers", "Recruiter")] [InlineData("/candidate/connections", "Recruiter")]
    public async Task WrongRole_IsRefused(string url, string role)
    {
        var res = await (await _f.ClientAsAsync(role)).GetAsync(url);
        Assert.True(res.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.Redirect, $"{url} as {role} returned {res.StatusCode}");
    }

    // ======[ Every merged area page opens for its own role without a 500 ]=========
    [Theory]
    [InlineData("/candidate", "Candidate")] [InlineData("/candidate/claims", "Candidate")] [InlineData("/candidate/trust-score", "Candidate")]
    [InlineData("/candidate/profile", "Candidate")] [InlineData("/candidate/cv", "Candidate")] [InlineData("/candidate/contact-requests", "Candidate")]
    [InlineData("/candidate/certificates", "Candidate")] [InlineData("/candidate/connections", "Candidate")]
    [InlineData("/recruiter/company", "Recruiter")] [InlineData("/admin/issuers", "Admin")] [InlineData("/admin/score-weights", "Admin")]
    [InlineData("/admin/providers", "Admin")] [InlineData("/admin/email-domains", "Admin")]
    public async Task OwnRolePages_DoNotFail(string url, string role)
    {
        var res = await (await _f.ClientAsAsync(role)).GetAsync(url);
        Assert.True((int)res.StatusCode < 500, $"{url} as {role} returned {res.StatusCode}");
    }
}
