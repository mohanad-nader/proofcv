using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;

namespace ProofCV.Web.Controllers;

public sealed record LandingVm(bool HasDemo, string DemoSlug);

[AllowAnonymous]
public sealed class HomeController(IAppDbContext db, IScoreWeightService weights) : Controller
{
    private const string DemoSlug = "demo-candidate";

    [HttpGet("/")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var has = await db.Profiles.AsNoTracking().AnyAsync(p => p.Slug == DemoSlug && p.IsPublic, ct);
        return View(new LandingVm(has, DemoSlug));
    }

    [HttpGet("/how-verification-works")]
    public async Task<IActionResult> HowItWorks() => View(await weights.GetAsync());

    [HttpGet("/privacy")] public IActionResult Privacy() => View();
    [HttpGet("/terms")] public IActionResult Terms() => View();
}
