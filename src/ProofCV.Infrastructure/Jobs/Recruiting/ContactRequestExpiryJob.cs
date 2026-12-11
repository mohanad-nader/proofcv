using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;
using ProofCV.Infrastructure.Jobs.Platform;

namespace ProofCV.Infrastructure.Jobs.Recruiting;

// ======[ Expire stale pending contact requests ]=========
public sealed class ContactRequestExpiryJob(IServiceScopeFactory scopes, ILogger<ContactRequestExpiryJob> log)
    : TimedJob(scopes, log, "contact-request-expiry", TimeSpan.FromHours(1))
{
    protected override async Task<int> RunOnceAsync(IServiceProvider sp, CancellationToken ct)
    {
        var db = sp.GetRequiredService<IAppDbContext>();
        var clock = sp.GetRequiredService<IClock>();
        var values = await sp.GetRequiredService<IPlatformPolicy>().GetAsync();
        var cutoff = clock.UtcNow.AddDays(-values.ContactRequestExpiryDays);
        DateTime? now = clock.UtcNow;
        return await db.ContactRequests.Where(c => c.Status == ContactRequestStatus.Pending && c.CreatedAt <= cutoff)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Status, ContactRequestStatus.Expired).SetProperty(c => c.RespondedAt, now), ct);
    }
}
