namespace ProofCV.Domain.Entities.Issuers;

public class Organization : BaseEntity
{
    public string Name { get; set; } = ""; public string? Description { get; set; } public string? Website { get; set; } public string ContactEmail { get; set; } = "";
    public string? LogoPath { get; set; } public IssuerStatus Status { get; set; } public string? ApplicationNote { get; set; }
    public Guid? ReviewedById { get; set; } public DateTime? ReviewedAt { get; set; } public string? ReviewNote { get; set; }
    public List<OrganizationDomain> Domains { get; set; } = []; public List<OrganizationMember> Members { get; set; } = [];
}

public class OrganizationDomain { public Guid OrganizationId { get; set; } public string Domain { get; set; } = ""; }

public class OrganizationMember
{
    public Guid OrganizationId { get; set; } public Organization? Organization { get; set; } public Guid UserId { get; set; }
    public bool IsOwner { get; set; } public DateTime AddedAt { get; set; }
}

public class CertificateTemplate : BaseEntity
{
    public Guid OrganizationId { get; set; } public string Name { get; set; } = ""; public string TitleText { get; set; } = ""; public string BodyText { get; set; } = "";
    public int? ValidityMonths { get; set; } public string AccentColor { get; set; } = "#9A3836"; public bool IsActive { get; set; } = true;
}

public class Certificate : BaseEntity
{
    public string PublicId { get; set; } = ""; public Guid OrganizationId { get; set; } public Organization? Organization { get; set; }
    public Guid? TemplateId { get; set; } public string Title { get; set; } = ""; public string RecipientName { get; set; } = ""; public string RecipientEmail { get; set; } = "";
    public Guid? RecipientUserId { get; set; } public DateTime IssuedAt { get; set; } public DateTime? ExpiresAt { get; set; }
    public DateTime? RevokedAt { get; set; } public Guid? RevokedById { get; set; } public string? RevocationReason { get; set; }
    public string Signature { get; set; } = ""; public Guid? BatchId { get; set; } public byte[] RowVersion { get; set; } = [];
}

public class ExternalAccountLink : BaseEntity
{
    public Guid UserId { get; set; } public ExternalProvider Provider { get; set; } public string ExternalUserId { get; set; } = ""; public string Handle { get; set; } = "";
    public string ProfileUrl { get; set; } = ""; public LinkStatus Status { get; set; } public string? ChallengeCode { get; set; } public DateTime? ChallengeExpiresAt { get; set; }
    public DateTime? LinkedAt { get; set; } public DateTime? LastSyncAt { get; set; } public string? LastSyncError { get; set; } public string? SnapshotJson { get; set; } public bool IsPublic { get; set; }
}
