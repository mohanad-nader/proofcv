using System.Globalization;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Profiles;

namespace ProofCV.Application.Cv;

public static class CvModelBuilder
{
    // includePrivate = true only when the owner explicitly picked claims; default export shows public claims only
    public static CvModel Build(string name, string? headline, string? summary, string? location, string? publicEmail,
        IReadOnlyList<CvClaimView> claims, IReadOnlyList<string> sectionOrder, TrustScoreResult? trust, string profileUrl,
        DateTime generatedAt, bool includePrivate)
    {
        var usable = claims.Where(c => includePrivate || c.IsPublic).ToList();
        var order = sectionOrder.ToList();
        foreach (var key in usable.Select(c => c.TypeKey).Distinct().Where(k => !order.Contains(k))) order.Add(key);   // unknown types go last

        var sections = new List<CvSection>();
        foreach (var key in order)
        {
            var items = usable.Where(c => c.TypeKey == key).Select(c => new CvItem(c.Title, c.Organization, Dates(c.StartDate, c.EndDate, c.IsCurrent),
                c.Description, c.Skills, CvChip.Build(c.Status, c.Level, c.VerifiedAt, generatedAt))).ToList();
            if (items.Count > 0) sections.Add(new CvSection(key, SectionCatalog.Title(key), items));
        }
        // Score text never appears without its band
        var trustText = trust is null ? null : $"Trust score {trust.Score}/100 · {trust.Band}";
        return new CvModel(name, headline, summary, location, publicEmail, sections, trustText, profileUrl, generatedAt);
    }

    public static string Dates(DateTime? start, DateTime? end, bool isCurrent)
    {
        string F(DateTime d) => d.ToString("MMM yyyy", CultureInfo.InvariantCulture);
        if (start is null && end is null) return isCurrent ? "Present" : "";
        var from = start is null ? "" : F(start.Value);
        var to = isCurrent ? "Present" : end is null ? "" : F(end.Value);
        return to.Length == 0 ? from : from.Length == 0 ? to : $"{from} - {to}";
    }
}
