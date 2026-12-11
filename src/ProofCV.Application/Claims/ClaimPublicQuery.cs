namespace ProofCV.Application.Claims;

// ======[ ClaimPublicQuery ]=========  the only claim data D may show publicly. Never referee names or emails, stored paths, private evidence, error text.
public sealed class ClaimPublicQuery(IAppDbContext db) : IClaimPublicQuery
{
    public async Task<IReadOnlyList<PublicClaimView>> GetPublicClaimsAsync(Guid userId, CancellationToken ct = default)
    {
        var claims = await db.Claims.AsNoTracking().Include(c => c.ClaimType).Include(c => c.Skills).Include(c => c.Evidence).Include(c => c.Attempts)
            .Where(c => c.OwnerId == userId && c.IsPublic && !c.IsArchived).OrderBy(c => c.SortOrder).ThenByDescending(c => c.CreatedAt).ToListAsync(ct);
        var certIds = claims.Where(c => c.CertificateId != null).Select(c => c.CertificateId!.Value).ToList();
        var certPublic = certIds.Count == 0 ? [] : await db.Certificates.AsNoTracking().Where(c => certIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.PublicId, ct);

        return claims.Select(c => new PublicClaimView(
            c.Id, c.ClaimType!.Key, c.ClaimType.DisplayName, c.Title, c.Organization, c.Description, c.StartDate, c.EndDate, c.IsCurrent, c.Status, c.CurrentLevel, c.VerifiedAt, c.ExpiresAt,
            c.Skills.OrderBy(s => s.SkillName).Select(s => s.SkillName).ToList(),
            c.Evidence.Where(e => e.IsPublic && e.RemovedAt == null && e.Kind != EvidenceKind.File).Select(e => new PublicEvidenceView(e.Kind, e.Label, e.Url)).ToList(),
            c.Attempts.OrderByDescending(a => a.StartedAt).Select(a => new PublicAttemptView(a.Method, a.Outcome, a.ProducedLevel, a.CompletedAt ?? a.StartedAt, PublicVerifier(a), AttemptNoteBuilder.Build(a.Method, a.Outcome, a.ResultJson))).ToList(),
            ClaimQueries.StatusLimitation(c.Status, c.CurrentLevel),
            c.CertificateId is { } id && certPublic.TryGetValue(id, out var pid) ? pid : null)).ToList();
    }

    public async Task<IReadOnlyList<CvClaimView>> GetClaimsForCvAsync(Guid ownerId, IReadOnlyList<Guid>? onlyIds, CancellationToken ct = default)
    {
        var q = db.Claims.AsNoTracking().Include(c => c.ClaimType).Include(c => c.Skills).Where(c => c.OwnerId == ownerId && !c.IsArchived);
        if (onlyIds is not null) q = q.Where(c => onlyIds.Contains(c.Id));
        var rows = await q.OrderBy(c => c.SortOrder).ToListAsync(ct);
        return rows.Select(c => new CvClaimView(c.Id, c.ClaimType!.Key, c.Title, c.Organization, c.Description, c.StartDate, c.EndDate, c.IsCurrent, c.CurrentLevel, c.Status, c.VerifiedAt, c.IsPublic,
            c.Skills.OrderBy(s => s.SkillName).Select(s => s.SkillName).ToList())).ToList();
    }

    // referee names and email-challenge addresses stay private; the verifier text is generic for those methods
    private static string PublicVerifier(VerificationAttempt a) => a.Method switch
    {
        VerificationMethod.Referee => "Referee",
        VerificationMethod.Email => "Email control check",
        VerificationMethod.AdminDecision => "Platform administrator",
        _ => a.VerifierDisplay
    };
}
