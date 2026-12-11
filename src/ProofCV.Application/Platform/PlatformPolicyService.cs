using System.Text.Json;
using Microsoft.Extensions.Caching.Memory;

namespace ProofCV.Application.Platform;

// ======[ PlatformPolicyService ]=========
// PolicyValues stored as JSON under PlatformSetting key "policy". Cached 60 s, invalidated on save.
public sealed class PlatformPolicyService(IAppDbContext db, IMemoryCache cache, IClock clock) : IPlatformPolicy
{
    public const string SettingKey = "policy";
    private const string CacheKey = "platform-policy";

    public async Task<PolicyValues> GetAsync(CancellationToken ct = default)
    {
        if (cache.TryGetValue(CacheKey, out PolicyValues? cached) && cached is not null) return cached;
        var row = await db.PlatformSettings.AsNoTracking().FirstOrDefaultAsync(x => x.Key == SettingKey, ct);
        var values = row is null ? new PolicyValues() : JsonSerializer.Deserialize<PolicyValues>(row.JsonValue) ?? new PolicyValues();
        cache.Set(CacheKey, values, TimeSpan.FromSeconds(60));
        return values;
    }

    public async Task SaveAsync(PolicyValues v, CancellationToken ct = default)
    {
        Validate(v);
        var json = JsonSerializer.Serialize(v);
        var row = await db.PlatformSettings.FirstOrDefaultAsync(x => x.Key == SettingKey, ct);
        if (row is null) db.PlatformSettings.Add(new PlatformSetting { Key = SettingKey, JsonValue = json, UpdatedAt = clock.UtcNow });
        else { row.JsonValue = json; row.UpdatedAt = clock.UtcNow; }
        await db.SaveChangesAsync(ct);
        cache.Remove(CacheKey);
    }

    // Ranges match the Policies controller (Part 8.6)
    public static void Validate(PolicyValues v)
    {
        static void R(string name, int value, int min, int max)
        { if (value < min || value > max) throw new ArgumentOutOfRangeException(name, value, $"{name} must be between {min} and {max}"); }
        R(nameof(v.RefereeTokenHours), v.RefereeTokenHours, 1, 720);
        R(nameof(v.EmailChallengeMinutes), v.EmailChallengeMinutes, 5, 1440);
        R(nameof(v.MaxRefereeRequestsPerClaim), v.MaxRefereeRequestsPerClaim, 1, 10);
        R(nameof(v.MaxUploadBytes), v.MaxUploadBytes, 102_400, 20_971_520);
        R(nameof(v.MaxEvidencePerClaim), v.MaxEvidencePerClaim, 1, 50);
        R(nameof(v.MaxContactRequestsPerDay), v.MaxContactRequestsPerDay, 1, 100);
        R(nameof(v.LinkCheckTimeoutSeconds), v.LinkCheckTimeoutSeconds, 2, 15);
        R(nameof(v.ContactRequestExpiryDays), v.ContactRequestExpiryDays, 1, 180);
    }
}
