using Microsoft.AspNetCore.Mvc;
using ProofCV.Domain.Constants;
namespace ProofCV.Web.Controllers.Public;

// ======[ ResultMapper ]=========  decision 20: NotFound -> 404, Forbidden -> 403, everything else becomes a flash message
public static class ResultMapper
{
    public static IActionResult? Hard(Controller c, string? errorCode) => errorCode switch
    {
        ErrorCodes.NotFound => c.NotFound(),
        ErrorCodes.Forbidden => c.Forbid(),
        _ => null
    };
    public static IReadOnlyList<string> SplitDomains(string? csv) =>
        (csv ?? "").Split([',', ';', '\n', '\r', ' ', '\t'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
}
