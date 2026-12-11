namespace ProofCV.Domain.Entities.Profiles;

public class Profile : IHasUpdatedAt
{
    public Guid UserId { get; set; } public ApplicationUser? User { get; set; } public string Slug { get; set; } = "";
    public string? Headline { get; set; } public string? Summary { get; set; } public string? Location { get; set; }
    public bool IsPublic { get; set; } public bool ShowTrustScore { get; set; } = true; public bool AllowSearchEngines { get; set; }
    public string? PublicEmail { get; set; } public bool ShowPublicEmail { get; set; }
    public string TemplateKey { get; set; } = "classic"; public string? SectionOrderJson { get; set; } public DateTime? SlugChangedAt { get; set; } public DateTime UpdatedAt { get; set; }
}

public class RecruiterProfile
{
    public Guid UserId { get; set; } public string CompanyName { get; set; } = ""; public string? CompanyWebsite { get; set; } public string? JobTitle { get; set; } public string? About { get; set; }
}

public class SavedCandidate : BaseEntity
{
    public Guid RecruiterId { get; set; } public Guid CandidateId { get; set; } public string? ShortlistName { get; set; } public string? Note { get; set; }
}

public class ContactRequest : BaseEntity
{
    public Guid RecruiterId { get; set; } public ApplicationUser? Recruiter { get; set; } public Guid CandidateId { get; set; } public ApplicationUser? Candidate { get; set; }
    public string Subject { get; set; } = ""; public string Message { get; set; } = ""; public ContactRequestStatus Status { get; set; }
    public DateTime? RespondedAt { get; set; } public string? SharedEmail { get; set; } public byte[] RowVersion { get; set; } = [];
}
