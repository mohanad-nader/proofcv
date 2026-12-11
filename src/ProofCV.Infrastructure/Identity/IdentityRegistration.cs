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
        .AddErrorDescriber<FriendlyIdentityErrorDescriber>()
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

/// <summary>Replaces technical ASP.NET Identity messages with clear, user-friendly phrasing.</summary>
public sealed class FriendlyIdentityErrorDescriber : IdentityErrorDescriber
{
    public override IdentityError InvalidEmail(string? email) =>
        new() { Code = nameof(InvalidEmail), Description = "Please enter a valid email address." };

    public override IdentityError InvalidUserName(string? userName) =>
        new() { Code = nameof(InvalidUserName), Description = "Please enter a valid email address." };

    public override IdentityError PasswordTooShort(int length) =>
        new() { Code = nameof(PasswordTooShort), Description = $"Password must be at least {length} characters long." };

    public override IdentityError PasswordRequiresDigit() =>
        new() { Code = nameof(PasswordRequiresDigit), Description = "Password must include at least one number (0-9)." };

    public override IdentityError PasswordRequiresLower() =>
        new() { Code = nameof(PasswordRequiresLower), Description = "Password must include at least one lowercase letter." };

    public override IdentityError PasswordRequiresUpper() =>
        new() { Code = nameof(PasswordRequiresUpper), Description = "Password must include at least one uppercase letter." };
}
