using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProofCV.Application.Platform;
using ProofCV.Infrastructure.Identity;
using ProofCV.Infrastructure.Security;

namespace ProofCV.Tests.TestSupport;

// ======[ TestServices ]=========  real Identity + platform services over SQLite, fakes for the other agents' contracts
public sealed class TestServices : IDisposable
{
    public TestDb Db { get; } = new();
    public FakeCurrentUser Current { get; } = new();
    public ServiceProvider Provider { get; }

    public TestServices()
    {
        var s = new ServiceCollection();
        s.AddLogging(); s.AddMemoryCache(); s.AddHttpContextAccessor();
        s.AddSingleton<IClock>(Db.Clock);
        s.AddSingleton<ICurrentUser>(Current);
        s.AddDbContext<AppDbContext>(o => o.UseSqlite(Db.Connection));
        s.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        s.AddIdentityServices();
        s.AddScoped<IUserRoleService, UserRoleService>();
        s.AddScoped<IAuditLogger, AuditLogger>();
        s.AddScoped<IUserAdminService, UserAdminService>();
        s.AddScoped<INotificationQuery, NotificationQuery>();
        s.AddSingleton<ITokenService, TokenService>();
        s.AddScoped(_ => Substitute.For<IEmailSender>());
        s.AddScoped<INotificationService, NotificationService>();
        Provider = s.BuildServiceProvider();
        using var scope = Provider.CreateScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<ApplicationRole>>();
        foreach (var r in RoleNames.All) roles.CreateAsync(new ApplicationRole(r)).GetAwaiter().GetResult();
    }

    public async Task<ApplicationUser> AddUserAsync(IServiceScope scope, string email, params string[] roles)
    {
        var um = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var u = new ApplicationUser { UserName = email, Email = email, EmailConfirmed = true, DisplayName = email.Split('@')[0] };
        var r = await um.CreateAsync(u, "Str0ng-Passw0rd!");
        Assert.True(r.Succeeded, string.Join(",", r.Errors.Select(e => e.Code)));
        foreach (var role in roles) await um.AddToRoleAsync(u, role);
        return u;
    }

    public void Dispose() { Provider.Dispose(); Db.Dispose(); }
}
