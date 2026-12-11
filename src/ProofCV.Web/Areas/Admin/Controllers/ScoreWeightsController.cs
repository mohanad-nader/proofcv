namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/score-weights"), Authorize(Policy = Policies.AdminOnly)]
public sealed class ScoreWeightsController(IScoreWeightService weights) : Controller
{
    [HttpGet("")] public async Task<IActionResult> Index(CancellationToken ct) { ViewBag.Version = await weights.GetVersionAsync(ct); return View(await weights.GetAsync(ct)); }

    // six rows posted as parallel arrays: Level[i], Points[i], Cap[i]
    [HttpPost("")]
    public async Task<IActionResult> Save(int[] level, int[] points, int[] cap, CancellationToken ct)
    {
        if (level is null || points is null || cap is null || level.Length != points.Length || level.Length != cap.Length) { TempData["flash.error"] = "The form was incomplete."; return RedirectToAction(nameof(Index)); }
        var rows = level.Select((l, i) => new ScoreWeightView((VerificationLevel)l, points[i], cap[i])).ToList();
        var res = await weights.SaveAsync(User.GetUserId(), rows, ct);
        TempData[res.Succeeded ? "flash.success" : "flash.error"] = res.Succeeded ? "Weights saved. Trust scores recompute in the background within a few minutes." : res.Error;
        return RedirectToAction(nameof(Index));
    }
}
