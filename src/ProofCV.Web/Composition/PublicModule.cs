using ProofCV.Application.Abstractions;
using ProofCV.Application.Cv;
using ProofCV.Application.Profiles;
using ProofCV.Application.Recruiting;
using ProofCV.Infrastructure.Jobs.Recruiting;
using ProofCV.Infrastructure.Pdf;
using ProofCV.Infrastructure.Pdf.Templates;
using ProofCV.Infrastructure.Persistence.Seed;

namespace ProofCV.Web.Composition;

public static class PublicModule
{
    public static IServiceCollection AddPublicModule(this IServiceCollection s, IConfiguration cfg)
    {
        // ======[ Profiles ]=========
        s.AddScoped<ProfileService>();
        s.AddScoped<IProfileService>(sp => sp.GetRequiredService<ProfileService>());   // concrete type is used by candidate controllers
        s.AddScoped<PublicProfileViewBuilder>();
        s.AddScoped<IPublicProfileQuery, PublicProfileQuery>();
        s.AddScoped<ProfilePreviewService>();
        // ======[ CV ]=========
        s.AddScoped<ICvService, CvService>();
        s.AddScoped<ICvRenderer, QuestPdfCvRenderer>();
        s.AddScoped<ICvTemplate, ClassicTemplate>(); s.AddScoped<ICvTemplate, ModernTemplate>(); s.AddScoped<ICvTemplate, CompactTemplate>();
        // ======[ Recruiting ]=========
        s.AddScoped<ICandidateSearchService, CandidateSearchService>();
        s.AddScoped<IContactRequestService, ContactRequestService>();
        s.AddScoped<ContactRequestQueries>();
        s.AddScoped<RecruiterService>(); s.AddScoped<RecruiterProfileService>();
        s.AddScoped<IModuleSeeder, ProfilesSeeder>();
        s.AddHostedService<ContactRequestExpiryJob>();
        PdfBootstrapper.Configure(cfg);        // QuestPDF license + fonts, once
        return s;
    }
}
