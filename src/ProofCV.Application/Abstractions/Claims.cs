namespace ProofCV.Application.Abstractions;

// ======[ Claims.cs ]=========  (implemented by B)
public interface IClaimService
{
    Task<Result<Guid>> CreateAsync(Guid ownerId, CreateClaimRequest request, CancellationToken ct = default);
    Task<Result> UpdateAsync(Guid ownerId, Guid claimId, UpdateClaimRequest request, CancellationToken ct = default);
    Task<Result> ArchiveAsync(Guid ownerId, Guid claimId, bool archived, CancellationToken ct = default);
    Task<Result> SetVisibilityAsync(Guid ownerId, Guid claimId, bool isPublic, CancellationToken ct = default);
    Task<Result> ReorderAsync(Guid ownerId, IReadOnlyList<Guid> claimIdsInOrder, CancellationToken ct = default);
    Task<IReadOnlyList<ClaimTypeView>> GetTypesAsync(CancellationToken ct = default);
}

public sealed record CreateClaimRequest(int ClaimTypeId, string Title, string? Organization, string? Description,
    DateTime? StartDate, DateTime? EndDate, bool IsCurrent, IReadOnlyDictionary<string, string>? Data, IReadOnlyList<string>? Skills, Guid? CertificateId = null);
public sealed record UpdateClaimRequest(string Title, string? Organization, string? Description, DateTime? StartDate, DateTime? EndDate,
    bool IsCurrent, IReadOnlyDictionary<string, string>? Data, IReadOnlyList<string>? Skills);
public sealed record ClaimTypeView(int Id, string Key, string DisplayName, string Icon, VerificationMethod AllowedMethods, string FieldSchemaJson);

// Cross-agent read model for public pages (D uses it, C does not)
public sealed record PublicClaimView(Guid ClaimId, string TypeKey, string TypeName, string Title, string? Organization, string? Description,
    DateTime? StartDate, DateTime? EndDate, bool IsCurrent, ClaimStatus Status, VerificationLevel Level, DateTime? VerifiedAt, DateTime? ExpiresAt,
    IReadOnlyList<string> Skills, IReadOnlyList<PublicEvidenceView> Evidence, IReadOnlyList<PublicAttemptView> History,
    string LimitationText, string? CertificatePublicId);
public sealed record PublicEvidenceView(EvidenceKind Kind, string Label, string? Url);           // files never listed with a URL
public sealed record PublicAttemptView(VerificationMethod Method, AttemptOutcome Outcome, VerificationLevel? Level, DateTime At, string VerifierDisplay, string Note);

public interface IClaimPublicQuery
{
    Task<IReadOnlyList<PublicClaimView>> GetPublicClaimsAsync(Guid userId, CancellationToken ct = default);                     // IsPublic && !IsArchived, ordered by SortOrder
    Task<IReadOnlyList<CvClaimView>> GetClaimsForCvAsync(Guid ownerId, IReadOnlyList<Guid>? onlyIds, CancellationToken ct = default);   // owner export, includes private if requested
}

public sealed record CvClaimView(Guid ClaimId, string TypeKey, string Title, string? Organization, string? Description,
    DateTime? StartDate, DateTime? EndDate, bool IsCurrent, VerificationLevel Level, ClaimStatus Status, DateTime? VerifiedAt, bool IsPublic, IReadOnlyList<string> Skills);
