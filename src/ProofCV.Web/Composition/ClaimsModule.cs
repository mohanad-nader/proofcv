using Microsoft.AspNetCore.Authorization;
using ProofCV.Application.Claims;
using ProofCV.Application.Referee;
using ProofCV.Application.TrustScore;
using ProofCV.Application.Verification;
using ProofCV.Application.Verification.Strategies;
using ProofCV.Infrastructure.Integrations.LinkCheck;
using ProofCV.Infrastructure.Jobs.Claims;
using ProofCV.Infrastructure.Persistence.Seed;

namespace ProofCV.Web.Composition;

// ======[ ClaimsModule ]=========  Agent B
public static class ClaimsModule
{
    public static IServiceCollection AddClaimsModule(this IServiceCollection s, IConfiguration cfg)
    {
        s.AddScoped<IClaimService, ClaimService>();
        s.AddScoped<IClaimPublicQuery, ClaimPublicQuery>();
        s.AddScoped<ClaimQueries>();
        s.AddScoped<EvidenceService>();                                   // controllers use the concrete class (4.3)
        s.AddScoped<IEvidenceService>(sp => sp.GetRequiredService<EvidenceService>());
        s.AddScoped<IVerificationRecorder, VerificationRecorder>();
        s.AddScoped<IVerificationOrchestrator, VerificationOrchestrator>();
        s.AddScoped<IVerificationStrategy, LinkCheckStrategy>();
        s.AddScoped<IVerificationStrategy, EmailStrategy>();
        s.AddScoped<RefereeStrategy>();                                   // concrete too: RefereeService reuses its invitation mail
        s.AddScoped<IVerificationStrategy>(sp => sp.GetRequiredService<RefereeStrategy>());   // C adds ExternalApi + IssuerRecord strategies in its own module
        s.AddScoped<EmailChallengeService>();
        s.AddScoped<RefereeService>();                                    // ResendAsync is not on the frozen interface
        s.AddScoped<IRefereeService>(sp => sp.GetRequiredService<RefereeService>());
        s.AddScoped<ITrustScoreService, TrustScoreService>();
        s.AddScoped<IScoreWeightService, ScoreWeightService>();
        s.AddScoped<CatalogService>();
        s.AddScoped<IModuleSeeder, ClaimsSeeder>();
        s.AddScoped<IAuthorizationHandler, ClaimOwnerHandler>();
        s.AddHostedService<ClaimExpiryJob>(); s.AddHostedService<RefereeExpiryJob>(); s.AddHostedService<TrustScoreRecomputeJob>();
        s.AddHttpClient("linkcheck").ConfigurePrimaryHttpMessageHandler(SafeHttpClientFactory.CreateHandler);
        s.Configure<AuthorizationOptions>(o => o.AddPolicy(Policies.ClaimOwner, p => p.AddRequirements(new ClaimOwnerRequirement())));
        s.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken");   // claims.js posts the reorder as JSON with this header
        return s;
    }
}
