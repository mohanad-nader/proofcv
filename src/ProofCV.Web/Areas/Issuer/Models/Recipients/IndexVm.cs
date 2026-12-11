using ProofCV.Application.Abstractions;
using ProofCV.Application.Certificates;
namespace ProofCV.Web.Areas.Issuer.Models.Recipients;
public sealed record IndexVm(PagedResult<RecipientRow> Page);
