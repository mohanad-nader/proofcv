using System.Net.Mail;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Profiles;
using ProofCV.Domain.Enums;

namespace ProofCV.Application.Profiles;

public sealed class ProfileService(IAppDbContext db, IClock clock, IAuditLogger audit, INotificationService notifications) : IProfileService
{
    // ======[ Ensure ]=========
    public async Task EnsureProfileAsync(Guid userId, string displayName, CancellationToken ct = default)
    {
        if (await db.Profiles.AnyAsync(p => p.UserId == userId, ct)) return;
        for (var i = 0; i < 8; i++)
        {
            var slug = SlugRules.Generate(displayName);
            if (await db.Profiles.AnyAsync(p => p.Slug == slug, ct)) continue;
            var profile = new Profile { UserId = userId, Slug = slug };
            db.Profiles.Add(profile);
            try { await db.SaveChangesAsync(ct); return; }
            catch (DbUpdateException)
            {
                db.Profiles.Remove(profile);                                   // detach the failed insert
                if (await db.Profiles.AnyAsync(p => p.UserId == userId, ct)) return;   // another request created it
            }
        }
        throw new InvalidOperationException("Could not allocate a unique profile slug.");
    }

    // ======[ Read ]=========
    public Task<Profile?> GetAsync(Guid userId, CancellationToken ct = default) =>
        db.Profiles.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct);

    public async Task<IReadOnlyList<string>> GetSectionOrderBySlugAsync(string slug, CancellationToken ct = default)
    {
        var s = (slug ?? "").Trim().ToLowerInvariant();
        var json = await db.Profiles.AsNoTracking().Where(p => p.Slug == s).Select(p => p.SectionOrderJson).FirstOrDefaultAsync(ct);
        return SectionCatalog.Parse(json);
    }

    // ======[ Update fields ]=========
    public async Task<Result> UpdateAsync(Guid userId, UpdateProfileRequest r, CancellationToken ct = default)
    {
        var headline = Clean(r.Headline); var summary = Clean(r.Summary); var location = Clean(r.Location);
        var email = Clean(r.PublicEmail)?.ToLowerInvariant();
        if (headline?.Length > 160) return Result.Fail(ErrorCodes.Validation, "Headline is limited to 160 characters.");
        if (summary?.Length > 1500) return Result.Fail(ErrorCodes.Validation, "Summary is limited to 1500 characters.");
        if (location?.Length > 100) return Result.Fail(ErrorCodes.Validation, "Location is limited to 100 characters.");
        if (email is not null && (email.Length > 256 || !IsEmail(email))) return Result.Fail(ErrorCodes.Validation, "Enter a valid public email address.");
        if (r.ShowPublicEmail && email is null) return Result.Fail(ErrorCodes.Validation, "Add a public email before showing it.");

        var p = await db.Profiles.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null) return Result.Fail(ErrorCodes.NotFound, "Profile not found.");
        // A public profile must keep its headline
        if (p.IsPublic && headline is null) return Result.Fail(ErrorCodes.Validation, "A public profile needs a headline. Make it private first to clear it.");
        p.Headline = headline; p.Summary = summary; p.Location = location;
        p.ShowTrustScore = r.ShowTrustScore; p.AllowSearchEngines = r.AllowSearchEngines;
        p.PublicEmail = email; p.ShowPublicEmail = r.ShowPublicEmail;
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    // ======[ Visibility ]=========
    public async Task<Result> SetPublicAsync(Guid userId, bool isPublic, CancellationToken ct = default)
    {
        var p = await db.Profiles.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null) return Result.Fail(ErrorCodes.NotFound, "Profile not found.");
        if (isPublic && string.IsNullOrWhiteSpace(p.Headline)) return Result.Fail(ErrorCodes.Validation, "Add a headline before making your profile public.");
        if (p.IsPublic == isPublic) return Result.Ok();
        var before = p.IsPublic;
        p.IsPublic = isPublic;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.ProfileVisibilityChanged, "Profile", userId.ToString(), new { from = before, to = isPublic });
        return Result.Ok();
    }

    public async Task<Result> ForceHideAsync(Guid adminId, Guid userId, string note, CancellationToken ct = default)
    {
        var p = await db.Profiles.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null) return Result.Fail(ErrorCodes.NotFound, "Profile not found.");
        p.IsPublic = false;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.ProfileHiddenAdmin, "Profile", userId.ToString(), new { note }, adminId);
        var text = (note ?? "").Trim(); if (text.Length > 700) text = text[..700];
        await notifications.NotifyAsync(new NotificationRequest(userId, NotificationType.SystemMessage, "Your public profile was hidden",
            $"An administrator hid your public profile. Note: {text}", "/candidate/profile"));
        return Result.Ok();
    }

    // ======[ Slug ]=========
    public async Task<Result> ChangeSlugAsync(Guid userId, string newSlug, CancellationToken ct = default)
    {
        var slug = (newSlug ?? "").Trim().ToLowerInvariant();
        if (!SlugRules.IsValid(slug)) return Result.Fail(ErrorCodes.Validation, "Use 3 to 60 lower-case letters, digits or single hyphens. Reserved words are not allowed.");
        var p = await db.Profiles.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null) return Result.Fail(ErrorCodes.NotFound, "Profile not found.");
        if (p.Slug == slug) return Result.Fail(ErrorCodes.Validation, "That is already your address.");
        var now = clock.UtcNow;
        if (!SlugRules.CanChange(p.SlugChangedAt, now)) return Result.Fail(ErrorCodes.Conflict, "You can change your address once every 90 days.");
        if (await db.Profiles.AnyAsync(x => x.Slug == slug, ct)) return Result.Fail(ErrorCodes.Conflict, "That address is already taken.");
        p.Slug = slug; p.SlugChangedAt = now;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) { return Result.Fail(ErrorCodes.Conflict, "That address is already taken."); }
        return Result.Ok();
    }

    public async Task<SlugCheck> IsSlugFreeAsync(Guid userId, string slug, CancellationToken ct = default)
    {
        var s = (slug ?? "").Trim().ToLowerInvariant();
        if (!SlugRules.IsValid(s)) return new(false, false, "Not a valid address.");
        var mine = await db.Profiles.AsNoTracking().Where(p => p.UserId == userId).Select(p => p.Slug).FirstOrDefaultAsync(ct);
        if (mine == s) return new(true, true, "This is your current address.");
        var taken = await db.Profiles.AsNoTracking().AnyAsync(p => p.Slug == s, ct);
        return new(true, !taken, taken ? "Already taken." : "Available.");
    }

    // ======[ CV preferences ]=========
    public async Task<Result> SaveCvPrefsAsync(Guid userId, string templateKey, IReadOnlyList<string>? sectionOrder,
        IReadOnlyCollection<string> validTemplateKeys, CancellationToken ct = default)
    {
        var key = (templateKey ?? "").Trim().ToLowerInvariant();
        if (!validTemplateKeys.Contains(key)) return Result.Fail(ErrorCodes.Validation, "Choose one of the listed templates.");
        var p = await db.Profiles.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (p is null) return Result.Fail(ErrorCodes.NotFound, "Profile not found.");
        p.TemplateKey = key;
        p.SectionOrderJson = SectionCatalog.ToJson(sectionOrder ?? []);
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
    private static bool IsEmail(string v) => MailAddress.TryCreate(v, out var a) && a.Address == v && v.Contains('.');
}
