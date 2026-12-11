using Microsoft.AspNetCore.Authorization;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
using ProofCV.Application.Integrations;
using ProofCV.Application.Issuers;
using ProofCV.Domain.Constants;
using ProofCV.Infrastructure.Integrations.Codeforces;
using ProofCV.Infrastructure.Integrations.GitHub;
using ProofCV.Infrastructure.Jobs.Integrations;
using ProofCV.Infrastructure.Persistence.Seed;
namespace ProofCV.Web.Composition;

// ======[ IssuerModule ]=========  everything Agent C owns is registered here
public static class IssuerModule
{
    public static IServiceCollection AddIssuerModule(this IServiceCollection s, IConfiguration cfg)
    {
        // services (concrete types are also registered because controllers use the extra methods listed in the plan)
        s.AddScoped<IssuerService>(); s.AddScoped<IIssuerService>(sp => sp.GetRequiredService<IssuerService>());
        s.AddScoped<ExternalAccountService>(); s.AddScoped<IExternalAccountService>(sp => sp.GetRequiredService<ExternalAccountService>());
        s.AddScoped<ICertificateService, CertificateService>();
        s.AddScoped<ICertificatePublicQuery, CertificatePublicQuery>();
        s.AddScoped<CertificateQueries>(); s.AddScoped<IssuerAdminQueries>(); s.AddScoped<ExternalRefreshRunner>();
        s.AddScoped<TemplateService>(); s.AddSingleton<CertificateSigner>();

        // verification strategies (collected by Agent B's orchestrator)
        s.AddScoped<IVerificationStrategy, IssuerRecordStrategy>();
        s.AddScoped<IVerificationStrategy, ExternalApiStrategy>();

        // seed, authorization
        s.AddScoped<IModuleSeeder, IssuersSeeder>();
        s.AddScoped<IAuthorizationHandler, ApprovedIssuerHandler>();
        s.Configure<AuthorizationOptions>(o => o.AddPolicy(Policies.ApprovedIssuer, p => p.RequireRole(RoleNames.Issuer).AddRequirements(new ApprovedIssuerRequirement())));

        // typed HTTP clients and the scheduled refresh
        s.AddHttpClient<ICodeforcesClient, CodeforcesClient>(c => { c.BaseAddress = new("https://codeforces.com/api/"); c.Timeout = TimeSpan.FromSeconds(10); });
        s.AddHttpClient<IGitHubClient, GitHubClient>(c => { c.BaseAddress = new("https://api.github.com/"); c.DefaultRequestHeaders.UserAgent.ParseAdd("ProofCV/1.0"); c.Timeout = TimeSpan.FromSeconds(10); });
        s.AddHostedService<ExternalRefreshJob>();

        // GitHub is a connection only, never a sign-in. The scheme is added only when keys exist,
        // because the OAuth handler validates ClientId on the first request and would break every page otherwise.
        var auth = s.AddAuthentication().AddCookie(GitHubOAuthSetup.SignInScheme, o => { o.Cookie.Name = "pcv.external"; o.ExpireTimeSpan = TimeSpan.FromMinutes(10); });
        if (GitHubOAuthSetup.IsConfigured(cfg)) auth.AddGitHub(GitHubOAuthSetup.Scheme, o => GitHubOAuthSetup.Apply(o, cfg));
        return s;
    }
}
