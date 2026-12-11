using Microsoft.Extensions.Caching.Memory;

namespace ProofCV.Application.Platform;

// ======[ NotificationQuery ]=========
public sealed class NotificationQuery(IAppDbContext db, IMemoryCache cache, IClock clock) : INotificationQuery
{
    public static string UnreadKey(Guid userId) => $"notif-unread:{userId:N}";

    public async Task<int> UnreadCountAsync(Guid userId, CancellationToken ct = default)
    {
        if (cache.TryGetValue(UnreadKey(userId), out int cached)) return cached;
        var n = await db.Notifications.AsNoTracking().CountAsync(x => x.UserId == userId && !x.IsRead, ct);
        cache.Set(UnreadKey(userId), n, TimeSpan.FromSeconds(10));
        return n;
    }

    public async Task<PagedResult<NotificationView>> ListAsync(Guid userId, int page, int pageSize, bool unreadOnly, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var q = db.Notifications.AsNoTracking().Where(x => x.UserId == userId);
        if (unreadOnly) q = q.Where(x => !x.IsRead);
        var total = await q.CountAsync(ct);
        var items = await q.OrderByDescending(x => x.CreatedAt).ThenByDescending(x => x.Id).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(x => new NotificationView(x.Id, x.Type, x.Title, x.Body, x.LinkUrl, x.IsRead, x.CreatedAt)).ToListAsync(ct);
        return new PagedResult<NotificationView>(items, page, pageSize, total);
    }

    public async Task MarkReadAsync(Guid userId, Guid? notificationId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var q = db.Notifications.Where(x => x.UserId == userId && !x.IsRead);
        if (notificationId is not null) q = q.Where(x => x.Id == notificationId.Value);
        await q.ExecuteUpdateAsync(s => s.SetProperty(x => x.IsRead, true).SetProperty(x => x.ReadAt, now), ct);
        cache.Remove(UnreadKey(userId));
    }
}
