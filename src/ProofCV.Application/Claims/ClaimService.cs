using System.Text.Json;

namespace ProofCV.Application.Claims;

// ======[ ClaimService ]=========  owner id always comes from the caller; every query filters by it
public sealed class ClaimService(IAppDbContext db, IVerificationRecorder recorder, IClock clock) : IClaimService
{
    public async Task<IReadOnlyList<ClaimTypeView>> GetTypesAsync(CancellationToken ct = default) =>
        await db.ClaimTypes.AsNoTracking().Where(t => t.IsActive).OrderBy(t => t.SortOrder)
            .Select(t => new ClaimTypeView(t.Id, t.Key, t.DisplayName, t.Icon, t.AllowedMethods, t.FieldSchemaJson)).ToListAsync(ct);

    public async Task<Result<Guid>> CreateAsync(Guid ownerId, CreateClaimRequest r, CancellationToken ct = default)
    {
        var type = await db.ClaimTypes.AsNoTracking().FirstOrDefaultAsync(t => t.Id == r.ClaimTypeId && t.IsActive, ct);
        if (type is null) return Result<Guid>.Fail(ErrorCodes.Validation, "Unknown claim type.");
        var valid = ClaimValidator.Validate(r.Title, r.Organization, r.Description, r.StartDate, r.EndDate, ClaimFieldSchema.Parse(type.FieldSchemaJson), r.Data);
        if (!valid.Succeeded) return Result<Guid>.Fail(valid.ErrorCode!, valid.Error!);
        if (r.CertificateId is not null && !await db.Certificates.AnyAsync(c => c.Id == r.CertificateId && c.RecipientUserId == ownerId, ct)) return Result<Guid>.Fail(ErrorCodes.NotFound, "Certificate not found.");

        var now = clock.UtcNow;
        var next = (await db.Claims.Where(c => c.OwnerId == ownerId).MaxAsync(c => (int?)c.SortOrder, ct) ?? -1) + 1;
        var claim = new Claim
        {
            OwnerId = ownerId, ClaimTypeId = type.Id, Title = r.Title.Trim(), Organization = Clean(r.Organization), Description = Clean(r.Description),
            StartDate = r.StartDate, EndDate = r.IsCurrent ? null : r.EndDate, IsCurrent = r.IsCurrent,
            DataJson = valid.Value!.Count == 0 ? null : JsonSerializer.Serialize(valid.Value),
            Status = ClaimStatus.SelfClaimed, CurrentLevel = VerificationLevel.SelfClaimed, StatusChangedAt = now,
            IsPublic = false, SortOrder = next, CertificateId = r.CertificateId
        };
        foreach (var (key, name) in SkillNormalizer.NormalizeMany(r.Skills)) claim.Skills.Add(new ClaimSkill { SkillKey = key, SkillName = name });
        db.Claims.Add(claim);
        await db.SaveChangesAsync(ct);
        return Result<Guid>.Ok(claim.Id);
    }

    public async Task<Result> UpdateAsync(Guid ownerId, Guid claimId, UpdateClaimRequest r, CancellationToken ct = default)
    {
        var claim = await db.Claims.Include(c => c.Skills).Include(c => c.ClaimType).FirstOrDefaultAsync(c => c.Id == claimId && c.OwnerId == ownerId, ct);
        if (claim is null) return Result.Fail(ErrorCodes.NotFound, "Claim not found.");
        var valid = ClaimValidator.Validate(r.Title, r.Organization, r.Description, r.StartDate, r.EndDate, ClaimFieldSchema.Parse(claim.ClaimType!.FieldSchemaJson), r.Data);
        if (!valid.Succeeded) return Result.Fail(valid.ErrorCode!, valid.Error!);

        var newTitle = r.Title.Trim(); var newOrg = Clean(r.Organization);
        var newEnd = r.IsCurrent ? null : r.EndDate;
        var oldData = ClaimFieldSchema.ReadData(claim.DataJson);
        var identityChanged = claim.Title != newTitle || claim.Organization != newOrg || claim.StartDate != r.StartDate || claim.EndDate != newEnd
            || ClaimFieldSchema.IdentityDataKeys.Any(k => oldData.GetValueOrDefault(k) != valid.Value!.GetValueOrDefault(k));

        claim.Title = newTitle; claim.Organization = newOrg; claim.Description = Clean(r.Description);
        claim.StartDate = r.StartDate; claim.EndDate = newEnd; claim.IsCurrent = r.IsCurrent;
        claim.DataJson = valid.Value!.Count == 0 ? null : JsonSerializer.Serialize(valid.Value);
        db.ClaimSkills.RemoveRange(claim.Skills);
        await db.SaveChangesAsync(ct);                       // delete first: same (ClaimId, SkillKey) keys may come back below
        foreach (var (key, name) in SkillNormalizer.NormalizeMany(r.Skills)) db.ClaimSkills.Add(new ClaimSkill { ClaimId = claim.Id, SkillKey = key, SkillName = name });
        await db.SaveChangesAsync(ct);

        if (identityChanged) await ResetVerificationAsync(claim.Id, ct);       // decision 7
        return Result.Ok();
    }

