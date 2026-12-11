using Microsoft.AspNetCore.HttpOverrides;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Platform;
using ProofCV.Infrastructure.Email;
using ProofCV.Infrastructure.Files;
using ProofCV.Infrastructure.Identity;
using ProofCV.Infrastructure.Persistence;
using ProofCV.Infrastructure.Persistence.Seed;
using ProofCV.Infrastructure.Qr;
using ProofCV.Infrastructure.Security;
using ProofCV.Infrastructure.Time;

namespace ProofCV.Web.Composition;

// ======[ PlatformModule ]=========  Agent A. Everything platform-level is registered here.
public static class PlatformModule
{
    public static IServiceCollection AddPlatformCore(this IServiceCollection s, IConfiguration cfg)
    {
        // ======[ Database ]=========
        // Database:Provider = SqlServer (default) or Sqlite (WebApplicationFactory tests, see docs/CONTRIBUTING.md)
        s.AddDbContext<AppDbContext>(o =>
        {
            var cs = cfg.GetConnectionString("Default");
            if (string.Equals(cfg["Database:Provider"], "Sqlite", StringComparison.OrdinalIgnoreCase)) o.UseSqlite(cs, x => x.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
            else o.UseSqlServer(cs, x => x.UseQuerySplittingBehavior(QuerySplittingBehavior.SplitQuery));
        });
        s.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());
        s.AddSingleton<IClock, SystemClock>();
        s.AddScoped<ICurrentUser, CurrentUser>();

        // ======[ Identity, authorization, rate limits ]=========
        s.AddIdentityServices();
        s.AddRateLimitPolicies();
        s.Configure<ForwardedHeadersOptions>(o =>
        {
            o.ForwardedHeaders = ForwardedHeaders.None;
            var networks = cfg.GetSection("Proxy:KnownNetworks").Get<string[]>() ?? [];
            if (networks.Length == 0) return;                            // no proxy configured: never trust X-Forwarded-For
            o.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
            o.KnownIPNetworks.Clear(); o.KnownProxies.Clear();
            foreach (var n in networks)
            {
                var parts = n.Split('/');
                o.KnownIPNetworks.Add(new System.Net.IPNetwork(System.Net.IPAddress.Parse(parts[0]), parts.Length > 1 ? int.Parse(parts[1]) : 32));
            }
        });

        // ======[ Platform services ]=========
        s.AddScoped<IAuditLogger, AuditLogger>();
        s.AddScoped<INotificationService, NotificationService>();
        s.AddScoped<INotificationQuery, NotificationQuery>();
        s.AddScoped<IPlatformPolicy, PlatformPolicyService>();
        s.AddScoped<IDisputeService, DisputeService>();
        s.AddScoped<DisputeResolutionService>();
        s.AddScoped<DisputeQueries>();
        s.AddScoped<IUserAdminService, UserAdminService>();
        s.AddScoped<IUserRoleService, UserRoleService>();
        s.AddScoped<IJobRunLogger, JobRunLogger>();
        s.AddScoped<AdminQueries>();
        s.AddScoped<WorkspaceResolver>();

        // ======[ Email pipeline ]=========
        s.AddScoped<IEmailSender, OutboxEmailSender>();
        s.AddSingleton<EmailTemplateRenderer>();
        s.AddSingleton<ISmtpTransport>(sp => string.Equals(cfg["Email:Mode"], "Smtp", StringComparison.OrdinalIgnoreCase)
            ? ActivatorUtilities.CreateInstance<MailKitTransport>(sp)
            : ActivatorUtilities.CreateInstance<FileEmailTransport>(sp));
        s.AddScoped<EmailDispatcher>();
        s.AddHostedService<EmailDispatchJob>();

        // ======[ Tokens, files, QR ]=========
        s.AddSingleton<ITokenService, TokenService>();
        s.AddScoped<IFileStorage, LocalFileStorage>();
        s.AddSingleton<IQrCodeService, QrCodeService>();

        s.AddScoped<IModuleSeeder, PlatformSeeder>();
        return s;
    }
}
