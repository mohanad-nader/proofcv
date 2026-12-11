using System.Text.RegularExpressions;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ProofCV.Infrastructure.Email;

// ======[ FileEmailTransport ]=========  Email:Mode=File. Writes App_Data/emails/*.html and logs the first link so demos work without SMTP.
public sealed partial class FileEmailTransport(IConfiguration cfg, IHostEnvironment env, IClock clock, ILogger<FileEmailTransport> log) : ISmtpTransport
{
    [GeneratedRegex(@"href=""(https?://[^""]+)""")] private static partial Regex LinkRx();
    [GeneratedRegex(@"[^a-zA-Z0-9._-]")] private static partial Regex UnsafeRx();

    public async Task SendAsync(RenderedEmail email, CancellationToken ct = default)
    {
        var dir = Path.Combine(env.ContentRootPath, cfg["Email:FileDirectory"] is { Length: > 0 } d ? d : Path.Combine("App_Data", "emails"));
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, $"{clock.UtcNow:yyyyMMddHHmmssfff}_{UnsafeRx().Replace(email.To, "_")}_{email.TemplateKey}.html");
        await File.WriteAllTextAsync(file, $"<!-- To: {email.To} | Subject: {email.Subject} -->\n{email.Html}", ct);
        var link = LinkRx().Match(email.Html);
        log.LogInformation("Email written to {File}. First link: {Link}", file, link.Success ? System.Net.WebUtility.HtmlDecode(link.Groups[1].Value) : "(none)");
    }
}
