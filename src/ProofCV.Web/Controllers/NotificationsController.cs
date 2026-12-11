namespace ProofCV.Web.Controllers;

[Authorize, Route("notifications")]
public sealed class NotificationsController(INotificationQuery query) : Controller
{
    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1, bool unread = false, CancellationToken ct = default)
    {
        ViewBag.UnreadOnly = unread;
        return View(await query.ListAsync(User.GetUserId(), Math.Max(1, page), 20, unread, ct));
    }

    [HttpGet("latest")]
    public async Task<IActionResult> Latest(CancellationToken ct)
    {
        var id = User.GetUserId();
        var list = await query.ListAsync(id, 1, 5, false, ct);
        return Json(new { unread = await query.UnreadCountAsync(id, ct),
            items = list.Items.Select(n => new { id = n.Id, title = n.Title, body = n.Body, linkUrl = n.LinkUrl, isRead = n.IsRead, createdAt = n.CreatedAt }) });
    }

    [HttpPost("read")]
    public async Task<IActionResult> Read(Guid? id, CancellationToken ct)
    {
        await query.MarkReadAsync(User.GetUserId(), id, ct);
        if (Request.Headers["X-Requested-With"] == "fetch") return NoContent();
        return Redirect(Request.Headers.Referer.ToString() is { Length: > 0 } r && Uri.TryCreate(r, UriKind.Absolute, out var u) && u.Host == Request.Host.Host && Url.IsLocalUrl(u.PathAndQuery) ? u.PathAndQuery : "/notifications");
    }
}
