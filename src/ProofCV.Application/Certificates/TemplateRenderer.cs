using System.Net;
using System.Text;
using System.Text.RegularExpressions;
namespace ProofCV.Application.Certificates;

// ======[ TemplateRenderer ]=========
public static class TemplateRenderer
{
    public static readonly string[] Known = ["RecipientName", "IssueDate", "CertificateTitle", "OrganizationName"];
    private static readonly Regex Rx = new(@"\{\{\s*(\w+)\s*\}\}", RegexOptions.Compiled);

    public static IReadOnlyList<string> Unknown(string? text) =>
        Rx.Matches(text ?? "").Select(m => m.Groups[1].Value).Where(n => !Known.Contains(n)).Distinct().ToList();

    // Plain text output (Razor encodes it later).
    public static string RenderPlain(string text, IReadOnlyDictionary<string, string> values) =>
        Rx.Replace(text, m => values.TryGetValue(m.Groups[1].Value, out var v) ? v : "");

    // HTML-encoded output (literal text and values are both encoded).
    public static string Render(string text, IReadOnlyDictionary<string, string> values)
    {
        var sb = new StringBuilder(); var pos = 0;
        foreach (Match m in Rx.Matches(text))
        {
            sb.Append(WebUtility.HtmlEncode(text[pos..m.Index]));
            sb.Append(WebUtility.HtmlEncode(values.TryGetValue(m.Groups[1].Value, out var v) ? v : ""));
            pos = m.Index + m.Length;
        }
        sb.Append(WebUtility.HtmlEncode(text[pos..]));
        return sb.ToString();
    }
}
