namespace ProofCV.Application.Claims;

public sealed record ClaimListItem(Guid Id, string TypeKey, string TypeName, string TypeIcon, string Title, string? Organization, ClaimStatus Status, VerificationLevel Level,
    bool IsPublic, bool IsArchived, DateTime? ExpiresAt, DateTime StatusChangedAt, int SortOrder);
public sealed record EvidenceItemVm(Guid Id, EvidenceKind Kind, string Label, string? Url, string? FileName, long? SizeBytes, bool IsPublic);
public sealed record AttemptVm(Guid Id, VerificationMethod Method, AttemptOutcome Outcome, VerificationLevel? Level, DateTime StartedAt, DateTime? CompletedAt, string Verifier, string Note, DateTime? ExpiresAt);
public sealed record RefereeRequestVm(Guid Id, Guid ClaimId, string ClaimTitle, string RefereeName, string MaskedEmail, RefereeResponse State, DateTime ExpiresAt, DateTime? RespondedAt, int ReminderCount);
public sealed record ClaimDetail(Guid Id, ClaimTypeView Type, string Title, string? Organization, string? Description, DateTime? StartDate, DateTime? EndDate, bool IsCurrent,
    IReadOnlyDictionary<string, string> Data, ClaimStatus Status, VerificationLevel Level, DateTime? VerifiedAt, DateTime? ExpiresAt, bool IsPublic, bool IsArchived,
    IReadOnlyList<string> Skills, IReadOnlyList<EvidenceItemVm> Evidence, IReadOnlyList<AttemptVm> History, IReadOnlyList<VerificationMethod> AvailableMethods,
    IReadOnlyList<RefereeRequestVm> Referees, string LimitationText, Guid? CertificateId);
public sealed record ProfileHint(bool IsPublic, string? Slug, bool HasHeadline);

// ======[ ClaimQueries ]=========  read models for the candidate pages; every query filters by owner
public sealed class ClaimQueries(IAppDbContext db, IClock clock)
{
    public async Task<PagedResult<ClaimListItem>> ListAsync(Guid ownerId, int? typeId, ClaimStatus? status, bool archived, int page, int pageSize = 20, CancellationToken ct = default)
    {
        page = Math.Max(1, page); pageSize = Math.Clamp(pageSize, 1, 50);
        var q = db.Claims.AsNoTracking().Where(c => c.OwnerId == ownerId && c.IsArchived == archived);
        if (typeId is not null) q = q.Where(c => c.ClaimTypeId == typeId);
        if (status is not null) q = q.Where(c => c.Status == status);
        var total = await q.CountAsync(ct);
        var items = await q.OrderBy(c => c.SortOrder).ThenByDescending(c => c.CreatedAt).Skip((page - 1) * pageSize).Take(pageSize).Select(Project).ToListAsync(ct);
        return new PagedResult<ClaimListItem>(items, page, pageSize, total);
    }

    private static readonly System.Linq.Expressions.Expression<Func<Claim, ClaimListItem>> Project = c =>
        new ClaimListItem(c.Id, c.ClaimType!.Key, c.ClaimType.DisplayName, c.ClaimType.Icon, c.Title, c.Organization, c.Status, c.CurrentLevel, c.IsPublic, c.IsArchived, c.ExpiresAt, c.StatusChangedAt, c.SortOrder);

    public Task<ClaimStatus?> GetStatusAsync(Guid ownerId, Guid claimId, CancellationToken ct = default) =>
        db.Claims.AsNoTracking().Where(c => c.Id == claimId && c.OwnerId == ownerId).Select(c => (ClaimStatus?)c.Status).FirstOrDefaultAsync(ct);

    public async Task<Dictionary<ClaimStatus, int>> CountsByStatusAsync(Guid ownerId, CancellationToken ct = default) =>
        (await db.Claims.AsNoTracking().Where(c => c.OwnerId == ownerId && !c.IsArchived).GroupBy(c => c.Status).Select(g => new { g.Key, N = g.Count() }).ToListAsync(ct)).ToDictionary(x => x.Key, x => x.N);

    // Pending older than 7 days, Failed, Expired, Revoked, or expiring within 30 days. Max 8.
    public async Task<IReadOnlyList<ClaimListItem>> NeedsAttentionAsync(Guid ownerId, CancellationToken ct = default)
    {
        var now = clock.UtcNow; var pendingBefore = now.AddDays(-7); var soon = now.AddDays(30);
        return await db.Claims.AsNoTracking().Where(c => c.OwnerId == ownerId && !c.IsArchived &&
                ((c.Status == ClaimStatus.Pending && c.StatusChangedAt < pendingBefore) || c.Status == ClaimStatus.Failed || c.Status == ClaimStatus.Expired || c.Status == ClaimStatus.Revoked
                 || (c.Status == ClaimStatus.Verified && c.ExpiresAt != null && c.ExpiresAt <= soon)))
            .OrderBy(c => c.StatusChangedAt).Take(8).Select(Project).ToListAsync(ct);
    }

