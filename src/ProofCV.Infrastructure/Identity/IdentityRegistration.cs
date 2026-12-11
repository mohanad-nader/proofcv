using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using ProofCV.Infrastructure.Persistence;

namespace ProofCV.Infrastructure.Identity;

// ======[ IdentityRegistration ]=========
public static class IdentityRegistration
{
    public static IServiceCollection AddIdentityServices(this IServiceCollection services)
    {
        services.AddIdentity<ApplicationUser, ApplicationRole>(o =>
        {
            o.SignIn.RequireConfirmedEmail = true;
            o.User.RequireUniqueEmail = true;
            o.Password.RequiredLength = 10; o.Password.RequireNonAlphanumeric = false;      // length over complexity
            o.Lockout.AllowedForNewUsers = true;
            o.Lockout.MaxFailedAccessAttempts = 5; o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
            o.Tokens.EmailConfirmationTokenProvider = TokenOptions.DefaultEmailProvider;
        })
        .AddEntityFrameworkStores<AppDbContext>()
        .AddDefaultTokenProviders()
        .AddClaimsPrincipalFactory<AppUserClaimsPrincipalFactory>();

        services.ConfigureApplicationCookie(o =>
        {
            o.LoginPath = "/account/login"; o.AccessDeniedPath = "/account/access-denied";
            o.Cookie.HttpOnly = true; o.Cookie.SecurePolicy = CookieSecurePolicy.Always; o.Cookie.SameSite = SameSiteMode.Lax;
            o.ExpireTimeSpan = TimeSpan.FromHours(8); o.SlidingExpiration = true;
        });
        services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));   // role changes apply within a minute

        // Role policies. ApprovedIssuer is registered by C, ClaimOwner by B.
        services.AddAuthorizationBuilder()
            .AddPolicy(Policies.AdminOnly, p => p.RequireRole(RoleNames.Admin))
            .AddPolicy(Policies.CandidateOnly, p => p.RequireRole(RoleNames.Candidate))
            .AddPolicy(Policies.RecruiterOnly, p => p.RequireRole(RoleNames.Recruiter));
        return services;
    }
}
