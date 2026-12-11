using System.Text.Json;
using Microsoft.Extensions.Logging;

namespace ProofCV.Application.Platform;

// ======[ AuditLogger ]=========
// Writes AuditLogEntry using ICurrentUser. Never throws: failures are logged and the entry is detached.
public sealed class AuditLogger(IAppDbContext db, ICurrentUser current, IClock clock, ILogger<AuditLogger> log) : IAuditLogger
{
    public const int MaxMetadataChars = 4000;

    public async Task LogAsync(string action, string targetType, string? targetId, object? metadata = null, Guid? actorOverride = null, CancellationToken ct = default)
    {
        AuditLogEntry? entry = null;
        try
        {
            var actorId = actorOverride ?? current.UserId;
            string? actorEmail = actorOverride is null
                ? current.Email
                : await db.Users.AsNoTracking().Where(u => u.Id == actorOverride.Value).Select(u => u.Email).FirstOrDefaultAsync(ct);

            string? json = null;
            if (metadata is not null)
            {
                json = JsonSerializer.Serialize(metadata);
                if (json.Length > MaxMetadataChars) json = json[..MaxMetadataChars];   // truncated, never rejected
            }

            entry = new AuditLogEntry
            {
                OccurredAt = clock.UtcNow, ActorUserId = actorId, ActorEmail = Clip(actorEmail, 256),
                Action = Clip(action, 100)!, TargetType = Clip(targetType, 60)!, TargetId = Clip(targetId, 64),
                MetadataJson = json, IpAddress = Clip(current.IpAddress, 45)
            };
            db.AuditLogEntries.Add(entry);
            await db.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            log.LogError(ex, "Audit write failed for action {Action}", action);
            try
            {
                if (entry is not null && db is DbContext ctx && ctx.Entry(entry).State == EntityState.Added) ctx.Entry(entry).State = EntityState.Detached;
            }
            catch { /* the context may already be disposed; the entry is then simply lost */ }
        }
    }

    private static string? Clip(string? v, int max) => v is null ? null : v.Length <= max ? v : v[..max];
}
