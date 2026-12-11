using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;

namespace ProofCV.Infrastructure.Email;

// ======[ EmailTemplateRenderer ]=========
// Templates are embedded resources: Email/Templates/<key>.html, wrapped by _layout.html. Missing placeholder throws.
public sealed partial class EmailTemplateRenderer
{
    private static readonly Assembly Asm = typeof(EmailTemplateRenderer).Assembly;
    private static readonly HashSet<string> UrlKeys = ["Link", "VerifyUrl", "ClaimLink"];

    // One subject per template key. Other agents may pass SubjectOverride.
    private static readonly Dictionary<string, string> Subjects = new()
    {
        ["confirm-email"] = "Confirm your ProofCV account",
        ["password-reset"] = "Reset your ProofCV password",
        ["dispute-update"] = "An update on your ProofCV report",
        ["verification-result"] = "Your ProofCV verification result",
        ["email-challenge"] = "Confirm your email for a ProofCV claim",
        ["referee-invitation"] = "You were asked to confirm a claim on ProofCV",
        ["referee-response"] = "A referee answered your ProofCV request",
        ["issuer-decision"] = "Your ProofCV issuer application",
        ["certificate-issued"] = "You received a credential on ProofCV",
        ["certificate-revoked"] = "A credential of yours was revoked",
        ["contact-request"] = "A recruiter wants to contact you on ProofCV",
        ["contact-response"] = "A candidate answered your contact request"
    };

    [GeneratedRegex(@"\{\{(\w+)\}\}")] private static partial Regex PlaceholderRx();
    [GeneratedRegex("<[^>]+>")] private static partial Regex TagRx();
    [GeneratedRegex(@"[ \t]+")] private static partial Regex SpacesRx();
    [GeneratedRegex(@"(\r?\n\s*){3,}")] private static partial Regex BlankLinesRx();

    public RenderedEmail Render(string to, string? toName, string templateKey, IReadOnlyDictionary<string, string> data, string? subjectOverride = null)
    {
        var body = Fill(Load(templateKey), data);
        var subject = subjectOverride ?? (Subjects.TryGetValue(templateKey, out var s) ? s : "ProofCV");
        var html = Fill(Load("_layout"), new Dictionary<string, string> { ["Subject"] = subject }).Replace("{{Content}}", body);
        return new RenderedEmail(to, toName, subject, html, ToText(body), templateKey);
    }

    private static string Fill(string template, IReadOnlyDictionary<string, string> data) =>
        PlaceholderRx().Replace(template, m =>
        {
            var key = m.Groups[1].Value;
            if (key == "Content") return m.Value;                          // layout slot, replaced by Render
            if (!data.TryGetValue(key, out var value)) throw new InvalidOperationException($"Email template is missing a value for '{key}'.");
            if (UrlKeys.Contains(key) && !(Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https"))
                throw new InvalidOperationException($"Email value '{key}' must be an absolute http(s) URL.");
            return WebUtility.HtmlEncode(value);                           // also safe inside attributes
        });

    private static string Load(string key)
    {
        var name = Asm.GetManifestResourceNames().FirstOrDefault(n => n.EndsWith($".{key}.html", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Email template '{key}' was not found.");
        using var stream = Asm.GetManifestResourceStream(name)!;
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string ToText(string html)
    {
        var text = TagRx().Replace(html.Replace("</p>", "\n\n").Replace("<br>", "\n").Replace("<br/>", "\n"), "");
        text = WebUtility.HtmlDecode(text);
        text = SpacesRx().Replace(text, " ");
        return BlankLinesRx().Replace(text, "\n\n").Trim();
    }
}
