using System.ComponentModel.DataAnnotations;
using ProofCV.Application.Certificates;
namespace ProofCV.Web.Areas.Issuer.Models.Certificates;

public sealed class DetailsVm
{
    public IssuerCertificateDetail Detail { get; set; } = null!;
    public string VerifyUrl { get; set; } = "";
    [Required, StringLength(500, MinimumLength = 5)] public string? Reason { get; set; }
}
public sealed class RevokeVm { [Required, StringLength(500, MinimumLength = 5)] public string Reason { get; set; } = ""; }
