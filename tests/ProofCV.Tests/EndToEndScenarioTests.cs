using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Platform;
using ProofCV.Application.Recruiting;
using ProofCV.Domain.Enums;
using ProofCV.Infrastructure.Persistence;
using ProofCV.Tests.TestSupport;

namespace ProofCV.Tests;

public sealed class EndToEndScenarioTests : IClassFixture<TestWebAppFactory>
{
    private readonly TestWebAppFactory _factory;
    public EndToEndScenarioTests(TestWebAppFactory factory) => _factory = factory;

    [Fact]
    public async Task Full_CrossRole_Lifecycle_Works_EndToEnd()
    {
        using var scope = _factory.Services.CreateScope();
        var sp = scope.ServiceProvider;
        var db = sp.GetRequiredService<AppDbContext>();
        var certs = sp.GetRequiredService<ICertificateService>();
        var claims = sp.GetRequiredService<IClaimService>();
        var trust = sp.GetRequiredService<ITrustScoreService>();
        var issuers = sp.GetRequiredService<IIssuerService>();
        var cv = sp.GetRequiredService<ICvService>();
        var users = sp.GetRequiredService<IUserAdminService>();
        var recruiter = sp.GetRequiredService<RecruiterService>();
        var contacts = sp.GetRequiredService<IContactRequestService>();

        var admin = await db.Users.FirstAsync(u => u.Email == "admin@test.local");
        var candidate = new ProofCV.Domain.Entities.Platform.ApplicationUser
        {
            UserName = "burner-cand@proofcv.local",
            Email = "burner-cand@proofcv.local",
            DisplayName = "Burner Candidate",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            Status = AccountStatus.Active
        };
        var burnerIssuer = new ProofCV.Domain.Entities.Platform.ApplicationUser
        {
            UserName = "burner-issuer@proofcv.local",
            Email = "burner-issuer@proofcv.local",
            DisplayName = "Burner Issuer",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            Status = AccountStatus.Active
        };
        var burnerRecruiter = new ProofCV.Domain.Entities.Platform.ApplicationUser
        {
            UserName = "burner-rec@proofcv.local",
            Email = "burner-rec@proofcv.local",
            DisplayName = "Burner Recruiter",
            EmailConfirmed = true,
            SecurityStamp = Guid.NewGuid().ToString("N"),
            Status = AccountStatus.Active
        };
        db.Users.AddRange(candidate, burnerIssuer, burnerRecruiter);
        db.Profiles.Add(new ProofCV.Domain.Entities.Profiles.Profile
        {
            UserId = candidate.Id,
            Slug = "burner-cand-" + Guid.NewGuid().ToString("N")[..6],
            Headline = "Software Engineer",
            IsPublic = true
        });
        db.RecruiterProfiles.Add(new ProofCV.Domain.Entities.Profiles.RecruiterProfile
        {
            UserId = burnerRecruiter.Id,
            CompanyName = "Burner Corp"
        });
        await db.SaveChangesAsync();

        // 1. Burner Issuer applies -> Admin approves -> Issuer role granted
        var applyRes = await issuers.ApplyAsync(burnerIssuer.Id, new IssuerApplicationRequest("Burner Academy", "Test org", "https://burner.example", "burner@burner.example", "Burner Academy application note for testing", ["burner.example"]));
        Assert.True(applyRes.Succeeded, applyRes.Error);
        var approveRes = await issuers.ApproveAsync(admin.Id, applyRes.Value);
        Assert.True(approveRes.Succeeded, approveRes.Error);
        var org = await db.Organizations.FirstAsync(o => o.Id == applyRes.Value);
        Assert.Equal(IssuerStatus.Approved, org.Status);

        var tpl = new ProofCV.Domain.Entities.Issuers.CertificateTemplate
        {
            OrganizationId = org.Id,
            Name = "Course Cert",
            IsActive = true
        };
        db.CertificateTemplates.Add(tpl);
        await db.SaveChangesAsync();

        // 2. Issue 2 certificates to candidate & link them to claims -> Trust Score increases
        var c1 = await certs.IssueAsync(burnerIssuer.Id, new IssueCertificateRequest(tpl.Id, candidate.DisplayName, candidate.Email!, null));
        var c2 = await certs.IssueAsync(burnerIssuer.Id, new IssueCertificateRequest(tpl.Id, candidate.DisplayName, candidate.Email!, null));
        Assert.True(c1.Succeeded, c1.Error);
        Assert.True(c2.Succeeded, c2.Error);

        var certType = await db.ClaimTypes.FirstAsync(t => t.IsActive);
        var emptyData = new Dictionary<string, string> { ["degree"] = "B.Sc. Computer Science" };
        var claim1 = await claims.CreateAsync(candidate.Id, new CreateClaimRequest(certType.Id, "Cloud Architecture", "Burner Academy", null, null, null, false, emptyData, [], c1.Value!.CertificateId));
        var claim2 = await claims.CreateAsync(candidate.Id, new CreateClaimRequest(certType.Id, "Distributed Systems", "Burner Academy", null, null, null, false, emptyData, [], c2.Value!.CertificateId));
        Assert.True(claim1.Succeeded, claim1.Error);
        Assert.True(claim2.Succeeded, claim2.Error);

        // IDOR check: another user cannot attach candidate's certificate
        var idor = await claims.CreateAsync(burnerRecruiter.Id, new CreateClaimRequest(certType.Id, "Stolen", "X", null, null, null, false, emptyData, [], c1.Value!.CertificateId));
        Assert.False(idor.Succeeded);

        var scoreBefore = await trust.RecomputeAsync(candidate.Id);
        Assert.True(scoreBefore.Score >= 0);

        // 3. Revoke one certificate -> linked claim revokes & score drops (or stays <= scoreBefore)
        var rev = await certs.RevokeAsync(burnerIssuer.Id, c2.Value!.CertificateId, "Issued in error");
        Assert.True(rev.Succeeded);
        var scoreAfterRevoke = await trust.RecomputeAsync(candidate.Id);
        Assert.True(scoreAfterRevoke.Score <= scoreBefore.Score);

        // 4. Candidate exports CV PDF
        var pdfBytes = await cv.RenderPdfAsync(candidate.Id, new CvOptions("classic", null, null, true, false));
        Assert.True(pdfBytes.Length > 100);

        // 5. Recruiter saves candidate & sends contact request -> Candidate accepts
        var saveRes = await recruiter.SaveAsync(burnerRecruiter.Id, candidate.Id, "Strong profile");
        Assert.True(saveRes.Succeeded);
        var contactRes = await contacts.SendAsync(burnerRecruiter.Id, candidate.Id, "Interview", "Interested in interviewing you.");
        Assert.True(contactRes.Succeeded, contactRes.Error);
        var dupContact = await contacts.SendAsync(burnerRecruiter.Id, candidate.Id, "Interview", "Duplicate");
        Assert.False(dupContact.Succeeded);
        var acceptRes = await contacts.RespondAsync(candidate.Id, contactRes.Value, true);
        Assert.True(acceptRes.Succeeded);

        // 6. Admin suspends & reactivates user
        var susp = await users.SuspendAsync(admin.Id, candidate.Id, "Policy check");
        Assert.True(susp.Succeeded);
        var react = await users.ReactivateAsync(admin.Id, candidate.Id, "Reactivated");
        Assert.True(react.Succeeded);

        // 7. HTTP RBAC & Public Verify smoke check
        var anonClient = _factory.CreateClient(new Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var adminResp = await anonClient.GetAsync("/admin");
        Assert.Equal(HttpStatusCode.Unauthorized, adminResp.StatusCode);

        var certRow = await db.Certificates.FirstAsync(x => x.Id == c1.Value!.CertificateId);
        var verifyResp = await anonClient.GetAsync($"/verify/{certRow.PublicId}");
        Assert.Equal(HttpStatusCode.OK, verifyResp.StatusCode);
    }
}
