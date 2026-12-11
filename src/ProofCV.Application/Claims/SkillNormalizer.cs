using System.Text.RegularExpressions;

namespace ProofCV.Application.Claims;

// ======[ SkillNormalizer ]=========
public static class SkillNormalizer
{
    public static (string Key, string Name)? Normalize(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var name = Regex.Replace(raw.Trim(), @"\s+", " ");
        if (name.Length > 60) name = name[..60].TrimEnd();
        return (name.ToLowerInvariant(), name);
    }
    public static IReadOnlyList<(string Key, string Name)> NormalizeMany(IEnumerable<string>? raws) =>
        (raws ?? []).Select(Normalize).Where(x => x is not null).Select(x => x!.Value).DistinctBy(x => x.Key).Take(10).ToList();
}
