using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using ProofCV.Application.Integrations;
namespace ProofCV.Infrastructure.Integrations.GitHub;

// ======[ GitHubClient ]=========  public endpoints only, optional server token for rate limits
public sealed class GitHubClient(HttpClient http, IConfiguration cfg) : IGitHubClient
{
    private async Task<ApiResult<JsonElement>> GetAsync(string path, CancellationToken ct)
    {
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, path);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
            if (cfg["GitHub:ApiToken"] is { Length: > 0 } token) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
            using var resp = await http.SendAsync(req, ct);
            if (resp.StatusCode == HttpStatusCode.NotFound) return ApiResult<JsonElement>.Of(ApiStatus.NotFound, "Not found.");
            if (resp.StatusCode == HttpStatusCode.NoContent) return ApiResult<JsonElement>.Ok(JsonDocument.Parse("[]").RootElement.Clone());
            if (resp.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests) return ApiResult<JsonElement>.Of(ApiStatus.Unavailable, "GitHub is rate limiting requests.");
            if ((int)resp.StatusCode >= 500) return ApiResult<JsonElement>.Of(ApiStatus.Unavailable, "GitHub is not reachable.");
            if (!resp.IsSuccessStatusCode) return ApiResult<JsonElement>.Of(ApiStatus.Failed, "GitHub rejected the request.");
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            return ApiResult<JsonElement>.Ok(doc.RootElement.Clone());
        }
        catch (HttpRequestException) { return ApiResult<JsonElement>.Of(ApiStatus.Unavailable, "GitHub is not reachable."); }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested) { return ApiResult<JsonElement>.Of(ApiStatus.Unavailable, "GitHub timed out."); }
        catch (JsonException) { return ApiResult<JsonElement>.Of(ApiStatus.Failed, "Unexpected response from GitHub."); }
    }

    private static string S(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    private static int I(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt32() : 0;
    private static long L(JsonElement e, string n) => e.TryGetProperty(n, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetInt64() : 0;

    public async Task<ApiResult<GhUser>> GetUserAsync(string login, CancellationToken ct = default)
    {
        var r = await GetAsync($"users/{Uri.EscapeDataString(login)}", ct);
        if (!r.IsOk) return ApiResult<GhUser>.Of(r.Status, r.Error);
        var e = r.Value;
        DateTime? created = DateTime.TryParse(S(e, "created_at"), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out var d) ? d : null;
        return ApiResult<GhUser>.Ok(new GhUser(L(e, "id"), S(e, "login"), I(e, "public_repos"), I(e, "followers"), created, S(e, "html_url")));
    }

    public async Task<ApiResult<GhRepo>> GetRepoAsync(string owner, string repo, CancellationToken ct = default)
    {
        var r = await GetAsync($"repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}", ct);
        if (!r.IsOk) return ApiResult<GhRepo>.Of(r.Status, r.Error);
        var e = r.Value; var o = e.TryGetProperty("owner", out var ow) ? ow : default;
        return ApiResult<GhRepo>.Ok(new GhRepo(S(e, "full_name"), e.TryGetProperty("private", out var pv) && pv.ValueKind == JsonValueKind.True,
            o.ValueKind == JsonValueKind.Object ? S(o, "login") : "", o.ValueKind == JsonValueKind.Object ? L(o, "id") : 0));
    }

    public async Task<ApiResult<IReadOnlyList<GhContributor>>> GetContributorsAsync(string owner, string repo, CancellationToken ct = default)
    {
        var r = await GetAsync($"repos/{Uri.EscapeDataString(owner)}/{Uri.EscapeDataString(repo)}/contributors?per_page=100", ct);
        if (!r.IsOk) return ApiResult<IReadOnlyList<GhContributor>>.Of(r.Status, r.Error);
        var list = new List<GhContributor>();
        if (r.Value.ValueKind == JsonValueKind.Array) foreach (var c in r.Value.EnumerateArray()) list.Add(new GhContributor(S(c, "login"), L(c, "id")));
        return ApiResult<IReadOnlyList<GhContributor>>.Ok(list);
    }
}
