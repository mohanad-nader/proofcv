using System.ComponentModel.DataAnnotations;
using ProofCV.Application.Abstractions;
namespace ProofCV.Web.Areas.Candidate.Models.Connections;

public sealed class IndexVm
{
    public IReadOnlyList<ExternalAccountView> Accounts { get; set; } = [];
    public bool GitHubConfigured { get; set; }
    public string? ChallengeHandle { get; set; }
    public string? ChallengeProblem { get; set; }
    public string? ChallengeProblemUrl { get; set; }
    public DateTime? ChallengeEndsAt { get; set; }
    public int ChallengeMinutes { get; set; }
    [Required, RegularExpression(@"^[A-Za-z0-9_.-]{3,24}$", ErrorMessage = "Enter a valid handle.")] public string? Handle { get; set; }
}
public sealed class BeginVm { [Required, RegularExpression(@"^[A-Za-z0-9_.-]{3,24}$")] public string Handle { get; set; } = ""; }
