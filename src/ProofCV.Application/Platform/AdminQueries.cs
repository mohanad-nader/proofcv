namespace ProofCV.Application.Platform;

public sealed record AdminOverview(
    IReadOnlyDictionary<string, int> UsersByRole, IReadOnlyDictionary<ClaimStatus, int> ClaimsByStatus,
    int PendingIssuers, int OpenDisputes, IReadOnlyDictionary<EmailStatus, int> EmailByStatus, IReadOnlyList<AuditLogEntry> RecentAudit);

public sealed record AuditFilter(DateTime? From, DateTime? To, string? Action, string? ActorEmail, string? TargetType, string? TargetId);

public sealed record JobHealth(string JobName, DateTime? LastStartedAt, DateTime? LastFinishedAt, bool? LastSuccess, int LastItems, string? LastError);
public sealed record HealthReport(IReadOnlyList<JobHealth> Jobs, int EmailPending, int EmailFailed, bool DatabaseOk, int ExternalLinkErrors, string Version, DateTime BuildTime);

// ======[ AdminQueries ]=========  read-only aggregate queries for the admin core pages (Part 8.6.1)
public sealed class AdminQueries(IAppDbContext db)
{
    public async Task<AdminOverview> GetOverviewAsync(CancellationToken ct = default)
    {
        var byRole = await (from ur in db.UserRoles join r in db.Roles on ur.RoleId equals r.Id group r by r.Name into g select new { Name = g.Key!, Count = g.Count() }).ToListAsync(ct);
        var claims = await db.Claims.AsNoTracking().GroupBy(c => c.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        var emails = await db.EmailOutbox.AsNoTracking().GroupBy(e => e.Status).Select(g => new { g.Key, Count = g.Count() }).ToListAsync(ct);
        return new AdminOverview(
            byRole.ToDictionary(x => x.Name, x => x.Count), claims.ToDictionary(x => x.Key, x => x.Count),
            await db.Organizations.AsNoTracking().CountAsync(o => o.Status == IssuerStatus.Pending, ct),
            await db.Disputes.AsNoTracking().CountAsync(d => d.Status == DisputeStatus.Open, ct),
            emails.ToDictionary(x => x.Key, x => x.Count),
            await db.AuditLogEntries.AsNoTracking().OrderByDescending(a => a.OccurredAt).Take(10).ToListAsync(ct));
    }

    public IQueryable<AuditLogEntry> AuditQuery(AuditFilter f)
    {
        var q = db.AuditLogEntries.AsNoTracking().AsQueryable();
        if (f.From is not null) q = q.Where(a => a.OccurredAt >= f.From);
        if (f.To is not null) q = q.Where(a => a.OccurredAt < f.To.Value.AddDays(1));
        if (!string.IsNullOrWhiteSpace(f.Action)) q = q.Where(a => a.Action == f.Action);
        if (!string.IsNullOrWhiteSpace(f.ActorEmail)) { var e = f.ActorEmail.Trim().ToLowerInvariant(); q = q.Where(a => a.ActorEmail != null && a.ActorEmail.ToLower().Contains(e)); }
        if (!string.IsNullOrWhiteSpace(f.TargetType)) q = q.Where(a => a.TargetType == f.TargetType);
        if (!string.IsNullOrWhiteSpace(f.TargetId)) q = q.Where(a => a.TargetId == f.TargetId);
        return q.OrderByDescending(a => a.OccurredAt).ThenByDescending(a => a.Id);
    }

    public async Task<PagedResult<AuditLogEntry>> AuditPageAsync(AuditFilter f, int page, int pageSize = 50, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var q = AuditQuery(f);
        var total = await q.CountAsync(ct);
        return new PagedResult<AuditLogEntry>(await q.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(ct), page, pageSize, total);
    }

    public async Task<HealthReport> GetHealthAsync(string version, DateTime buildTime, CancellationToken ct = default)
    {
        var logs = await db.JobRunLogs.AsNoTracking().OrderByDescending(l => l.StartedAt).Take(500).ToListAsync(ct);
        var jobs = logs.GroupBy(l => l.JobName).Select(g => g.First())
            .Select(l => new JobHealth(l.JobName, l.StartedAt, l.FinishedAt, l.FinishedAt is null ? null : l.Success, l.ItemsProcessed, l.Error)).OrderBy(j => j.JobName).ToList();
        bool dbOk; try { dbOk = await db.Database.CanConnectAsync(ct); } catch { dbOk = false; }
        return new HealthReport(jobs,
            await db.EmailOutbox.AsNoTracking().CountAsync(e => e.Status == EmailStatus.Pending, ct),
            await db.EmailOutbox.AsNoTracking().CountAsync(e => e.Status == EmailStatus.Failed, ct), dbOk,
            await db.ExternalAccountLinks.AsNoTracking().CountAsync(l => l.LastSyncError != null, ct), version, buildTime);
    }
}

public sealed record DisputeRow(Guid Id, DisputeType Type, DisputeStatus Status, string RaisedByEmail, string ReasonPreview, DateTime CreatedAt);
public sealed record DisputeDetail(Dispute Dispute, string RaisedByEmail, string TargetSummary, string? ResolvedByEmail);

// ======[ Dispute queue queries ]=========
public sealed class DisputeQueries(IAppDbContext db)
{
    public async Task<PagedResult<DisputeRow>> ListAsync(DisputeStatus? status, int page, int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var q = db.Disputes.AsNoTracking().AsQueryable();
        if (status is not null) q = q.Where(d => d.Status == status);
        var total = await q.CountAsync(ct);
        var rows = await (from d in q.OrderByDescending(d => d.CreatedAt).ThenByDescending(d => d.Id).Skip((page - 1) * pageSize).Take(pageSize)
                          join u in db.Users.AsNoTracking() on d.RaisedById equals u.Id
                          select new { d.Id, d.Type, d.Status, Email = u.Email, d.Reason, d.CreatedAt }).ToListAsync(ct);
        return new PagedResult<DisputeRow>(rows.Select(r => new DisputeRow(r.Id, r.Type, r.Status, r.Email ?? "",
            r.Reason.Length > 120 ? r.Reason[..120] + "..." : r.Reason, r.CreatedAt)).ToList(), page, pageSize, total);
    }

