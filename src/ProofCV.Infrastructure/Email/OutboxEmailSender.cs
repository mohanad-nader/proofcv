using System.Text.Json;

namespace ProofCV.Infrastructure.Email;

// ======[ OutboxEmailSender ]=========  writes the EmailOutbox row only; EmailDispatcher sends it later
public sealed class OutboxEmailSender(IAppDbContext db, IClock clock) : IEmailSender
{
    public async Task EnqueueAsync(EmailMessage m, CancellationToken ct = default)
    {
        db.EmailOutbox.Add(new EmailOutbox
        {
            ToEmail = m.To.Trim().ToLowerInvariant(), ToName = m.ToName, TemplateKey = m.TemplateKey,
            DataJson = JsonSerializer.Serialize(m.Data), Subject = m.SubjectOverride,
            Status = EmailStatus.Pending, NextAttemptAt = clock.UtcNow
        });
        await db.SaveChangesAsync(ct);
    }
}
