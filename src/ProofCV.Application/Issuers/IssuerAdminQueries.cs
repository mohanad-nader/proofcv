using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;
namespace ProofCV.Application.Issuers;

public sealed record IssuerQueueRow(Guid Id, string Name, IssuerStatus Status, string ApplicantEmail, DateTime CreatedAt);
public sealed record IssuerQueueDetail(Guid Id, string Name, string? Description, string? Website, string ContactEmail, string? ApplicationNote, IssuerStatus Status,
    string? ReviewNote, DateTime? ReviewedAt, string ApplicantEmail, IReadOnlyList<string> Domains, bool DomainMatches, DateTime CreatedAt);

public sealed class IssuerAdminQueries(IAppDbContext db)
{
    public async Task<PagedResult<IssuerQueueRow>> ListAsync(IssuerStatus? status, int page, int pageSize = 20)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var q = db.Organizations.AsNoTracking().Where(o => status == null || o.Status == status);
        var total = await q.CountAsync();
        var orgs = await q.OrderBy(o => o.Status).ThenByDescending(o => o.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize)
            .Select(o => new { o.Id, o.Name, o.Status, o.CreatedAt, OwnerId = o.Members.OrderByDescending(m => m.IsOwner).Select(m => (Guid?)m.UserId).FirstOrDefault() }).ToListAsync();
        var ids = orgs.Where(o => o.OwnerId != null).Select(o => o.OwnerId!.Value).Distinct().ToList();
        var emails = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).Select(u => new { u.Id, u.Email }).ToDictionaryAsync(u => u.Id, u => u.Email ?? "");
        var rows = orgs.Select(o => new IssuerQueueRow(o.Id, o.Name, o.Status, o.OwnerId is { } id && emails.TryGetValue(id, out var e) ? e : "", o.CreatedAt)).ToList();
        return new PagedResult<IssuerQueueRow>(rows, page, pageSize, total);
    }

    public async Task<IssuerQueueDetail?> GetAsync(Guid id)
    {
        var o = await db.Organizations.AsNoTracking().Include(x => x.Domains).Include(x => x.Members).FirstOrDefaultAsync(x => x.Id == id);
        if (o is null) return null;
        var ownerId = (o.Members.FirstOrDefault(m => m.IsOwner) ?? o.Members.FirstOrDefault())?.UserId;
        var email = ownerId is null ? "" : await db.Users.AsNoTracking().Where(u => u.Id == ownerId).Select(u => u.Email).FirstOrDefaultAsync() ?? "";
        var host = email.Contains('@') ? email[(email.LastIndexOf('@') + 1)..].ToLowerInvariant() : "";
        var domains = o.Domains.Select(d => d.Domain).OrderBy(d => d).ToList();
        var match = host.Length > 0 && domains.Any(d => host == d || host.EndsWith("." + d, StringComparison.Ordinal));
        return new IssuerQueueDetail(o.Id, o.Name, o.Description, o.Website, o.ContactEmail, o.ApplicationNote, o.Status, o.ReviewNote, o.ReviewedAt, email, domains, match, o.CreatedAt);
    }
}