    public async Task<DisputeDetail?> GetAsync(Guid id, CancellationToken ct = default)
    {
        var d = await db.Disputes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (d is null) return null;
        var raiser = await db.Users.AsNoTracking().Where(u => u.Id == d.RaisedById).Select(u => u.Email).FirstOrDefaultAsync(ct);
        string? resolver = d.ResolvedById is null ? null : await db.Users.AsNoTracking().Where(u => u.Id == d.ResolvedById).Select(u => u.Email).FirstOrDefaultAsync(ct);

        string target = "(none)";
        if (d.ClaimId is not null)
        {
            var c = await db.Claims.AsNoTracking().Where(x => x.Id == d.ClaimId).Select(x => new { x.Title, x.Status, x.CurrentLevel }).FirstOrDefaultAsync(ct);
            if (c is not null) target = $"Claim \"{c.Title}\" ({VerificationLabels.Describe(c.Status)}, {VerificationLabels.DisplayName(c.CurrentLevel)})";
        }
        else if (d.CertificateId is not null)
        {
            var c = await db.Certificates.AsNoTracking().Where(x => x.Id == d.CertificateId).Select(x => new { x.PublicId, x.Title }).FirstOrDefaultAsync(ct);
            if (c is not null) target = $"Certificate {c.PublicId} \"{c.Title}\"";
        }
        else if (d.TargetUserId is not null)
        {
            var slug = await db.Profiles.AsNoTracking().Where(x => x.UserId == d.TargetUserId).Select(x => x.Slug).FirstOrDefaultAsync(ct);
            target = slug is null ? $"User {d.TargetUserId}" : $"Profile /p/{slug}";
        }
        return new DisputeDetail(d, raiser ?? "", target, resolver);
    }
}
