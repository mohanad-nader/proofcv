using System.ComponentModel.DataAnnotations;
using ProofCV.Application.Claims;

namespace ProofCV.Web.Areas.Candidate.Models;

public sealed class DashboardVm
{
    public required TrustScoreResult Score { get; init; }
    public required Dictionary<ClaimStatus, int> CountsByStatus { get; init; }
    public required IReadOnlyList<ClaimListItem> NeedsAttention { get; init; }
    public required IReadOnlyList<NotificationView> Notifications { get; init; }
    public bool ProfileIsPublic { get; init; }
    public string? ProfileSlug { get; init; }
    public bool HasHeadline { get; init; }
}

public sealed class ClaimFormVm
{
    public int ClaimTypeId { get; set; }
    [Required, StringLength(200, MinimumLength = 3)] public string Title { get; set; } = "";
    [StringLength(200)] public string? Organization { get; set; }
    [StringLength(2000)] public string? Description { get; set; }
    [DataType(DataType.Date)] public DateTime? StartDate { get; set; }
    [DataType(DataType.Date)] public DateTime? EndDate { get; set; }
    public bool IsCurrent { get; set; }
    public Dictionary<string, string> Data { get; set; } = [];
    public string? SkillsCsv { get; set; }
    public ClaimTypeView? Type { get; set; }                                   // filled by the controller for rendering
    public IReadOnlyList<FieldDef> Fields => Type is null ? [] : ClaimFieldSchema.Parse(Type.FieldSchemaJson);
    public Guid? Id { get; set; }
}

public sealed class VerifyVm
{
    [Required] public string Method { get; set; } = "";
    [StringLength(2000)] public string? Url { get; set; }
    [StringLength(256)] public string? Email { get; set; }
    [StringLength(120)] public string? RefereeName { get; set; }
    [StringLength(256)] public string? RefereeEmail { get; set; }
    [StringLength(100)] public string? ExternalHandle { get; set; }
    [StringLength(200)] public string? RepoFullName { get; set; }
    [StringLength(40)] public string? CertificatePublicId { get; set; }
}

public sealed class DisputeVm { [Required, StringLength(2000, MinimumLength = 10)] public string Reason { get; set; } = ""; }
public sealed class EvidenceUrlVm { [Required, StringLength(2000)] public string Url { get; set; } = ""; [Required, StringLength(200)] public string Label { get; set; } = ""; public bool IsPublic { get; set; } }
public sealed class TrustScoreVm { public required TrustScoreResult Score { get; init; } public required IReadOnlyList<ScoreWeightView> Weights { get; init; } }
