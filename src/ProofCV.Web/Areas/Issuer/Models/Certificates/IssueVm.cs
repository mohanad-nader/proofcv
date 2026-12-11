using System.ComponentModel.DataAnnotations;
using ProofCV.Application.Issuers;
namespace ProofCV.Web.Areas.Issuer.Models.Certificates;

public sealed class IssueVm
{
    [Required] public Guid? TemplateId { get; set; }
    [Required, StringLength(120, MinimumLength = 2)] public string RecipientName { get; set; } = "";
    [Required, EmailAddress, StringLength(256)] public string RecipientEmail { get; set; } = "";
    [DataType(DataType.Date)] public DateTime? ExpiresAt { get; set; }
    public IReadOnlyList<TemplateView> Templates { get; set; } = [];
}
