using System.ComponentModel.DataAnnotations;
namespace ProofCV.Web.Areas.Issuer.Models.Templates;

public sealed class EditVm
{
    public Guid? Id { get; set; }
    [Required, StringLength(120, MinimumLength = 2)] public string Name { get; set; } = "";
    [Required, StringLength(200, MinimumLength = 3)] public string TitleText { get; set; } = "Certificate of Completion: {{CertificateTitle}}";
    [Required, StringLength(1000, MinimumLength = 10)] public string BodyText { get; set; } = "This certifies that {{RecipientName}} completed the program on {{IssueDate}}. Issued by {{OrganizationName}}.";
    [Range(1, 120)] public int? ValidityMonths { get; set; }
    [Required, RegularExpression("^#[0-9A-Fa-f]{6}$", ErrorMessage = "Use a color like #9A3836.")] public string AccentColor { get; set; } = "#9A3836";
}
