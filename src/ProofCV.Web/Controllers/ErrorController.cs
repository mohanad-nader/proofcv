namespace ProofCV.Web.Controllers;

// ======[ ErrorController ]=========  generic text only, never exception details
[AllowAnonymous, IgnoreAntiforgeryToken]
public sealed class ErrorController : Controller
{
    [AcceptVerbs("GET", "POST", "PUT", "DELETE", "PATCH", "HEAD")]
    [Route("/error")] [Route("/error/{code:int}")]
    public IActionResult Index(int? code)
    {
        var status = code is >= 400 and < 600 ? code.Value : 500;
        Response.StatusCode = status;
        ViewBag.Status = status;
        ViewBag.Message = status switch { 404 => "We could not find that page.", 403 => "You do not have access to this page.", 429 => "Too many requests. Please wait a moment.", _ => "Something went wrong on our side." };
        return View();
    }
}
