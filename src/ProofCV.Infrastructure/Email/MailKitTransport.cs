using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.Configuration;
using MimeKit;

namespace ProofCV.Infrastructure.Email;

// ======[ MailKitTransport ]=========  Email:Mode=Smtp, StartTls, 15 s timeout
public sealed class MailKitTransport(IConfiguration cfg) : ISmtpTransport
{
    public async Task SendAsync(RenderedEmail email, CancellationToken ct = default)
    {
        var msg = new MimeMessage();
        msg.From.Add(MailboxAddress.Parse(cfg["Email:From"] is { Length: > 0 } from ? from : "ProofCV <no-reply@proofcv.local>"));
        msg.To.Add(new MailboxAddress(email.ToName ?? email.To, email.To));
        msg.Subject = email.Subject;
        msg.Body = new BodyBuilder { HtmlBody = email.Html, TextBody = email.Text }.ToMessageBody();

        using var client = new SmtpClient { Timeout = 15_000 };
        var useStartTls = cfg.GetValue("Email:Smtp:UseStartTls", true);
        await client.ConnectAsync(cfg["Email:Smtp:Host"], cfg.GetValue("Email:Smtp:Port", 587), useStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto, ct);
        if (!string.IsNullOrEmpty(cfg["Email:Smtp:User"])) await client.AuthenticateAsync(cfg["Email:Smtp:User"], cfg["Email:Smtp:Password"], ct);
        await client.SendAsync(msg, ct);
        await client.DisconnectAsync(true, ct);
    }
}
