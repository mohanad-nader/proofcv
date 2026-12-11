using ProofCV.Application.Platform;

namespace ProofCV.Web.ViewComponents;

// ======[ Shared view components ]=========  used by every agent's views
public sealed class VerificationBadgeViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(VerificationLevel level, ClaimStatus status = ClaimStatus.Verified) => View((level, status));
}

public sealed class TrustScoreBadgeViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(int score, string band) => View((Math.Clamp(score, 0, 100), band));   // never a number without its band
}

public sealed class NotificationBellViewComponent(INotificationQuery query) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() =>
        View(UserClaimsPrincipal.Identity?.IsAuthenticated == true ? await query.UnreadCountAsync(UserClaimsPrincipal.GetUserId()) : 0);
}

public sealed class WorkspaceSwitcherViewComponent(WorkspaceResolver workspaces) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync() =>
        View(UserClaimsPrincipal.Identity?.IsAuthenticated == true ? await workspaces.GetAsync(UserClaimsPrincipal.GetUserId()) : []);
}

public sealed class PaginationViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(int page, int pageSize, int totalCount, string? baseUrl = null)
    {
        if (string.IsNullOrWhiteSpace(baseUrl))
        {
            var qs = QueryString.Create(Request.Query
                .Where(p => !string.Equals(p.Key, "page", StringComparison.OrdinalIgnoreCase))
                .SelectMany(p => p.Value.Select(v => new KeyValuePair<string, string?>(p.Key, v))));
            baseUrl = $"{Request.Path}{qs}";
        }
        return View((page, pageSize, totalCount, baseUrl));   // view components cannot be generic
    }
}

public sealed class FlashViewComponent : ViewComponent
{
    private static readonly string[] Kinds = ["success", "error", "info", "warning"];
    public IViewComponentResult Invoke()
    {
        var items = new List<(string, string)>();
        foreach (var k in Kinds) if (TempData[$"flash.{k}"] is string text && text.Length > 0) items.Add((k, text));
        return View(items);
    }
}

public sealed class EmptyStateViewComponent : ViewComponent
{
    public IViewComponentResult Invoke(string icon, string title, string text) => View((icon, title, text));
}
