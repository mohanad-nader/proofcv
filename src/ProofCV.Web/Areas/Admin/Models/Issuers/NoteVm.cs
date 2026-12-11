using System.ComponentModel.DataAnnotations;
namespace ProofCV.Web.Areas.Admin.Models.Issuers;
public sealed class NoteVm { [StringLength(1000)] public string? Note { get; set; } }
