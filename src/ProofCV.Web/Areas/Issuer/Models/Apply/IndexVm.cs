using System.ComponentModel.DataAnnotations;
using ProofCV.Application.Abstractions;
namespace ProofCV.Web.Areas.Issuer.Models.Apply;

public sealed class IndexVm
{
    public OrganizationView? Existing { get; set; }
    [Required, StringLength(200, MinimumLength = 2)] public string Name { get; set; } = "";
    [StringLength(1000)] public string? Description { get; set; }
    [Url, StringLength(300)] public string? Website { get; set; }
    [Required, EmailAddress, StringLength(256)] public string ContactEmail { get; set; } = "";
    [Required, StringLength(1500, MinimumLength = 20)] public string ApplicationNote { get; set; } = "";
    [StringLength(1000)] public string? DomainsCsv { get; set; }
}
