namespace ProofCV.Domain.Entities.Claims;

public class ClaimType
{
    public int Id { get; set; } public string Key { get; set; } = ""; public string DisplayName { get; set; } = ""; public string Icon { get; set; } = "";
    public VerificationMethod AllowedMethods { get; set; } public string FieldSchemaJson { get; set; } = "[]";
    public int SortOrder { get; set; } public bool IsActive { get; set; } = true;
}

public class Claim : BaseEntity, IHasUpdatedAt
{
    public Guid OwnerId { get; set; } public ApplicationUser? Owner { get; set; }
    public int ClaimTypeId { get; set; } public ClaimType? ClaimType { get; set; }
    public string Title { get; set; } = ""; public string? Organization { get; set; } public string? Description { get; set; }
    public DateTime? StartDate { get; set; } public DateTime? EndDate { get; set; } public bool IsCurrent { get; set; }
    public string? DataJson { get; set; }
    public ClaimStatus Status { get; set; } = ClaimStatus.SelfClaimed;
    public VerificationLevel CurrentLevel { get; set; } = VerificationLevel.SelfClaimed;
    public DateTime StatusChangedAt { get; set; } public DateTime? VerifiedAt { get; set; } public DateTime? ExpiresAt { get; set; }
    public bool IsPublic { get; set; } public bool IsArchived { get; set; } public int SortOrder { get; set; }
    public Guid? CertificateId { get; set; } public Certificate? Certificate { get; set; }
    public DateTime UpdatedAt { get; set; } public byte[] RowVersion { get; set; } = [];
    public List<ClaimSkill> Skills { get; set; } = []; public List<Evidence> Evidence { get; set; } = []; public List<VerificationAttempt> Attempts { get; set; } = [];
}

public class ClaimSkill { public Guid ClaimId { get; set; } public string SkillKey { get; set; } = ""; public string SkillName { get; set; } = ""; }

public class Evidence : BaseEntity
{
    public Guid ClaimId { get; set; } public EvidenceKind Kind { get; set; } public string Label { get; set; } = "";
    public string? Url { get; set; } public string? StoredPath { get; set; } public string? OriginalFileName { get; set; }
    public string? ContentType { get; set; } public long? SizeBytes { get; set; } public string? Sha256 { get; set; }
    public Guid? CertificateId { get; set; } public bool IsPublic { get; set; } public DateTime? RemovedAt { get; set; }
}

public class VerificationAttempt : BaseEntity
{
    public Guid ClaimId { get; set; } public VerificationMethod Method { get; set; } public AttemptOutcome Outcome { get; set; }
    public VerificationLevel? ProducedLevel { get; set; } public string SourceKey { get; set; } = ""; public string VerifierDisplay { get; set; } = "";
    public DateTime StartedAt { get; set; } public DateTime? CompletedAt { get; set; } public DateTime? ExpiresAt { get; set; }
    public string? ResultJson { get; set; } public string? ErrorMessage { get; set; }
    public Guid? SupersedesAttemptId { get; set; } public Guid? RequestedByUserId { get; set; }
}

public class EmailChallenge : BaseEntity
{
    public Guid ClaimId { get; set; } public Guid AttemptId { get; set; } public string Email { get; set; } = "";
    public string TokenHash { get; set; } = ""; public DateTime ExpiresAt { get; set; } public DateTime? ConsumedAt { get; set; } public int FailedAttempts { get; set; }
}

public class RefereeRequest : BaseEntity
{
    public Guid ClaimId { get; set; } public Claim? Claim { get; set; } public Guid AttemptId { get; set; } public Guid RequestedByUserId { get; set; }
    public string RefereeName { get; set; } = ""; public string RefereeEmail { get; set; } = ""; public string TokenHash { get; set; } = "";
    public DateTime? SentAt { get; set; } public DateTime ExpiresAt { get; set; }
    public RefereeResponse Response { get; set; } = RefereeResponse.Pending; public DateTime? RespondedAt { get; set; }
    public string? ReasonText { get; set; } public DateTime? ConsumedAt { get; set; } public string? ResponderIpHash { get; set; } public int ReminderCount { get; set; }
}

public class TrustScoreSnapshot
{
    public Guid UserId { get; set; } public int Score { get; set; } public string Band { get; set; } = "";
    public int FormulaVersion { get; set; } public DateTime ComputedAt { get; set; } public string BreakdownJson { get; set; } = "{}";
}

public class ScoreWeight
{
    public VerificationLevel Level { get; set; } public int Points { get; set; } public int Cap { get; set; } public int Version { get; set; } = 1;
    public DateTime UpdatedAt { get; set; } public Guid? UpdatedById { get; set; }
}

public class KnownCertificateProvider { public int Id { get; set; } public string Name { get; set; } = ""; public string Domain { get; set; } = ""; public bool IsActive { get; set; } = true; public string? Notes { get; set; } }
public class TrustedEmailDomain { public int Id { get; set; } public string Domain { get; set; } = ""; public string InstitutionName { get; set; } = ""; public EmailDomainKind Kind { get; set; } public bool IsActive { get; set; } = true; }
