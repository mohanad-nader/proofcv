using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Profiles;

namespace ProofCV.Application.Recruiting;

public sealed record RecruiterCompanyRequest(string CompanyName, string? CompanyWebsite, string? JobTitle, string? About);

public sealed class RecruiterProfileService(IAppDbContext db)
{
    public Task<RecruiterProfile?> GetAsync(Guid userId, CancellationToken ct = default) =>
        db.RecruiterProfiles.AsNoTracking().FirstOrDefaultAsync(r => r.UserId == userId, ct);

    public async Task<Result> SaveAsync(Guid userId, RecruiterCompanyRequest r, CancellationToken ct = default)
    {
        var name = (r.CompanyName ?? "").Trim(); var site = Clean(r.CompanyWebsite); var title = Clean(r.JobTitle); var about = Clean(r.About);
        if (name.Length is < 2 or > 200) return Result.Fail(ErrorCodes.Validation, "Company name must be 2 to 200 characters.");
        if (site is not null && (site.Length > 300 || !Uri.TryCreate(site, UriKind.Absolute, out var u) || u.Scheme is not ("http" or "https")))
            return Result.Fail(ErrorCodes.Validation, "Enter a website address starting with http:// or https://.");
        if (title?.Length > 120) return Result.Fail(ErrorCodes.Validation, "Job title is limited to 120 characters.");
        if (about?.Length > 1000) return Result.Fail(ErrorCodes.Validation, "About is limited to 1000 characters.");

        var row = await db.RecruiterProfiles.FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (row is null) { row = new RecruiterProfile { UserId = userId }; db.RecruiterProfiles.Add(row); }
        row.CompanyName = name; row.CompanyWebsite = site; row.JobTitle = title; row.About = about;
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private static string? Clean(string? v) => string.IsNullOrWhiteSpace(v) ? null : v.Trim();
}
