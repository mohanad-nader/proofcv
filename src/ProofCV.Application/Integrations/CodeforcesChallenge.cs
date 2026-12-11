using System.Text.RegularExpressions;
namespace ProofCV.Application.Integrations;

// ======[ Codeforces challenge check (pure) ]=========
public sealed record CfSubmission(long Id, int ContestId, string Index, string Verdict, long CreationTimeSeconds);
public static class CodeforcesChallenge
{
    private static readonly Regex KeyRx = new(@"^(\d{1,5})([A-Za-z]\d?)$", RegexOptions.Compiled);
    public static (int ContestId, string Index)? ParseKey(string key) { var m = KeyRx.Match(key.Trim()); return m.Success ? (int.Parse(m.Groups[1].Value), m.Groups[2].Value.ToUpperInvariant()) : null; }
    public static string ProblemUrl(string key) { var (c, i) = ParseKey(key)!.Value; return $"https://codeforces.com/problemset/problem/{c}/{i}"; }

    // windowEnd = ChallengeExpiresAt, windowStart = windowEnd - ChallengeMinutes
    public static CfSubmission? Find(IEnumerable<CfSubmission> submissions, string problemKey, DateTime windowStartUtc, DateTime windowEndUtc, Func<long, bool> isUsed)
    {
        var parsed = ParseKey(problemKey); if (parsed is null) return null;
        var from = windowStartUtc.AddSeconds(-30);
        foreach (var s in submissions.OrderByDescending(x => x.CreationTimeSeconds))
        {
            var t = DateTimeOffset.FromUnixTimeSeconds(s.CreationTimeSeconds).UtcDateTime;
            if (s.ContestId == parsed.Value.ContestId && string.Equals(s.Index, parsed.Value.Index, StringComparison.OrdinalIgnoreCase)
                && s.Verdict == "COMPILATION_ERROR" && t >= from && t <= windowEndUtc && !isUsed(s.Id)) return s;
        }
        return null;
    }
}
