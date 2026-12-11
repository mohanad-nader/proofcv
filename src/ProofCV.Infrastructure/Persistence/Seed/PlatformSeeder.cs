using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ProofCV.Infrastructure.Persistence.Seed;

// ======[ PlatformSeeder ]=========  order 10: roles, first admin (only if none exists), default policy row. Idempotent.
public sealed class PlatformSeeder : IModuleSeeder
{
    public int Order => 10;

    public async Task SeedAsync(IServiceProvider sp, CancellationToken ct)
    {
        var roles = sp.GetRequiredService<RoleManager<ApplicationRole>>();
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();
        var cfg = sp.GetRequiredService<IConfiguration>();
        var log = sp.GetRequiredService<ILogger<PlatformSeeder>>();
        var db = sp.GetRequiredService<IAppDbContext>();

        foreach (var name in RoleNames.All)
            if (!await roles.RoleExistsAsync(name)) await roles.CreateAsync(new ApplicationRole(name));

        var email = cfg["Seed:AdminEmail"]?.Trim().ToLowerInvariant(); var password = cfg["Seed:AdminPassword"];
        if (!string.IsNullOrWhiteSpace(email) && !string.IsNullOrWhiteSpace(password) && (await users.GetUsersInRoleAsync(RoleNames.Admin)).Count == 0)
        {
            var admin = await users.FindByEmailAsync(email);
            if (admin is null)
            {
                admin = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = "Administrator", Status = AccountStatus.Active };
                var created = await users.CreateAsync(admin, password);
                if (!created.Succeeded) { log.LogError("Seeding the admin failed: {Errors}", string.Join("; ", created.Errors.Select(e => e.Code))); return; }
            }
            await users.AddToRoleAsync(admin, RoleNames.Admin);
        }

        if (!await db.PlatformSettings.AnyAsync(s => s.Key == Application.Platform.PlatformPolicyService.SettingKey, ct))
            await sp.GetRequiredService<IPlatformPolicy>().SaveAsync(new PolicyValues(), ct);
    }
}
