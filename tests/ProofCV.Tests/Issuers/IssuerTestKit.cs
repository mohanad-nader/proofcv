using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using NSubstitute;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
using ProofCV.Domain.Entities.Claims;
using ProofCV.Domain.Entities.Issuers;
using ProofCV.Domain.Entities.Platform;
using ProofCV.Domain.Enums;
using ProofCV.Infrastructure.Persistence;
namespace ProofCV.Tests.Issuers;

public sealed class KitClock : IClock { public DateTime UtcNow { get; set; } = new(2026, 6, 1, 12, 0, 0, DateTimeKind.Utc); }

// ======[ IssuerTestKit ]=========  SQLite in-memory database plus substitutes for the platform services
public sealed class IssuerTestKit : IDisposable
{
    private readonly SqliteConnection _conn = new("DataSource=:memory:");
    public AppDbContext Db { get; }
    public KitClock Clock { get; } = new();
    public IConfiguration Cfg { get; }
    public CertificateSigner Signer { get; }
    public IAuditLogger Audit { get; } = Substitute.For<IAuditLogger>();
    public INotificationService Notify { get; } = Substitute.For<INotificationService>();
    public IEmailSender Email { get; } = Substitute.For<IEmailSender>();
    public IVerificationRecorder Recorder { get; } = Substitute.For<IVerificationRecorder>();

    public IssuerTestKit()
    {
        _conn.Open();
        Db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options, Clock);
        Db.Database.EnsureCreated();
        Cfg = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Certificates:SigningKey"] = "unit-test-signing-key-123456", ["App:PublicBaseUrl"] = "https://pcv.test",
            ["Integrations:Codeforces:ChallengeProblem"] = "4A", ["Integrations:Codeforces:ChallengeMinutes"] = "20"
        }).Build();
        Signer = new CertificateSigner(Cfg);
    }

    public CertificateService Certs() => new(Db, Clock, Signer, Audit, Notify, Email, Recorder, Cfg);

    public ApplicationUser AddUser(string email, bool confirmed = true)
    {
        var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = confirmed, DisplayName = email.Split('@')[0] };
        Db.Users.Add(u); Db.SaveChanges(); return u;
    }

    public (ApplicationUser User, Organization Org) AddIssuer(string email, string orgName, IssuerStatus status = IssuerStatus.Approved)
    {
        var u = AddUser(email);
        var o = new Organization { Name = orgName, ContactEmail = email, Status = status };
        o.Members.Add(new OrganizationMember { UserId = u.Id, IsOwner = true, AddedAt = Clock.UtcNow });
        Db.Organizations.Add(o); Db.SaveChanges(); return (u, o);
    }

    public CertificateTemplate AddTemplate(Guid orgId, int? validityMonths = null, bool active = true)
    {
        var t = new CertificateTemplate { OrganizationId = orgId, Name = "Course", TitleText = "Certificate: {{CertificateTitle}}", BodyText = "Awarded to {{RecipientName}} by {{OrganizationName}} on {{IssueDate}}.", ValidityMonths = validityMonths, IsActive = active };
        Db.CertificateTemplates.Add(t); Db.SaveChanges(); return t;
    }

    public async Task<Certificate> IssueAsync(ApplicationUser issuer, CertificateTemplate tpl, string email = "student@x.test", DateTime? expires = null)
    {
        var r = await Certs().IssueAsync(issuer.Id, new IssueCertificateRequest(tpl.Id, "Student Name", email, expires));
        Assert.True(r.Succeeded, r.Error);
        return await Db.Certificates.FirstAsync(c => c.Id == r.Value!.CertificateId);
    }

    public Claim AddClaim(Guid ownerId, string typeKey = "competitive")
    {
        var type = Db.ClaimTypes.FirstOrDefault(t => t.Key == typeKey) ?? Db.ClaimTypes.Add(new ClaimType { Key = typeKey, DisplayName = typeKey, Icon = "x", AllowedMethods = VerificationMethod.SelfClaimed | VerificationMethod.ExternalApi }).Entity;
        Db.SaveChanges();
        var c = new Claim { OwnerId = ownerId, ClaimTypeId = type.Id, Title = "Claim" };
        Db.Claims.Add(c); Db.SaveChanges(); return c;
    }

    public void Dispose() { Db.Dispose(); _conn.Dispose(); }
}
