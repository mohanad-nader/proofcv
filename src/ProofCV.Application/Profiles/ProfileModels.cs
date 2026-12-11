using Microsoft.Extensions.Configuration;

namespace ProofCV.Application.Profiles;

public sealed record UpdateProfileRequest(string? Headline, string? Summary, string? Location, bool ShowTrustScore,
    bool AllowSearchEngines, string? PublicEmail, bool ShowPublicEmail);

public sealed record SlugCheck(bool Valid, bool Available, string? Reason);

public sealed record ProfilePage(ProofCV.Application.Abstractions.PublicProfileView View, IReadOnlyList<string> SectionOrder);

public static class PublicUrls
{
    public static string Base(IConfiguration cfg) => (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/');
    public static string Profile(IConfiguration cfg, string slug) => $"{Base(cfg)}/p/{slug}";
    public static string Abs(IConfiguration cfg, string path) => $"{Base(cfg)}{path}";
}
