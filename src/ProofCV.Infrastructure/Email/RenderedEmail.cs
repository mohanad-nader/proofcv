namespace ProofCV.Infrastructure.Email;

public sealed record RenderedEmail(string To, string? ToName, string Subject, string Html, string Text, string TemplateKey);

public interface ISmtpTransport { Task SendAsync(RenderedEmail email, CancellationToken ct = default); }
