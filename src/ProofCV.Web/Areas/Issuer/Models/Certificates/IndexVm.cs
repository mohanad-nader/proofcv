using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
namespace ProofCV.Web.Areas.Issuer.Models.Certificates;
public sealed record IndexVm(PagedResult<IssuerCertificateRow> Page, string? Q, string? State);
