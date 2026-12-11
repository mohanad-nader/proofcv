using System.ComponentModel.DataAnnotations;
using ProofCV.Application.Certificates;
namespace ProofCV.Web.Areas.Candidate.Models.Certificates;

public sealed class IndexVm
{
    public IReadOnlyList<CandidateCertificateRow> Items { get; set; } = [];
    [Required, StringLength(40)] public string? PublicId { get; set; }
}
public sealed class ClaimVm { [Required, StringLength(40)] public string PublicId { get; set; } = ""; }
public sealed class AddToCvVm { [Required, RegularExpression("^(training|education|achievement)$")] public string ClaimTypeKey { get; set; } = "training"; }