    // Verified status must not survive changed content: close pending checks, supersede every active success with a neutral Expired row.
    private async Task ResetVerificationAsync(Guid claimId, CancellationToken ct)
    {
        var now = clock.UtcNow;
        await db.EmailChallenges.Where(e => e.ClaimId == claimId && e.ConsumedAt == null).ExecuteUpdateAsync(s => s.SetProperty(e => e.ConsumedAt, now), ct);
        await db.RefereeRequests.Where(q => q.ClaimId == claimId && q.Response == RefereeResponse.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(q => q.Response, RefereeResponse.Cancelled).SetProperty(q => q.ConsumedAt, now), ct);

        var pending = await db.VerificationAttempts.Where(a => a.ClaimId == claimId && a.Outcome == AttemptOutcome.Pending).Select(a => a.Id).ToListAsync(ct);
        foreach (var id in pending)
            try { await recorder.CompleteAsync(id, new CompleteAttemptRequest(AttemptOutcome.Expired, null, null, null, "claim edited"), ct); } catch (InvalidOperationException) { /* completed meanwhile */ }

        var actives = await db.VerificationAttempts.Where(a => a.ClaimId == claimId && a.Outcome == AttemptOutcome.Succeeded
            && !db.VerificationAttempts.Any(x => x.SupersedesAttemptId == a.Id)).Select(a => a.Id).ToListAsync(ct);
        foreach (var id in actives) await recorder.SupersedeAsync(claimId, id, AttemptOutcome.Expired, "claim edited", ct);
        await recorder.RecomputeAsync(claimId, ct);
    }

    public async Task<Result> ArchiveAsync(Guid ownerId, Guid claimId, bool archived, CancellationToken ct = default)
    {
        var n = await db.Claims.Where(c => c.Id == claimId && c.OwnerId == ownerId).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsArchived, archived).SetProperty(c => c.UpdatedAt, clock.UtcNow), ct);
        return n == 0 ? Result.Fail(ErrorCodes.NotFound, "Claim not found.") : Result.Ok();
    }

    public async Task<Result> SetVisibilityAsync(Guid ownerId, Guid claimId, bool isPublic, CancellationToken ct = default)
    {
        var n = await db.Claims.Where(c => c.Id == claimId && c.OwnerId == ownerId).ExecuteUpdateAsync(s => s.SetProperty(c => c.IsPublic, isPublic).SetProperty(c => c.UpdatedAt, clock.UtcNow), ct);
        return n == 0 ? Result.Fail(ErrorCodes.NotFound, "Claim not found.") : Result.Ok();
    }

    public async Task<Result> ReorderAsync(Guid ownerId, IReadOnlyList<Guid> claimIdsInOrder, CancellationToken ct = default)
    {
        var ids = claimIdsInOrder.Distinct().ToList();
        var mine = await db.Claims.Where(c => c.OwnerId == ownerId && ids.Contains(c.Id)).ToListAsync(ct);     // foreign ids are silently ignored
        foreach (var c in mine) c.SortOrder = ids.IndexOf(c.Id);
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    private static string? Clean(string? s) => string.IsNullOrWhiteSpace(s) ? null : s.Trim();
}
