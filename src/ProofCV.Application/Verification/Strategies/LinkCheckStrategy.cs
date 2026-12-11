using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace ProofCV.Application.Verification.Strategies;

// ======[ LinkCheckStrategy ]=========  SSRF-safe: scheme, userinfo, port and literal IP checks here; DNS-level checks in SafeHttpClientFactory
public sealed class LinkCheckStrategy(IHttpClientFactory http, IAppDbContext db, IPlatformPolicy policy, IClock clock) : IVerificationStrategy
{
    public VerificationMethod Method => VerificationMethod.LinkCheck;
    private const int MaxRedirects = 3;
    private static readonly string[] DataKeys = ["certificateUrl", "repoUrl", "url", "courseUrl"];

    public async Task<StrategyResult> StartAsync(VerificationContext ctx, Guid attemptId, CancellationToken ct = default)
    {
        var raw = ctx.Input.Url;
        if (string.IsNullOrWhiteSpace(raw))
        {
            var data = ctx.DataJson is null ? [] : JsonSerializer.Deserialize<Dictionary<string, string>>(ctx.DataJson) ?? [];
            raw = DataKeys.Select(k => data.GetValueOrDefault(k)).FirstOrDefault(v => !string.IsNullOrWhiteSpace(v));
        }
        if (string.IsNullOrWhiteSpace(raw)) throw new StrategyValidationException(ErrorCodes.Validation, "Enter the link to check.");
        if (!TryValidate(raw.Trim(), out var uri, out var why)) throw new StrategyValidationException(ErrorCodes.Validation, why!);

        var timeout = TimeSpan.FromSeconds((await policy.GetAsync(ct)).LinkCheckTimeoutSeconds);
        var providers = await db.KnownCertificateProviders.AsNoTracking().Where(p => p.IsActive).Select(p => p.Domain).ToListAsync(ct);
        var client = http.CreateClient("linkcheck");

        try
        {
            var (status, finalUri, blocked) = await FollowAsync(client, uri!, timeout, ct);
            var source = SourceKey(finalUri.AbsoluteUri);
            var host = finalUri.Host.ToLowerInvariant();
            if (blocked) return Fail(AttemptOutcome.Failed, source, host, "The link points to an address that cannot be checked.", status);
            if (status is >= 200 and < 300)
            {
                var known = providers.Any(d => host == d || host.EndsWith("." + d, StringComparison.Ordinal));
                return known
                    ? new StrategyResult(AttemptOutcome.Succeeded, VerificationLevel.LinkChecked, source, $"Link check ({host})",
                        Json($"The link was reachable on a recognised provider domain ({host}).", host, status), clock.UtcNow.AddDays(180))
                    : Fail(AttemptOutcome.Failed, source, host, "The link's domain is not on the recognised provider list.", status);
            }
            if (status is 404 or 410) return Fail(AttemptOutcome.Failed, source, host, "The link did not lead to a page.", status);
            return Fail(AttemptOutcome.Error, source, host, "The provider blocked or did not answer an automated check. Try a referee instead.", status);
        }
        catch (HttpRequestException ex) when (ex.Message.Contains("Blocked address", StringComparison.Ordinal))
        { return Fail(AttemptOutcome.Failed, SourceKey(uri!.AbsoluteUri), uri.Host.ToLowerInvariant(), "The link points to an address that cannot be checked.", 0); }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or OperationCanceledException && !ct.IsCancellationRequested)
        { return Fail(AttemptOutcome.Error, SourceKey(uri!.AbsoluteUri), uri.Host.ToLowerInvariant(), "The provider blocked or did not answer an automated check. Try a referee instead.", 0); }
    }

    // ======[ Redirect loop: every hop is re-validated ]=========
    private static async Task<(int Status, Uri Final, bool Blocked)> FollowAsync(HttpClient client, Uri start, TimeSpan timeout, CancellationToken ct)
    {
        var current = start;
        for (var hop = 0; ; hop++)
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct); cts.CancelAfter(timeout);
            var res = await SendAsync(client, current, HttpMethod.Head, false, cts.Token);
            if (res.StatusCode is HttpStatusCode.MethodNotAllowed or HttpStatusCode.NotImplemented) { res.Dispose(); res = await SendAsync(client, current, HttpMethod.Get, true, cts.Token); }
            using (res)
            {
                var code = (int)res.StatusCode;
                if (code is 301 or 302 or 303 or 307 or 308 && res.Headers.Location is { } loc)
                {
                    if (hop >= MaxRedirects) return (0, current, false);
                    var next = loc.IsAbsoluteUri ? loc : new Uri(current, loc);
                    if (!TryValidate(next.AbsoluteUri, out var valid, out _)) return (code, current, true);
                    current = valid!; continue;
                }
                return (code, current, false);
            }
        }
    }

    private static async Task<HttpResponseMessage> SendAsync(HttpClient c, Uri u, HttpMethod m, bool range, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(m, u);
        req.Headers.UserAgent.ParseAdd("ProofCV-LinkCheck/1.0");
        if (range) req.Headers.Range = new System.Net.Http.Headers.RangeHeaderValue(0, 0);
        return await c.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);        // body is never read
    }

    // http(s) only, no userinfo, ports 80/443, length <= 2000, no literal private IP
    public static bool TryValidate(string raw, out Uri? uri, out string? reason)
    {
        uri = null; reason = null;
        if (raw.Length > 2000) { reason = "The link is too long."; return false; }
        if (!Uri.TryCreate(raw, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")) { reason = "Enter a full http(s) link."; return false; }
        if (!string.IsNullOrEmpty(u.UserInfo)) { reason = "Links with a user name or password are not accepted."; return false; }
        if (!u.IsDefaultPort && u.Port is not (80 or 443)) { reason = "Only standard web ports are accepted."; return false; }
        if (IPAddress.TryParse(u.Host.Trim('[', ']'), out var ip) && !IpAddressGuard.IsPublic(ip)) { reason = "The link points to an address that cannot be checked."; return false; }
        if (u.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || u.Host.EndsWith(".localhost", StringComparison.OrdinalIgnoreCase)) { reason = "The link points to an address that cannot be checked."; return false; }
        uri = u; return true;
    }

    private static string SourceKey(string finalUrl) => "link:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(finalUrl))).ToLowerInvariant()[..16];
    private static string Json(string summary, string host, int status) => JsonSerializer.Serialize(new { summary, finalHost = host, status });
    private static StrategyResult Fail(AttemptOutcome o, string source, string host, string summary, int status) =>
        new(o, null, source, $"Link check ({host})", Json(summary, host, status), null, summary);
}
