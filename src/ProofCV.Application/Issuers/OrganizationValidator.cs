using System.Net.Mail;
using System.Text.RegularExpressions;
using ProofCV.Application.Abstractions;
namespace ProofCV.Application.Issuers;

public static class OrganizationValidator
{
    private static readonly Regex Host = new(@"^(?=.{1,200}$)([a-z0-9]([a-z0-9-]{0,61}[a-z0-9])?\.)+[a-z]{2,24}$", RegexOptions.Compiled);

    public static string? NormalizeDomain(string? raw)
    {
        var d = (raw ?? "").Trim().ToLowerInvariant();
        if (d.StartsWith("http://")) d = d[7..]; else if (d.StartsWith("https://")) d = d[8..];
        d = d.Split('/', '?', '#')[0];
        if (d.StartsWith("www.")) d = d[4..];
        return Host.IsMatch(d) ? d : null;
    }
    public static bool IsEmail(string? e)
    {
        if (string.IsNullOrWhiteSpace(e) || e.Length > 256) return false;
        try { var a = new MailAddress(e.Trim()); return a.Address.Equals(e.Trim(), StringComparison.OrdinalIgnoreCase); } catch { return false; }
    }
    public static bool IsHttpUrl(string? u) => Uri.TryCreate(u, UriKind.Absolute, out var x) && (x.Scheme == "http" || x.Scheme == "https") && u!.Length <= 300;

    // Returns an error message or null; normalised domains are returned through the out parameter.
    public static string? Validate(IssuerApplicationRequest r, bool requireNote, out List<string> domains)
    {
        domains = [];
        var name = r.Name?.Trim() ?? "";
        if (name.Length is < 2 or > 200) return "Organization name must be 2 to 200 characters.";
        if ((r.Description?.Length ?? 0) > 1000) return "Description is too long.";
        if (!string.IsNullOrWhiteSpace(r.Website) && !IsHttpUrl(r.Website)) return "Website must be an http or https address.";
        if (!IsEmail(r.ContactEmail)) return "Contact email is not valid.";
        if (requireNote && (r.ApplicationNote?.Trim().Length ?? 0) is < 20 or > 1500) return "Application note must be 20 to 1500 characters.";
        foreach (var raw in r.Domains ?? [])
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var d = NormalizeDomain(raw);
            if (d is null) return "One of the domains is not a valid hostname.";
            if (!domains.Contains(d)) domains.Add(d);
        }
        if (domains.Count > 10) return "At most 10 domains are allowed.";
        return null;
    }
}
