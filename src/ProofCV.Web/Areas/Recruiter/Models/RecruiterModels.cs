using System.ComponentModel.DataAnnotations;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Recruiting;
using ProofCV.Domain.Enums;

namespace ProofCV.Web.Areas.Recruiter.Models;

public sealed class CompanyVm
{
    [Required, StringLength(200, MinimumLength = 2)] public string CompanyName { get; set; } = "";
    [Url, MaxLength(300)] public string? CompanyWebsite { get; set; }
    [MaxLength(120)] public string? JobTitle { get; set; }
    [MaxLength(1000)] public string? About { get; set; }
}

public sealed class SearchVm
{
    public string? Keyword { get; set; }
    public string? Skills { get; set; }
    public VerificationLevel? MinLevel { get; set; }
    public int? MinScore { get; set; }
    public string? Type { get; set; }
    public string? Location { get; set; }
    public PagedResult<CandidateCard>? Result { get; set; }
    public bool HasCompany { get; set; }
    public IReadOnlyList<string> Shortlists { get; set; } = [];
}

public sealed class SavedVm
{
    public IReadOnlyList<SavedCandidateView> Items { get; set; } = [];
    public IReadOnlyList<string> Shortlists { get; set; } = [];
}

public sealed class SaveCandidateVm
{
    public Guid CandidateId { get; set; }
    [MaxLength(80)] public string? ShortlistName { get; set; }
    public string? ReturnUrl { get; set; }
}

public sealed class UpdateSavedVm
{
    [MaxLength(80)] public string? ShortlistName { get; set; }
    [MaxLength(1000)] public string? Note { get; set; }
}

public sealed class SendContactVm
{
    public Guid CandidateId { get; set; }
    [Required, StringLength(150, MinimumLength = 3)] public string Subject { get; set; } = "";
    [Required, StringLength(1500, MinimumLength = 20)] public string Message { get; set; } = "";
    public string? ReturnUrl { get; set; }
}
