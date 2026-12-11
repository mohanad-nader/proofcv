using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Entities.Profiles;
using ProofCV.Domain.Enums;

namespace ProofCV.Application.Profiles;

// ======[ Shared builder: public page and owner preview use the same view model ]=========
public sealed class PublicProfileViewBuilder(IClaimPublicQuery claims, ITrustScoreService trust, IExternalAccountService accounts,
    IClock clock, IConfiguration cfg)
{
    public async Task<PublicProfileView> BuildAsync(Profile p, string displayName, CancellationToken ct = default)
    {
        var publicClaims = await claims.GetPublicClaimsAsync(p.UserId, ct);
        var score = p.ShowTrustScore ? await trust.GetAsync(p.UserId, ct) : null;
        var linked = (await accounts.ListAsync(p.UserId, ct)).Where(a => a.IsPublic && a.Status == LinkStatus.Linked).ToList();
        return new PublicProfileView(p.UserId, p.Slug, displayName, p.Headline, p.Summary, p.Location,
            p.ShowPublicEmail ? p.PublicEmail : null, p.AllowSearchEngines, score, publicClaims, linked, clock.UtcNow, PublicUrls.Profile(cfg, p.Slug));
    }
}

public sealed class PublicProfileQuery(IAppDbContext db, PublicProfileViewBuilder builder) : IPublicProfileQuery
{
    public async Task<PublicProfileView?> GetBySlugAsync(string slug, CancellationToken ct = default)
    {
        var s = (slug ?? "").Trim().ToLowerInvariant();
        if (s.Length == 0) return null;
        // Missing, private and suspended all collapse to null
        var row = await db.Profiles.AsNoTracking()
            .Where(p => p.Slug == s && p.IsPublic && p.User!.Status == AccountStatus.Active)
            .Select(p => new { Profile = p, p.User!.DisplayName }).FirstOrDefaultAsync(ct);
        return row is null ? null : await builder.BuildAsync(row.Profile, row.DisplayName, ct);
    }
}

public sealed class ProfilePreviewService(IAppDbContext db, PublicProfileViewBuilder builder)
{
    // Owner only: works even when the profile is private
    public async Task<ProfilePage?> GetAsync(Guid ownerId, CancellationToken ct = default)
    {
        var row = await db.Profiles.AsNoTracking().Where(p => p.UserId == ownerId)
            .Select(p => new { Profile = p, p.User!.DisplayName }).FirstOrDefaultAsync(ct);
        if (row is null) return null;
        return new ProfilePage(await builder.BuildAsync(row.Profile, row.DisplayName, ct), SectionCatalog.Parse(row.Profile.SectionOrderJson));
    }
}
