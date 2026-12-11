using System.ComponentModel.DataAnnotations;
using ProofCV.Domain.Enums;
namespace ProofCV.Web.Areas.Issuer.Models.Organization;

public sealed class IndexVm
{
    [Required, StringLength(200, MinimumLength = 2)] public string Name { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
    [Url, StringLength(300)] public string? Website { get; set; }
    [Required, EmailAddress, StringLength(256)] public string ContactEmail { get; set; } = "";
    [StringLength(1000)] public string? DomainsCsv { get; set; }
    public IssuerStatus Status { get; set; }
    public string? ReviewNote { get; set; }
    public bool HasLogo { get; set; }
}
