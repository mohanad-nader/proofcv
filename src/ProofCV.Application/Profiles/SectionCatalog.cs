using System.Text.Json;

namespace ProofCV.Application.Profiles;

// ======[ SectionCatalog ]=========
// Section keys equal ClaimType keys so a claim lands in the section of its type.
public static class SectionCatalog
{
    public static readonly IReadOnlyList<(string Key, string Title)> All =
    [
        ("education", "Education"), ("training", "Training"), ("employment", "Employment"), ("project", "Projects"),
        ("skill", "Skills"), ("competitive", "Competitive programming"), ("achievement", "Achievements")
    ];

    public static string Title(string key) => All.FirstOrDefault(s => s.Key == key).Title ?? key;

    // Keep known keys in the given order, drop unknown and duplicates, append missing ones at the end
    public static IReadOnlyList<string> Normalize(IEnumerable<string>? keys)
    {
        var known = All.Select(a => a.Key).ToList();
        var result = (keys ?? []).Select(k => (k ?? "").Trim().ToLowerInvariant()).Where(known.Contains).Distinct().ToList();
        result.AddRange(known.Where(k => !result.Contains(k)));
        return result;
    }

    public static IReadOnlyList<string> Parse(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) return Normalize(null);
        try { return Normalize(JsonSerializer.Deserialize<List<string>>(json)); }
        catch (JsonException) { return Normalize(null); }
    }

    public static string ToJson(IEnumerable<string> keys) => JsonSerializer.Serialize(Normalize(keys));
}