    public async Task<ProfileHint> GetProfileHintAsync(Guid userId, CancellationToken ct = default)
    {
        var p = await db.Profiles.AsNoTracking().Where(x => x.UserId == userId).Select(x => new { x.IsPublic, x.Slug, x.Headline }).FirstOrDefaultAsync(ct);
        return p is null ? new(false, null, false) : new(p.IsPublic, p.Slug, !string.IsNullOrWhiteSpace(p.Headline));
    }

    public async Task<ClaimDetail?> GetDetailAsync(Guid ownerId, Guid claimId, CancellationToken ct = default)
    {
        var c = await db.Claims.AsNoTracking().Include(x => x.ClaimType).Include(x => x.Skills).Include(x => x.Evidence).Include(x => x.Attempts)
            .FirstOrDefaultAsync(x => x.Id == claimId && x.OwnerId == ownerId, ct);
        if (c is null) return null;
        var type = new ClaimTypeView(c.ClaimType!.Id, c.ClaimType.Key, c.ClaimType.DisplayName, c.ClaimType.Icon, c.ClaimType.AllowedMethods, c.ClaimType.FieldSchemaJson);

        var history = c.Attempts.OrderByDescending(a => a.StartedAt)
            .Select(a => new AttemptVm(a.Id, a.Method, a.Outcome, a.ProducedLevel, a.StartedAt, a.CompletedAt, a.VerifierDisplay, AttemptNoteBuilder.Build(a.Method, a.Outcome, a.ResultJson), a.ExpiresAt)).ToList();

        var pendingCount = c.Attempts.Count(a => a.Outcome == AttemptOutcome.Pending);
        var pendingMethods = c.Attempts.Where(a => a.Outcome == AttemptOutcome.Pending).Select(a => a.Method).ToHashSet();
        var allowed = Enum.GetValues<VerificationMethod>().Where(m => m is not (VerificationMethod.None or VerificationMethod.SelfClaimed or VerificationMethod.AdminDecision) && (type.AllowedMethods & m) != 0)
            .Where(m => m == VerificationMethod.Referee || !pendingMethods.Contains(m)).ToList();      // several referee requests may run in parallel
        if (pendingCount >= 3) allowed.Clear();

        var referees = await db.RefereeRequests.AsNoTracking().Where(r => r.ClaimId == claimId).OrderByDescending(r => r.CreatedAt)
            .Select(r => new RefereeRequestVm(r.Id, r.ClaimId, c.Title, r.RefereeName, r.RefereeEmail, r.Response, r.ExpiresAt, r.RespondedAt, r.ReminderCount)).ToListAsync(ct);
        referees = referees.Select(r => r with { MaskedEmail = Mask(r.MaskedEmail) }).ToList();

        return new ClaimDetail(c.Id, type, c.Title, c.Organization, c.Description, c.StartDate, c.EndDate, c.IsCurrent, ClaimFieldSchema.ReadData(c.DataJson), c.Status, c.CurrentLevel,
            c.VerifiedAt, c.ExpiresAt, c.IsPublic, c.IsArchived, c.Skills.OrderBy(s => s.SkillName).Select(s => s.SkillName).ToList(),
            c.Evidence.Where(e => e.RemovedAt == null).OrderBy(e => e.CreatedAt).Select(e => new EvidenceItemVm(e.Id, e.Kind, e.Label, e.Url, e.OriginalFileName, e.SizeBytes, e.IsPublic)).ToList(),
            history, allowed, referees, StatusLimitation(c.Status, c.CurrentLevel), c.CertificateId);
    }

    public async Task<IReadOnlyList<RefereeRequestVm>> ListRefereeRequestsAsync(Guid ownerId, CancellationToken ct = default)
    {
        var rows = await (from r in db.RefereeRequests.AsNoTracking() join c in db.Claims.AsNoTracking() on r.ClaimId equals c.Id where c.OwnerId == ownerId orderby r.CreatedAt descending
                          select new RefereeRequestVm(r.Id, c.Id, c.Title, r.RefereeName, r.RefereeEmail, r.Response, r.ExpiresAt, r.RespondedAt, r.ReminderCount)).Take(100).ToListAsync(ct);
        return rows.Select(r => r with { MaskedEmail = Mask(r.MaskedEmail) }).ToList();
    }

    public static string Mask(string email)
    {
        var at = email.IndexOf('@');
        return at <= 0 ? "***" : email[0] + "***" + email[at..];
    }

    public static string StatusLimitation(ClaimStatus status, VerificationLevel level) => status switch
    {
        ClaimStatus.Revoked => "This claim or its credential was revoked. Earlier checks no longer count.",
        ClaimStatus.Expired => "The last verification has expired. Run a new check to restore it.",
        ClaimStatus.Verified => VerificationLabels.Limitation(level),
        _ => VerificationLabels.Limitation(VerificationLevel.SelfClaimed)
    };
}
