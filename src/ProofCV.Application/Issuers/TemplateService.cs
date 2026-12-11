using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Entities.Issuers;
namespace ProofCV.Application.Issuers;

public sealed record TemplateInput(string Name, string TitleText, string BodyText, int? ValidityMonths, string AccentColor);
public sealed record TemplateView(Guid Id, string Name, string TitleText, string BodyText, int? ValidityMonths, string AccentColor, bool IsActive);

public sealed class TemplateService(IAppDbContext db)
{
    private static readonly Regex Color = new("^#[0-9A-Fa-f]{6}$", RegexOptions.Compiled);
    private static TemplateView V(CertificateTemplate t) => new(t.Id, t.Name, t.TitleText, t.BodyText, t.ValidityMonths, t.AccentColor, t.IsActive);

    public async Task<IReadOnlyList<TemplateView>> ListAsync(Guid userId, bool activeOnly = false)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return [];
        return await db.CertificateTemplates.AsNoTracking().Where(t => t.OrganizationId == orgId && (!activeOnly || t.IsActive))
            .OrderBy(t => t.Name).Select(t => new TemplateView(t.Id, t.Name, t.TitleText, t.BodyText, t.ValidityMonths, t.AccentColor, t.IsActive)).ToListAsync();
    }
    public async Task<TemplateView?> GetAsync(Guid userId, Guid id)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return null;
        var t = await db.CertificateTemplates.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId);
        return t is null ? null : V(t);
    }

    private static string? Validate(TemplateInput i)
    {
        if ((i.Name?.Trim().Length ?? 0) is < 2 or > 120) return "Name must be 2 to 120 characters.";
        if ((i.TitleText?.Trim().Length ?? 0) is < 3 or > 200) return "Title must be 3 to 200 characters.";
        if ((i.BodyText?.Trim().Length ?? 0) is < 10 or > 1000) return "Body must be 10 to 1000 characters.";
        var unknown = TemplateRenderer.Unknown(i.TitleText).Concat(TemplateRenderer.Unknown(i.BodyText)).Distinct().ToList();
        if (unknown.Count > 0) return "Unknown placeholder: " + string.Join(", ", unknown);
        if (i.ValidityMonths is < 1 or > 120) return "Validity must be 1 to 120 months.";
        if (!Color.IsMatch(i.AccentColor ?? "")) return "Accent color must look like #RRGGBB.";
        return null;
    }

    public async Task<Result<Guid>> CreateAsync(Guid userId, TemplateInput i)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return Result<Guid>.Fail(ErrorCodes.Forbidden, "Not allowed.");
        var err = Validate(i); if (err is not null) return Result<Guid>.Fail(ErrorCodes.Validation, err);
        var t = new CertificateTemplate { OrganizationId = orgId.Value, Name = i.Name.Trim(), TitleText = i.TitleText.Trim(), BodyText = i.BodyText.Trim(), ValidityMonths = i.ValidityMonths, AccentColor = i.AccentColor.ToUpperInvariant() };
        db.CertificateTemplates.Add(t); await db.SaveChangesAsync();
        return Result<Guid>.Ok(t.Id);
    }
    public async Task<Result> UpdateAsync(Guid userId, Guid id, TemplateInput i)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return Result.Fail(ErrorCodes.Forbidden, "Not allowed.");
        var t = await db.CertificateTemplates.FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId);
        if (t is null) return Result.Fail(ErrorCodes.NotFound, "Template not found.");
        var err = Validate(i); if (err is not null) return Result.Fail(ErrorCodes.Validation, err);
        t.Name = i.Name.Trim(); t.TitleText = i.TitleText.Trim(); t.BodyText = i.BodyText.Trim(); t.ValidityMonths = i.ValidityMonths; t.AccentColor = i.AccentColor.ToUpperInvariant();
        await db.SaveChangesAsync(); return Result.Ok();
    }
    public async Task<Result> ToggleAsync(Guid userId, Guid id)
    {
        var orgId = await OrgScope.ApprovedOrgIdAsync(db, userId); if (orgId is null) return Result.Fail(ErrorCodes.Forbidden, "Not allowed.");
        var t = await db.CertificateTemplates.FirstOrDefaultAsync(x => x.Id == id && x.OrganizationId == orgId);
        if (t is null) return Result.Fail(ErrorCodes.NotFound, "Template not found.");
        t.IsActive = !t.IsActive; await db.SaveChangesAsync(); return Result.Ok();
    }
}
