using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ProofCV.Application.Profiles;

// ======[ SlugRules ]=========
public static class SlugRules
{
    private static readonly Regex Valid = new("^[a-z0-9](?:[a-z0-9-]{1,58}[a-z0-9])$", RegexOptions.Compiled);
    public static readonly HashSet<string> Reserved = new(StringComparer.Ordinal)
    { "admin","api","account","candidate","issuer","recruiter","verify","p","r","evidence","notifications","workspace","how-verification-works","privacy","terms","static","lib","css","js","fonts","hubs","signin-github","app","www","error" };
    public static bool IsValid(string? slug) => slug is not null && Valid.IsMatch(slug) && !slug.Contains("--", StringComparison.Ordinal) && !Reserved.Contains(slug);
    public static bool CanChange(DateTime? lastChange, DateTime now) => lastChange is null || now - lastChange.Value >= TimeSpan.FromDays(90);
    public static string Generate(string displayName)
    {
        var sb = new StringBuilder(); var lastDash = true;
        foreach (var ch in (displayName ?? "").Trim().ToLowerInvariant())
        {
            if (ch is (>= 'a' and <= 'z') or (>= '0' and <= '9')) { sb.Append(ch); lastDash = false; }
            else if (!lastDash && (char.IsWhiteSpace(ch) || ch is '-' or '_' or '.')) { sb.Append('-'); lastDash = true; }
        }
        var baseSlug = sb.ToString().Trim('-');
        if (baseSlug.Length > 40) baseSlug = baseSlug[..40].Trim('-');
        if (baseSlug.Length == 0) baseSlug = "candidate";
        const string chars = "abcdefghijklmnopqrstuvwxyz0123456789";
        var suffix = new string(Enumerable.Range(0, 4).Select(_ => chars[RandomNumberGenerator.GetInt32(chars.Length)]).ToArray());
        return $"{baseSlug}-{suffix}";
    }
}
