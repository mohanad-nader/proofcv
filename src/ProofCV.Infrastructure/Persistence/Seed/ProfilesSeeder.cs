using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Platform;
using ProofCV.Domain.Entities.Profiles;

namespace ProofCV.Infrastructure.Persistence.Seed;

// ======[ Order 40: backfill profiles, demo candidate and recruiter ]=========
public sealed class ProfilesSeeder : IModuleSeeder
{
    public int Order => 40;
    public const string DemoSlug = "demo-candidate";

    public async Task SeedAsync(IServiceProvider sp, CancellationToken ct)
    {
        var db = sp.GetRequiredService<IAppDbContext>();
        var cfg = sp.GetRequiredService<IConfiguration>();
        var profiles = sp.GetRequiredService<IProfileService>();

        if (cfg.GetValue<bool>("Seed:DemoData"))
        {
            var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
            var password = cfg["Seed:DemoPassword"];
            if (!string.IsNullOrWhiteSpace(password))
            {
                var cand = await EnsureUserAsync(users, "candidate@proofcv.local", "Demo Candidate", RoleNames.Candidate, password);
                var rec = await EnsureUserAsync(users, "recruiter@proofcv.local", "Demo Recruiter", RoleNames.Recruiter, password);
                await profiles.EnsureProfileAsync(cand.Id, cand.DisplayName, ct);
                var p = await db.Profiles.FirstAsync(x => x.UserId == cand.Id, ct);
                if (p.Slug != DemoSlug && !await db.Profiles.AnyAsync(x => x.Slug == DemoSlug, ct)) p.Slug = DemoSlug;
                if (string.IsNullOrWhiteSpace(p.Headline))
                {
                    p.Headline = "Junior full-stack developer"; p.Summary = "Demo profile used in the ProofCV walkthrough."; p.Location = "Alexandria, Egypt"; p.IsPublic = true;
                }
                if (!await db.RecruiterProfiles.AnyAsync(r => r.UserId == rec.Id, ct))
                    db.RecruiterProfiles.Add(new RecruiterProfile { UserId = rec.Id, CompanyName = "Demo Talent Co.", CompanyWebsite = "https://example.com", JobTitle = "Technical recruiter" });
                await db.SaveChangesAsync(ct);
            }
        }

        // Backfill for users created before this module existed
        var missing = await db.Users.AsNoTracking().Where(u => !db.Profiles.Any(p => p.UserId == u.Id)).Select(u => new { u.Id, u.DisplayName }).ToListAsync(ct);
        foreach (var u in missing) await profiles.EnsureProfileAsync(u.Id, u.DisplayName, ct);
    }

    private static async Task<ApplicationUser> EnsureUserAsync(UserManager<ApplicationUser> users, string email, string name, string role, string password)
    {
        var user = await users.FindByEmailAsync(email);
        if (user is null)
        {
            user = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = name };
            var created = await users.CreateAsync(user, password);
            if (!created.Succeeded) throw new InvalidOperationException("Could not create demo user: " + string.Join("; ", created.Errors.Select(e => e.Code)));
        }
        if (!await users.IsInRoleAsync(user, role)) await users.AddToRoleAsync(user, role);
        return user;
    }
}
