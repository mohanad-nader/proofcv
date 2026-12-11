using System.ComponentModel.DataAnnotations;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Entities.Profiles;

namespace ProofCV.Web.Areas.Candidate.Models;

public sealed class ProfileVm
{
    public Profile Profile { get; set; } = new();
    public string ProfileUrl { get; set; } = "";
    public IReadOnlyList<CvClaimView> Claims { get; set; } = [];
    public DateTime? NextSlugChange { get; set; }
}

public sealed class ProfileSaveVm
{
    [MaxLength(160)] public string? Headline { get; set; }
    [MaxLength(1500)] public string? Summary { get; set; }
    [MaxLength(100)] public string? Location { get; set; }
    public bool ShowTrustScore { get; set; }
    public bool AllowSearchEngines { get; set; }
    [EmailAddress, MaxLength(256)] public string? PublicEmail { get; set; }
    public bool ShowPublicEmail { get; set; }
}

public sealed class SlugVm { [Required, MaxLength(60)] public string Slug { get; set; } = ""; }

public sealed class CvVm
{
    public IReadOnlyList<CvTemplateInfo> Templates { get; set; } = [];
    public IReadOnlyList<CvClaimView> Claims { get; set; } = [];
    public string TemplateKey { get; set; } = "classic";
    public IReadOnlyList<string> SectionOrder { get; set; } = [];
    public bool IsPublic { get; set; }
    public string Slug { get; set; } = "";
}

public sealed class CvSaveVm
{
    [Required] public string TemplateKey { get; set; } = "";
    public List<string>? SectionOrder { get; set; }
}
