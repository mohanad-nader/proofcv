using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using ProofCV.Application.Abstractions;
using ProofCV.Application.Recruiting;
using ProofCV.Domain.Constants;
using ProofCV.Domain.Enums;
using ProofCV.Web.Areas.Recruiter.Models;
using ProofCV.Web.Extensions;

namespace ProofCV.Web.Areas.Recruiter.Controllers;

[Area("Recruiter"), Route("recruiter"), Authorize(Policy = Policies.RecruiterOnly)]
public sealed class HomeController(RecruiterService recruiters) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await recruiters.GetDashboardAsync(User.GetUserId(), ct));
}

[Area("Recruiter"), Route("recruiter/company"), Authorize(Policy = Policies.RecruiterOnly)]
public sealed class CompanyController(RecruiterProfileService company) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var p = await company.GetAsync(User.GetUserId(), ct);
        return View(p is null ? new CompanyVm() : new CompanyVm { CompanyName = p.CompanyName, CompanyWebsite = p.CompanyWebsite, JobTitle = p.JobTitle, About = p.About });
    }

    [HttpPost("")]
    public async Task<IActionResult> Save(CompanyVm vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(nameof(Index), vm);
        var r = await company.SaveAsync(User.GetUserId(), new RecruiterCompanyRequest(vm.CompanyName, vm.CompanyWebsite, vm.JobTitle, vm.About), ct);
        if (!r.Succeeded) { TempData["flash.error"] = r.Error; return View(nameof(Index), vm); }
        TempData["flash.success"] = "Company profile saved.";
        return RedirectToAction(nameof(Index));
    }
}

[Area("Recruiter"), Route("recruiter/search"), Authorize(Policy = Policies.RecruiterOnly), EnableRateLimiting(RateLimitPolicies.PublicLookup)]
public sealed class SearchController(ICandidateSearchService search, RecruiterService recruiters, RecruiterProfileService company) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(string? keyword, string? skills, VerificationLevel? minLevel, int? minScore, string? type, string? location, int page = 1, CancellationToken ct = default)
    {
        var me = User.GetUserId();
        var keys = (skills ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Take(5).ToList();
        var score = minScore is null ? (int?)null : Math.Clamp(minScore.Value, 0, 100);
        var filter = new CandidateSearchFilter(keyword, keys, minLevel, score, type, location, Math.Max(1, page), 12);
        return View(new SearchVm
        {
            Keyword = keyword, Skills = skills, MinLevel = minLevel, MinScore = score, Type = type, Location = location,
            Result = await search.SearchAsync(me, filter, ct), HasCompany = await company.GetAsync(me, ct) is not null,
            Shortlists = await recruiters.ShortlistNamesAsync(me, ct)
        });
    }
}

[Area("Recruiter"), Route("recruiter/saved"), Authorize(Policy = Policies.RecruiterOnly)]
public sealed class SavedController(RecruiterService recruiters) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(CancellationToken ct) =>
        View(new SavedVm { Items = await recruiters.ListSavedAsync(User.GetUserId(), ct), Shortlists = await recruiters.ShortlistNamesAsync(User.GetUserId(), ct) });

    [HttpPost("save")]
    public async Task<IActionResult> Save(SaveCandidateVm vm, CancellationToken ct)
    {
        var r = await recruiters.SaveAsync(User.GetUserId(), vm.CandidateId, vm.ShortlistName, ct);
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? "Candidate saved." : r.Error;
        return Back(vm.ReturnUrl);
    }

    [HttpPost("{id:guid}/update")]
    public async Task<IActionResult> Update(Guid id, UpdateSavedVm vm, CancellationToken ct)
    {
        var r = await recruiters.UpdateAsync(User.GetUserId(), id, vm.ShortlistName, vm.Note, ct);
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? "Saved." : r.Error;
        return RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/remove")]
    public async Task<IActionResult> Remove(Guid id, CancellationToken ct)
    {
        var r = await recruiters.RemoveAsync(User.GetUserId(), id, ct);
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData["flash.success"] = "Candidate removed from your list.";
        return RedirectToAction(nameof(Index));
    }

    private IActionResult Back(string? returnUrl) => !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
}

[Area("Recruiter"), Route("recruiter/contact-requests"), Authorize(Policy = Policies.RecruiterOnly)]
public sealed class ContactRequestsController(ContactRequestQueries queries, IContactRequestService requests) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1, CancellationToken ct = default) => View(await queries.OutboxAsync(User.GetUserId(), Math.Max(1, page), 20, ct));

    [HttpPost("send"), EnableRateLimiting(RateLimitPolicies.ContactRequest)]
    public async Task<IActionResult> Send(SendContactVm vm, CancellationToken ct)
    {
        if (!ModelState.IsValid) TempData["flash.error"] = "Subject (3 to 150) and message (20 to 1500 characters) are required.";
        else
        {
            var r = await requests.SendAsync(User.GetUserId(), vm.CandidateId, vm.Subject, vm.Message, ct);
            if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
            TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? "Request sent. The candidate decides whether to share an email address." : r.Error;
        }
        return !string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl) ? LocalRedirect(vm.ReturnUrl) : RedirectToAction(nameof(Index));
    }

    [HttpPost("{id:guid}/withdraw")]
    public async Task<IActionResult> Withdraw(Guid id, CancellationToken ct)
    {
        var r = await requests.WithdrawAsync(User.GetUserId(), id, ct);
        if (r.ErrorCode == ErrorCodes.NotFound) return NotFound();
        TempData[r.Succeeded ? "flash.success" : "flash.error"] = r.Succeeded ? "Request withdrawn." : r.Error;
        return RedirectToAction(nameof(Index));
    }
}
