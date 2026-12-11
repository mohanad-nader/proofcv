using Microsoft.Extensions.Configuration;

namespace ProofCV.Application.Verification;

// ======[ VerificationRecorder ]=========  the ONLY writer of VerificationAttempt and of Claim.Status / CurrentLevel
public sealed class VerificationRecorder(IAppDbContext db, IClock clock, IAuditLogger audit, INotificationService notifications,
    ITrustScoreService trustScore, IConfiguration cfg) : IVerificationRecorder
{
    private const int MaxConcurrencyRetries = 3;

    // ======[ Append ]=========
    public async Task<Guid> AppendAsync(AppendAttemptRequest r, CancellationToken ct = default)
    {
        await using var tx = await BeginAsync(ct);
        var row = NewRow(r.ClaimId, r.Method, r.Outcome, r.Level, r.SourceKey, r.VerifierDisplay, r.ResultJson, r.ExpiresAt, r.ErrorMessage, null, r.RequestedByUserId, r.AttemptId);
        db.VerificationAttempts.Add(row);
        await db.SaveChangesAsync(ct);
        await RecomputeAsync(r.ClaimId, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return row.Id;
    }

    // ======[ Complete (Pending -> terminal, once) ]=========
    public async Task CompleteAsync(Guid attemptId, CompleteAttemptRequest r, CancellationToken ct = default)
    {
        if (r.Outcome == AttemptOutcome.Pending) throw new ArgumentException("Cannot complete an attempt as Pending.", nameof(r));
        var now = clock.UtcNow;
        var rows = await db.VerificationAttempts.Where(a => a.Id == attemptId && a.Outcome == AttemptOutcome.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.Outcome, r.Outcome).SetProperty(a => a.ProducedLevel, r.Level).SetProperty(a => a.CompletedAt, now)
                .SetProperty(a => a.ExpiresAt, r.ExpiresAt).SetProperty(a => a.ResultJson, r.ResultJson).SetProperty(a => a.ErrorMessage, Clip(r.ErrorMessage, 1000)), ct);
        if (rows == 0) throw new InvalidOperationException("The attempt is not pending (already completed or unknown).");
        if (!string.IsNullOrWhiteSpace(r.VerifierDisplay))
        {
            var display = Clip(r.VerifierDisplay, 200)!;
            await db.VerificationAttempts.Where(a => a.Id == attemptId).ExecuteUpdateAsync(s => s.SetProperty(a => a.VerifierDisplay, display), ct);
        }
        var claimId = await db.VerificationAttempts.AsNoTracking().Where(a => a.Id == attemptId).Select(a => a.ClaimId).FirstAsync(ct);
        await RecomputeAsync(claimId, ct);
    }

    // ======[ Supersede ]=========
    public async Task<Guid> SupersedeAsync(Guid claimId, Guid attemptId, AttemptOutcome newOutcome, string reason, CancellationToken ct = default)
    {
        await using var tx = await BeginAsync(ct);
        var id = await AddSupersedeRowAsync(claimId, attemptId, newOutcome, reason, ct);
        await RecomputeAsync(claimId, ct);
        if (tx is not null) await tx.CommitAsync(ct);
        return id;
    }

    public async Task SupersedeBySourceAsync(string sourceKey, AttemptOutcome newOutcome, string reason, CancellationToken ct = default)
    {
        var targets = await db.VerificationAttempts.AsNoTracking()
            .Where(a => a.SourceKey == sourceKey && a.Outcome == AttemptOutcome.Succeeded && !db.VerificationAttempts.Any(x => x.SupersedesAttemptId == a.Id))
            .Select(a => new { a.ClaimId, a.Id }).ToListAsync(ct);
        foreach (var t in targets) await SupersedeAsync(t.ClaimId, t.Id, newOutcome, reason, ct);
    }

    // ======[ Admin invalidation ]=========
    public async Task InvalidateByAdminAsync(Guid adminId, Guid claimId, string note, CancellationToken ct = default)
    {
        await using var tx = await BeginAsync(ct);
        var actives = await db.VerificationAttempts.AsNoTracking()
            .Where(a => a.ClaimId == claimId && a.Outcome == AttemptOutcome.Succeeded && !db.VerificationAttempts.Any(x => x.SupersedesAttemptId == a.Id))
            .Select(a => a.Id).ToListAsync(ct);
        foreach (var id in actives) await AddSupersedeRowAsync(claimId, id, AttemptOutcome.Revoked, note, ct);
        db.VerificationAttempts.Add(NewRow(claimId, VerificationMethod.AdminDecision, AttemptOutcome.Revoked, null, $"admin:{adminId}", "Platform administrator",
            System.Text.Json.JsonSerializer.Serialize(new { summary = "A platform administrator invalidated this claim." }), null, Clip(note, 1000), null, adminId, null));
        await db.SaveChangesAsync(ct);
        await RecomputeAsync(claimId, ct);
        await audit.LogAsync(AuditActions.ClaimInvalidatedAdmin, "Claim", claimId.ToString(), new { note }, actorOverride: adminId, ct: ct);
        if (tx is not null) await tx.CommitAsync(ct);
    }

    // ======[ Recompute ]=========  idempotent; audit, score and notification only when status or level changed
    public async Task RecomputeAsync(Guid claimId, CancellationToken ct = default)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { await RecomputeOnceAsync(claimId, ct); return; }
            catch (DbUpdateConcurrencyException) when (attempt < MaxConcurrencyRetries)
            {
                if (db is DbContext c) foreach (var e in c.ChangeTracker.Entries<Claim>().ToList()) e.State = EntityState.Detached;
            }
        }
    }

    private async Task RecomputeOnceAsync(Guid claimId, CancellationToken ct)
    {
        var claim = await db.Claims.FirstOrDefaultAsync(c => c.Id == claimId, ct);
        if (claim is null) return;
        // untracked on purpose: ExecuteUpdate (CompleteAsync) bypasses the change tracker, tracked copies would be stale
        var rows = await db.VerificationAttempts.AsNoTracking().Where(a => a.ClaimId == claimId)
            .Select(a => new AttemptRow(a.Id, a.Method, a.Outcome, a.ProducedLevel, a.SourceKey, a.StartedAt, a.CompletedAt, a.ExpiresAt, a.SupersedesAttemptId)).ToListAsync(ct);
        var res = ClaimStatusResolver.Resolve(rows, clock.UtcNow);

        var statusChanged = claim.Status != res.Status || claim.CurrentLevel != res.Level;
        var otherChanged = claim.VerifiedAt != res.VerifiedAt || claim.ExpiresAt != res.ExpiresAt;
        if (!statusChanged && !otherChanged) return;

        var from = claim.Status; var fromLevel = claim.CurrentLevel;
        claim.Status = res.Status; claim.CurrentLevel = res.Level; claim.VerifiedAt = res.VerifiedAt; claim.ExpiresAt = res.ExpiresAt;
        if (statusChanged) claim.StatusChangedAt = clock.UtcNow;
        await db.SaveChangesAsync(ct);
        if (!statusChanged) return;

        await audit.LogAsync(AuditActions.ClaimStatusChanged, "Claim", claim.Id.ToString(),
            new { from = from.ToString(), to = res.Status.ToString(), level = res.Level.ToString(), fromLevel = fromLevel.ToString() }, ct: ct);
        await trustScore.RecomputeAsync(claim.OwnerId, ct);
        if (res.Status is ClaimStatus.Verified or ClaimStatus.Failed or ClaimStatus.Revoked or ClaimStatus.Expired)
        {
            var baseUrl = (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/');
            await notifications.NotifyAsync(new NotificationRequest(claim.OwnerId, NotificationType.VerificationResult, $"Verification result: {claim.Title}",
                $"Your claim is now: {VerificationLabels.Describe(res.Status)}.", $"/candidate/claims/{claim.Id}", "verification-result",
                new Dictionary<string, string> { ["ClaimTitle"] = claim.Title, ["Status"] = VerificationLabels.Describe(res.Status), ["Link"] = $"{baseUrl}/candidate/claims/{claim.Id}" }), ct);
        }
    }

    // ======[ Helpers ]=========
    private async Task<Guid> AddSupersedeRowAsync(Guid claimId, Guid attemptId, AttemptOutcome newOutcome, string reason, CancellationToken ct)
    {
        if (newOutcome is not (AttemptOutcome.Revoked or AttemptOutcome.Expired)) throw new ArgumentException("Supersede outcome must be Revoked or Expired.", nameof(newOutcome));
        var existing = await db.VerificationAttempts.AsNoTracking().Where(a => a.SupersedesAttemptId == attemptId).Select(a => (Guid?)a.Id).FirstOrDefaultAsync(ct);
        if (existing is not null) return existing.Value;                                   // already superseded: no-op
        var target = await db.VerificationAttempts.AsNoTracking().FirstOrDefaultAsync(a => a.Id == attemptId && a.ClaimId == claimId, ct)
            ?? throw new InvalidOperationException("Attempt not found on this claim.");
        var row = NewRow(claimId, target.Method, newOutcome, target.ProducedLevel, target.SourceKey, target.VerifierDisplay, null, null, Clip(reason, 1000), attemptId, null, null);
        db.VerificationAttempts.Add(row);
        await db.SaveChangesAsync(ct);
        return row.Id;
    }

    private VerificationAttempt NewRow(Guid claimId, VerificationMethod method, AttemptOutcome outcome, VerificationLevel? level, string sourceKey, string verifier,
        string? resultJson, DateTime? expiresAt, string? error, Guid? supersedes, Guid? requestedBy, Guid? id)
    {
        var now = clock.UtcNow;
        var a = new VerificationAttempt
        {
            ClaimId = claimId, Method = method, Outcome = outcome, ProducedLevel = level, SourceKey = Clip(sourceKey, 120)!, VerifierDisplay = Clip(verifier, 200)!,
            StartedAt = now, CompletedAt = outcome == AttemptOutcome.Pending ? null : now, ExpiresAt = expiresAt, ResultJson = resultJson,
            ErrorMessage = Clip(error, 1000), SupersedesAttemptId = supersedes, RequestedByUserId = requestedBy
        };
        if (id is not null) a.Id = id.Value;
        return a;
    }

    private async Task<Microsoft.EntityFrameworkCore.Storage.IDbContextTransaction?> BeginAsync(CancellationToken ct) =>
        db.Database.CurrentTransaction is null ? await db.Database.BeginTransactionAsync(ct) : null;

    private static string? Clip(string? s, int max) => s is null ? null : s.Length <= max ? s : s[..max];
}
