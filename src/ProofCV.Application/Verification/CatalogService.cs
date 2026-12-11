using System.Text.RegularExpressions;

namespace ProofCV.Application.Verification;

public sealed record ProviderRow(int Id, string Name, string Domain, bool IsActive);
public sealed record EmailDomainRow(int Id, string Domain, string InstitutionName, EmailDomainKind Kind, bool IsActive);

// ======[ CatalogService ]=========  admin CRUD for KnownCertificateProvider and TrustedEmailDomain. Deactivate instead of delete.
public sealed partial class CatalogService(IAppDbContext db, IAuditLogger audit)
{
    [GeneratedRegex(@"^[a-z0-9]([a-z0-9-]*[a-z0-9])?(\.[a-z0-9]([a-z0-9-]*[a-z0-9])?)+$")] private static partial Regex DomainRx();

    // lower-case, no scheme, no path, no port, no leading www.
    public static string? NormalizeDomain(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var d = raw.Trim().ToLowerInvariant();
        var i = d.IndexOf("://", StringComparison.Ordinal); if (i >= 0) d = d[(i + 3)..];
        d = d.Split('/', '?', '#')[0].Split(':')[0].Trim('.');
        if (d.StartsWith("www.", StringComparison.Ordinal)) d = d[4..];
        return d.Length <= 200 && DomainRx().IsMatch(d) ? d : null;
    }

    public async Task<IReadOnlyList<ProviderRow>> ListProvidersAsync(CancellationToken ct = default) =>
        await db.KnownCertificateProviders.AsNoTracking().OrderBy(p => p.Name).Select(p => new ProviderRow(p.Id, p.Name, p.Domain, p.IsActive)).ToListAsync(ct);

    public async Task<IReadOnlyList<EmailDomainRow>> ListEmailDomainsAsync(CancellationToken ct = default) =>
        await db.TrustedEmailDomains.AsNoTracking().OrderBy(d => d.Domain).Select(d => new EmailDomainRow(d.Id, d.Domain, d.InstitutionName, d.Kind, d.IsActive)).ToListAsync(ct);

    public async Task<Result> CreateProviderAsync(Guid adminId, string name, string domain, CancellationToken ct = default)
    {
        var (n, d, err) = CheckProvider(name, domain); if (err is not null) return err;
        if (await db.KnownCertificateProviders.AnyAsync(p => p.Domain == d, ct)) return Result.Fail(ErrorCodes.Conflict, "That domain is already in the list.");
        db.KnownCertificateProviders.Add(new KnownCertificateProvider { Name = n, Domain = d! });
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.CatalogUpdated, "KnownCertificateProvider", d, new { action = "create", name = n }, adminId, ct);
        return Result.Ok();
    }

    public async Task<Result> UpdateProviderAsync(Guid adminId, int id, string name, string domain, CancellationToken ct = default)
    {
        var (n, d, err) = CheckProvider(name, domain); if (err is not null) return err;
        var row = await db.KnownCertificateProviders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Provider not found.");
        if (await db.KnownCertificateProviders.AnyAsync(p => p.Domain == d && p.Id != id, ct)) return Result.Fail(ErrorCodes.Conflict, "That domain is already in the list.");
        row.Name = n; row.Domain = d!;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.CatalogUpdated, "KnownCertificateProvider", id.ToString(), new { action = "update", domain = d }, adminId, ct);
        return Result.Ok();
    }

    public async Task<Result> ToggleProviderAsync(Guid adminId, int id, CancellationToken ct = default)
    {
        var row = await db.KnownCertificateProviders.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Provider not found.");
        row.IsActive = !row.IsActive;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.CatalogUpdated, "KnownCertificateProvider", id.ToString(), new { action = "toggle", row.IsActive }, adminId, ct);
        return Result.Ok();
    }

    public async Task<Result> CreateEmailDomainAsync(Guid adminId, string domain, string institution, EmailDomainKind kind, CancellationToken ct = default)
    {
        var (i, d, err) = CheckDomain(domain, institution, kind); if (err is not null) return err;
        if (await db.TrustedEmailDomains.AnyAsync(x => x.Domain == d, ct)) return Result.Fail(ErrorCodes.Conflict, "That domain is already in the list.");
        db.TrustedEmailDomains.Add(new TrustedEmailDomain { Domain = d!, InstitutionName = i, Kind = kind });
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.CatalogUpdated, "TrustedEmailDomain", d, new { action = "create", kind }, adminId, ct);
        return Result.Ok();
    }

    public async Task<Result> UpdateEmailDomainAsync(Guid adminId, int id, string domain, string institution, EmailDomainKind kind, CancellationToken ct = default)
    {
        var (i, d, err) = CheckDomain(domain, institution, kind); if (err is not null) return err;
        var row = await db.TrustedEmailDomains.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Domain not found.");
        if (await db.TrustedEmailDomains.AnyAsync(x => x.Domain == d && x.Id != id, ct)) return Result.Fail(ErrorCodes.Conflict, "That domain is already in the list.");
        row.Domain = d!; row.InstitutionName = i; row.Kind = kind;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.CatalogUpdated, "TrustedEmailDomain", id.ToString(), new { action = "update", domain = d, kind }, adminId, ct);
        return Result.Ok();
    }

    public async Task<Result> ToggleEmailDomainAsync(Guid adminId, int id, CancellationToken ct = default)
    {
        var row = await db.TrustedEmailDomains.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Domain not found.");
        row.IsActive = !row.IsActive;
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.CatalogUpdated, "TrustedEmailDomain", id.ToString(), new { action = "toggle", row.IsActive }, adminId, ct);
        return Result.Ok();
    }

    private static (string Name, string? Domain, Result? Error) CheckProvider(string name, string domain)
    {
        var n = name?.Trim() ?? ""; var d = NormalizeDomain(domain);
        if (n.Length is < 1 or > 100) return (n, d, Result.Fail(ErrorCodes.Validation, "Name is required (max 100 characters)."));
        if (d is null) return (n, d, Result.Fail(ErrorCodes.Validation, "Enter a valid domain such as example.com."));
        return (n, d, null);
    }

    private static (string Institution, string? Domain, Result? Error) CheckDomain(string domain, string institution, EmailDomainKind kind)
    {
        var i = institution?.Trim() ?? ""; var d = NormalizeDomain(domain);
        if (i.Length is < 1 or > 150) return (i, d, Result.Fail(ErrorCodes.Validation, "Institution name is required (max 150 characters)."));
        if (d is null) return (i, d, Result.Fail(ErrorCodes.Validation, "Enter a valid domain such as example.edu."));
        if (!Enum.IsDefined(kind)) return (i, d, Result.Fail(ErrorCodes.Validation, "Unknown kind."));
        return (i, d, null);
    }
}
