using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;

namespace ProofCV.Application.Cv;

public sealed class CvService(IAppDbContext db, ICvRenderer renderer, IClaimPublicQuery claims, ITrustScoreService trust,
    IClock clock, IConfiguration cfg) : ICvService
{
    public IReadOnlyList<CvTemplateInfo> Templates => renderer.Templates;

    public async Task<byte[]> RenderPdfAsync(Guid userId, CvOptions options, CancellationToken ct = default)
    {
        var row = await db.Profiles.AsNoTracking().Where(p => p.UserId == userId)
            .Select(p => new { Profile = p, p.User!.DisplayName }).FirstOrDefaultAsync(ct);
        // The QR must open a working page, so controllers check this first; reaching here is a programming error
        if (row is null || !row.Profile.IsPublic) throw new InvalidOperationException("A public profile is required for CV export.");
        var p = row.Profile;

        var keys = renderer.Templates.Select(t => t.Key).ToList();
        var templateKey = keys.Contains(options.TemplateKey) ? options.TemplateKey : keys.Contains(p.TemplateKey) ? p.TemplateKey : keys[0];

        IReadOnlyList<Guid>? ids = options.ClaimIds is { Count: > 0 } ? options.ClaimIds : null;
        var cvClaims = await claims.GetClaimsForCvAsync(userId, ids, ct);       // owner filter is applied by the claims module
        var score = options.IncludeTrustScore ? await trust.GetAsync(userId, ct) : null;
        var email = options.IncludePublicEmail && !string.IsNullOrWhiteSpace(p.PublicEmail) ? p.PublicEmail : null;
        var order = options.SectionOrder is { Count: > 0 } ? SectionCatalog.Normalize(options.SectionOrder) : SectionCatalog.Parse(p.SectionOrderJson);

        var model = CvModelBuilder.Build(row.DisplayName, p.Headline, p.Summary, p.Location, email, cvClaims, order, score,
            PublicUrls.Profile(cfg, p.Slug), clock.UtcNow, includePrivate: ids is not null);
        return renderer.Render(model, templateKey);
    }
}
