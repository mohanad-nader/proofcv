namespace ProofCV.Application.Claims;

public sealed record EvidenceDownload(Guid OwnerId, string StoredPath, string ContentType, string FileName);

// ======[ EvidenceService ]=========
public sealed class EvidenceService(IAppDbContext db, IFileStorage storage, IPlatformPolicy policy, IAuditLogger audit, IClock clock) : IEvidenceService
{
    private async Task<bool> OwnsAsync(Guid ownerId, Guid claimId, CancellationToken ct) => await db.Claims.AnyAsync(c => c.Id == claimId && c.OwnerId == ownerId, ct);

    public async Task<Result<Guid>> AddFileAsync(Guid ownerId, Guid claimId, string label, Stream content, string fileName, CancellationToken ct = default)
    {
        if (!await OwnsAsync(ownerId, claimId, ct)) return Result<Guid>.Fail(ErrorCodes.NotFound, "Claim not found.");
        label = label?.Trim() ?? "";
        if (label.Length is 0 or > 200) return Result<Guid>.Fail(ErrorCodes.Validation, "Label is required (max 200 characters).");
        var p = await policy.GetAsync(ct);
        if (await db.EvidenceItems.CountAsync(e => e.ClaimId == claimId && e.RemovedAt == null, ct) >= p.MaxEvidencePerClaim)
            return Result<Guid>.Fail(ErrorCodes.Validation, $"A claim can have at most {p.MaxEvidencePerClaim} evidence items.");

        // read at most MaxUploadBytes + 1 so oversize is detected without buffering a huge upload
        using var buffer = new MemoryStream();
        var chunk = new byte[81920]; int read;
        while ((read = await content.ReadAsync(chunk, ct)) > 0)
        {
            await buffer.WriteAsync(chunk.AsMemory(0, read), ct);
            if (buffer.Length > p.MaxUploadBytes) return Result<Guid>.Fail(ErrorCodes.Validation, $"The file is larger than {p.MaxUploadBytes / 1_048_576.0:0.#} MB.");
        }
        if (buffer.Length == 0) return Result<Guid>.Fail(ErrorCodes.Validation, "The file is empty.");
        var head = new byte[Math.Min(16, (int)buffer.Length)]; Array.Copy(buffer.GetBuffer(), head, head.Length);   // array, not Span: async method
        var (mime, error) = EvidenceValidator.CheckFile(fileName, head);
        if (error is not null) return Result<Guid>.Fail(ErrorCodes.Validation, error);

        buffer.Position = 0;
        var stored = await storage.SaveAsync(buffer, fileName, mime!, "evidence", ct);
        var ev = new Evidence { ClaimId = claimId, Kind = EvidenceKind.File, Label = label, StoredPath = stored.StoredPath, OriginalFileName = stored.OriginalName,
            ContentType = mime, SizeBytes = stored.SizeBytes, Sha256 = stored.Sha256, IsPublic = false };
        db.EvidenceItems.Add(ev);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.EvidenceUploaded, "Evidence", ev.Id.ToString(), new { claimId, size = stored.SizeBytes }, ct: ct);
        return Result<Guid>.Ok(ev.Id);
    }

    public async Task<Result<Guid>> AddUrlAsync(Guid ownerId, Guid claimId, string label, string url, bool isPublic, CancellationToken ct = default)
    {
        if (!await OwnsAsync(ownerId, claimId, ct)) return Result<Guid>.Fail(ErrorCodes.NotFound, "Claim not found.");
        label = label?.Trim() ?? "";
        if (label.Length is 0 or > 200) return Result<Guid>.Fail(ErrorCodes.Validation, "Label is required (max 200 characters).");
        if (EvidenceValidator.CheckUrl(url) is { } err) return Result<Guid>.Fail(ErrorCodes.Validation, err);
        var p = await policy.GetAsync(ct);
        if (await db.EvidenceItems.CountAsync(e => e.ClaimId == claimId && e.RemovedAt == null, ct) >= p.MaxEvidencePerClaim)
            return Result<Guid>.Fail(ErrorCodes.Validation, $"A claim can have at most {p.MaxEvidencePerClaim} evidence items.");
        var ev = new Evidence { ClaimId = claimId, Kind = EvidenceKind.Url, Label = label, Url = url.Trim(), IsPublic = isPublic };
        db.EvidenceItems.Add(ev);
        await db.SaveChangesAsync(ct);
        await audit.LogAsync(AuditActions.EvidenceUploaded, "Evidence", ev.Id.ToString(), new { claimId, kind = "Url" }, ct: ct);
        return Result<Guid>.Ok(ev.Id);
    }

    public async Task<Result> SetPublicAsync(Guid ownerId, Guid claimId, Guid evidenceId, bool isPublic, CancellationToken ct = default)
    {
        var ev = await (from e in db.EvidenceItems join c in db.Claims on e.ClaimId equals c.Id where e.Id == evidenceId && e.ClaimId == claimId && c.OwnerId == ownerId && e.RemovedAt == null select e).FirstOrDefaultAsync(ct);
        if (ev is null) return Result.Fail(ErrorCodes.NotFound, "Evidence not found.");
        if (isPublic && ev.Kind == EvidenceKind.File) return Result.Fail(ErrorCodes.Validation, "Uploaded files can never be made public.");
        ev.IsPublic = isPublic;
        await db.SaveChangesAsync(ct);
        return Result.Ok();
    }

    public async Task<Result> RemoveAsync(Guid ownerId, Guid claimId, Guid evidenceId, CancellationToken ct = default)
    {
        var ev = await (from e in db.EvidenceItems join c in db.Claims on e.ClaimId equals c.Id where e.Id == evidenceId && e.ClaimId == claimId && c.OwnerId == ownerId && e.RemovedAt == null select e).FirstOrDefaultAsync(ct);
        if (ev is null) return Result.Fail(ErrorCodes.NotFound, "Evidence not found.");
        ev.RemovedAt = clock.UtcNow; ev.IsPublic = false;
        var path = ev.StoredPath; ev.StoredPath = null;
        await db.SaveChangesAsync(ct);
        if (path is not null) await storage.DeleteAsync(path, ct);
        await audit.LogAsync(AuditActions.EvidenceRemoved, "Evidence", evidenceId.ToString(), new { claimId }, ct: ct);
        return Result.Ok();
    }

    // returns the info needed to stream a file; the caller decides who may download (owner via ClaimOwner policy, or Admin)
    public async Task<EvidenceDownload?> FindForDownloadAsync(Guid evidenceId, CancellationToken ct = default) =>
        await (from e in db.EvidenceItems.AsNoTracking() join c in db.Claims.AsNoTracking() on e.ClaimId equals c.Id
               where e.Id == evidenceId && e.RemovedAt == null && e.Kind == EvidenceKind.File && e.StoredPath != null
               select new EvidenceDownload(c.OwnerId, e.StoredPath!, e.ContentType ?? "application/octet-stream", e.OriginalFileName ?? "evidence")).FirstOrDefaultAsync(ct);
}

public interface IEvidenceService
{
    Task<Result<Guid>> AddFileAsync(Guid ownerId, Guid claimId, string label, Stream content, string fileName, CancellationToken ct = default);
    Task<Result<Guid>> AddUrlAsync(Guid ownerId, Guid claimId, string label, string url, bool isPublic, CancellationToken ct = default);
    Task<Result> SetPublicAsync(Guid ownerId, Guid claimId, Guid evidenceId, bool isPublic, CancellationToken ct = default);
    Task<Result> RemoveAsync(Guid ownerId, Guid claimId, Guid evidenceId, CancellationToken ct = default);
}
