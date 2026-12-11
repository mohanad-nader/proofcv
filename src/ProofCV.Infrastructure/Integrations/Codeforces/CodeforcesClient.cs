using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ProofCV.Application.Integrations;
namespace ProofCV.Infrastructure.Integrations.Codeforces;

// ======[ CodeforcesClient ]=========  base address https://codeforces.com/api/ is set by the module
public sealed class CodeforcesClient(HttpClient http, IConfiguration cfg, ILogger<CodeforcesClient> log) : ICodeforcesClient
{
    private static readonly Throttle Gate = new();
    private int MinIntervalMs => cfg.GetValue("Integrations:Codeforces:MinIntervalMs", 2000);
    private int RetryDelayMs => cfg.GetValue("Integrations:Codeforces:RetryDelayMs", 1000);
    private const int MaxTries = 3;

    // Returns the "result" element as a clone, or a failure status.
    private async Task<ApiResult<JsonElement>> CallAsync(string relative, CancellationToken ct)
    {
        for (var attempt = 1; attempt <= MaxTries; attempt++)
        {
            var retry = false;
            try
            {
                var (code, body) = await Gate.RunAsync(MinIntervalMs, async () =>
                {
                    using var resp = await http.GetAsync(relative, ct);
                    return ((int)resp.StatusCode, await resp.Content.ReadAsStringAsync(ct));
                }, ct);
                if (code >= 500) retry = true;
                else
                {
                    using var doc = JsonDocument.Parse(body);
                    var root = doc.RootElement;
                    var status = root.TryGetProperty("status", out var st) ? st.GetString() : null;
                    if (status == "OK" && root.TryGetProperty("result", out var result)) return ApiResult<JsonElement>.Ok(result.Clone());
                    var comment = root.TryGetProperty("comment", out var cm) ? cm.GetString() ?? "" : "";
                    if (comment.Contains("Call limit exceeded", StringComparison.OrdinalIgnoreCase)) retry = true;
                    else if (comment.Contains("not found", StringComparison.OrdinalIgnoreCase)) return ApiResult<JsonElement>.Of(ApiStatus.NotFound, "Handle not found.");
                    else return ApiResult<JsonElement>.Of(ApiStatus.Failed, "Codeforces rejected the request.");
                }
            }
            catch (HttpRequestException ex) { log.LogWarning(ex, "Codeforces request failed"); retry = true; }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested) { retry = true; }
            catch (JsonException) { return ApiResult<JsonElement>.Of(ApiStatus.Failed, "Unexpected response from Codeforces."); }
            if (retry && attempt < MaxTries) await Task.Delay(RetryDelayMs * attempt, ct);
        }
        return ApiResult<JsonElement>.Of(ApiStatus.Unavailable, "Codeforces is not reachable or is rate limiting.");
    }

    public async Task<ApiResult<CfUserInfo>> GetUserInfoAsync(string handle, CancellationToken ct = default)
    {
        var r = await CallAsync($"user.info?handles={Uri.EscapeDataString(handle)}", ct);
        if (!r.IsOk) return ApiResult<CfUserInfo>.Of(r.Status, r.Error);
        if (r.Value.ValueKind != JsonValueKind.Array || r.Value.GetArrayLength() == 0) return ApiResult<CfUserInfo>.Of(ApiStatus.NotFound, "Handle not found.");
        var u = r.Value[0];
        int? Int(string n) => u.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : null;
        string? Str(string n) => u.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
        return ApiResult<CfUserInfo>.Ok(new CfUserInfo(Str("handle") ?? handle, Int("rating"), Int("maxRating"), Str("rank"), Str("maxRank"), Int("contribution") ?? 0));
    }

    public async Task<ApiResult<IReadOnlyList<CfSubmission>>> GetRecentSubmissionsAsync(string handle, int count, CancellationToken ct = default)
    {
        var r = await CallAsync($"user.status?handle={Uri.EscapeDataString(handle)}&from=1&count={Math.Clamp(count, 1, 100)}", ct);
        if (!r.IsOk) return ApiResult<IReadOnlyList<CfSubmission>>.Of(r.Status, r.Error);
        var list = new List<CfSubmission>();
        if (r.Value.ValueKind == JsonValueKind.Array)
            foreach (var s in r.Value.EnumerateArray())
            {
                if (!s.TryGetProperty("verdict", out var verdict) || verdict.ValueKind != JsonValueKind.String) continue;                 // skip entries without a verdict
                if (!s.TryGetProperty("problem", out var p) || !p.TryGetProperty("contestId", out var cid) || cid.ValueKind != JsonValueKind.Number) continue;   // gym or special problems
                if (!s.TryGetProperty("id", out var id) || !s.TryGetProperty("creationTimeSeconds", out var t)) continue;
                list.Add(new CfSubmission(id.GetInt64(), cid.GetInt32(), p.TryGetProperty("index", out var ix) ? ix.GetString() ?? "" : "", verdict.GetString()!, t.GetInt64()));
            }
        return ApiResult<IReadOnlyList<CfSubmission>>.Ok(list);
    }
}
