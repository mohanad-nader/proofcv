using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

namespace ProofCV.Application.Platform;

// ======[ NotificationService ]=========
// The only way features create notifications. Also queues an email when EmailTemplate is set and the user allows it.
public sealed class NotificationService(IAppDbContext db, IEmailSender email, IMemoryCache cache, ILogger<NotificationService> log) : INotificationService
{
    public async Task NotifyAsync(NotificationRequest request, CancellationToken ct = default)
    {
        db.Notifications.Add(new Notification
        {
            UserId = request.UserId, Type = request.Type, Title = Clip(request.Title, 160), Body = Clip(request.Body, 1000),
            LinkUrl = request.LinkUrl is null ? null : Clip(request.LinkUrl, 300)
        });
        await db.SaveChangesAsync(ct);
        cache.Remove(NotificationQuery.UnreadKey(request.UserId));

        if (request.EmailTemplate is null) return;
        var user = await db.Users.AsNoTracking().Where(u => u.Id == request.UserId)
            .Select(u => new { u.Email, u.DisplayName, u.EmailNotificationsEnabled, u.EmailConfirmed }).FirstOrDefaultAsync(ct);
        if (user?.Email is null || !user.EmailNotificationsEnabled || !user.EmailConfirmed) return;

        var data = new Dictionary<string, string>(request.EmailData ?? new Dictionary<string, string>());
        data.TryAdd("DisplayName", user.DisplayName);
        try { await email.EnqueueAsync(new EmailMessage(user.Email, user.DisplayName, request.EmailTemplate, data), ct); }
        catch (Exception ex) { log.LogError(ex, "Could not queue email template {Template}", request.EmailTemplate); }   // in-app notification already saved
    }

    private static string Clip(string v, int max) => v.Length <= max ? v : v[..max];
}
