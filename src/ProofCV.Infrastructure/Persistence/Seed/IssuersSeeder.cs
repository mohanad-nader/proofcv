using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Issuers;
using ProofCV.Domain.Entities.Platform;
using ProofCV.Domain.Enums;
namespace ProofCV.Infrastructure.Persistence.Seed;

// ======[ IssuersSeeder ]=========  order 30, only when Seed:DemoData is true
public sealed class IssuersSeeder : IModuleSeeder
{
    public int Order => 30;
    public const string DemoIssuerEmail = "issuer@demo-academy.example";

    public async Task SeedAsync(IServiceProvider sp, CancellationToken ct)
    {
        var cfg = sp.GetRequiredService<IConfiguration>();
        if (!cfg.GetValue("Seed:DemoData", false)) return;
        var password = cfg["Seed:DemoPassword"];
        if (string.IsNullOrWhiteSpace(password)) return;                                  // no shared demo password configured, nothing to create
        var db = sp.GetRequiredService<IAppDbContext>(); var clock = sp.GetRequiredService<IClock>(); var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        if (await db.Organizations.AnyAsync(o => o.Name == "Demo Academy", ct)) return;   // idempotent

        var owner = await users.FindByEmailAsync(DemoIssuerEmail);
        if (owner is null)
        {
            owner = new ApplicationUser { UserName = DemoIssuerEmail, Email = DemoIssuerEmail, EmailConfirmed = true, DisplayName = "Demo Academy Issuer" };
            if (!(await users.CreateAsync(owner, password)).Succeeded) return;
        }
        if (!await users.IsInRoleAsync(owner, RoleNames.Issuer)) await users.AddToRoleAsync(owner, RoleNames.Issuer);

        var org = new Organization
        {
            Name = "Demo Academy", Description = "Sample organization used for demos.", Website = "https://demo-academy.example", ContactEmail = DemoIssuerEmail,
            Status = IssuerStatus.Approved, ApplicationNote = "Seeded demo organization.", ReviewedAt = clock.UtcNow, ReviewNote = null
        };
        org.Domains.Add(new OrganizationDomain { Domain = "demo-academy.example" });
        org.Members.Add(new OrganizationMember { UserId = owner.Id, IsOwner = true, AddedAt = clock.UtcNow });
        db.Organizations.Add(org);
        db.CertificateTemplates.Add(new CertificateTemplate
        {
            OrganizationId = org.Id, Name = "Course completion", TitleText = "Certificate of Completion: {{CertificateTitle}}",
            BodyText = "This certifies that {{RecipientName}} completed the course on {{IssueDate}}. Issued by {{OrganizationName}}.", ValidityMonths = 24, AccentColor = "#9A3836"
        });
        await db.SaveChangesAsync(ct);
    }
}
