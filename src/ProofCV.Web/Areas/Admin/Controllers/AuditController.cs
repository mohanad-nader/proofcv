using System.Globalization;
using CsvHelper;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Platform;

namespace ProofCV.Web.Areas.Admin.Controllers;

[Area("Admin"), Route("admin/audit"), Authorize(Policy = Policies.AdminOnly)]
public sealed class AuditController(AdminQueries queries) : Controller
{
    private const int MaxExportRows = 50_000;

    [HttpGet("")]
    public async Task<IActionResult> Index(DateTime? from, DateTime? to, string? action, string? actor, string? targetType, string? targetId, int page = 1, CancellationToken ct = default)
    {
        ViewBag.Filter = new AuditFilter(from, to, action, actor, targetType, targetId);
        return View(await queries.AuditPageAsync(new AuditFilter(from, to, action, actor, targetType, targetId), Math.Max(1, page), 50, ct));
    }

    [HttpGet("export")]
    public async Task Export(DateTime? from, DateTime? to, string? action, string? actor, string? targetType, string? targetId, CancellationToken ct)
    {
        Response.ContentType = "text/csv"; Response.Headers.ContentDisposition = "attachment; filename=\"audit.csv\"";
        await using var writer = new StreamWriter(Response.Body, new System.Text.UTF8Encoding(false), leaveOpen: true);
        await using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);
        foreach (var h in new[] { "OccurredAtUtc", "ActorEmail", "Action", "TargetType", "TargetId", "IpAddress", "MetadataJson" }) csv.WriteField(h);
        await csv.NextRecordAsync();
        await foreach (var a in queries.AuditQuery(new AuditFilter(from, to, action, actor, targetType, targetId)).Take(MaxExportRows).AsAsyncEnumerable().WithCancellation(ct))
        {
            csv.WriteField(a.OccurredAt.ToString("O", CultureInfo.InvariantCulture)); csv.WriteField(a.ActorEmail); csv.WriteField(a.Action);
            csv.WriteField(a.TargetType); csv.WriteField(a.TargetId); csv.WriteField(a.IpAddress); csv.WriteField(a.MetadataJson);
            await csv.NextRecordAsync();
        }
        await csv.FlushAsync();
    }
}
