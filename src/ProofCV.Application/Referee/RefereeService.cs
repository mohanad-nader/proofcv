using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using ProofCV.Application.Verification;
using ProofCV.Application.Verification.Strategies;

namespace ProofCV.Application.Referee;

// ======[ RefereeService ]=========  public referee flow. Preview never consumes; response consumes atomically.
public sealed class RefereeService(IAppDbContext db, ITokenService tokens, IVerificationRecorder recorder, INotificationService notifications, IAuditLogger audit,
    IPlatformPolicy policy, RefereeStrategy invitations, IClock clock, IConfiguration cfg, Microsoft.Extensions.Logging.ILogger<RefereeService> log) : IRefereeService
{
    public const int MaxReminders = 2;

    public async Task<Result<RefereeInviteView>> PreviewAsync(string rawToken, CancellationToken ct = default)
    {
        var h = tokens.Hash(rawToken ?? "");
        var row = await (from r in db.RefereeRequests.AsNoTracking() join c in db.Claims.AsNoTracking() on r.ClaimId equals c.Id join u in db.Users.AsNoTracking() on c.OwnerId equals u.Id
                         where r.TokenHash == h
                         select new { r.Response, r.ExpiresAt, r.ConsumedAt, c.Title, c.Organization, c.Description, c.StartDate, c.EndDate, u.DisplayName, c.OwnerId }).FirstOrDefaultAsync(ct);
        if (row is null) return Invalid("unknown");
        if (row.ConsumedAt is not null || row.Response != RefereeResponse.Pending) return Invalid("used");
        if (row.ExpiresAt <= clock.UtcNow) return Invalid("expired");
        var slug = await db.Profiles.AsNoTracking().Where(p => p.UserId == row.OwnerId && p.IsPublic).Select(p => p.Slug).FirstOrDefaultAsync(ct);
        var baseUrl = (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/');
        return Result<RefereeInviteView>.Ok(new(row.Title, row.Organization, row.Description, row.DisplayName, row.StartDate, row.EndDate, row.ExpiresAt, row.Response,
            slug is null ? null : $"{baseUrl}/p/{slug}"));
    }

    private Result<RefereeInviteView> Invalid(string why)
    {
        log.LogInformation("Referee link rejected: {Reason}", why);                      // the specific reason stays in the logs only
        return Result<RefereeInviteView>.Fail(ErrorCodes.TokenInvalid, "This link is no longer valid.");
    }

    public async Task<Result> RespondAsync(string rawToken, RefereeResponse response, string? reason, string? ipAddress, CancellationToken ct = default)
    {
        if (response is not (RefereeResponse.Confirmed or RefereeResponse.Rejected or RefereeResponse.Declined)) return Result.Fail(ErrorCodes.Validation, "Unknown answer.");
        reason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (reason is { Length: > 1000 }) return Result.Fail(ErrorCodes.Validation, "The comment is too long.");

        var now = clock.UtcNow;
        var h = tokens.Hash(rawToken ?? "");
        var ipHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes((ipAddress ?? "") + (cfg["Security:IpSalt"] ?? "")))).ToLowerInvariant();

        // ======[ Single-use consumption ]=========
        var rows = await db.RefereeRequests
            .Where(r => r.TokenHash == h && r.ConsumedAt == null && r.ExpiresAt > now && r.Response == RefereeResponse.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ConsumedAt, now).SetProperty(r => r.Response, response)
                .SetProperty(r => r.RespondedAt, now).SetProperty(r => r.ReasonText, reason).SetProperty(r => r.ResponderIpHash, ipHash), ct);
        if (rows == 0) return Result.Fail(ErrorCodes.TokenUsed, "Link invalid, expired or already used");

        var req = await db.RefereeRequests.AsNoTracking().FirstAsync(r => r.TokenHash == h, ct);
        var claim = await db.Claims.AsNoTracking().Where(c => c.Id == req.ClaimId).Select(c => new { c.Id, c.Title, c.OwnerId }).FirstAsync(ct);
        var complete = response switch
        {
            RefereeResponse.Confirmed => new CompleteAttemptRequest(AttemptOutcome.Succeeded, VerificationLevel.RefereeConfirmed,
                System.Text.Json.JsonSerializer.Serialize(new { summary = "A referee confirmed this claim." }), now.AddMonths(12)),
            RefereeResponse.Rejected => new CompleteAttemptRequest(AttemptOutcome.Rejected, null, System.Text.Json.JsonSerializer.Serialize(new { summary = "A referee rejected this claim." })),
            _ => new CompleteAttemptRequest(AttemptOutcome.Declined, null, System.Text.Json.JsonSerializer.Serialize(new { summary = "A referee chose not to answer." }))
        };
        try { await recorder.CompleteAsync(req.AttemptId, complete, ct); }
        catch (InvalidOperationException) { return Result.Fail(ErrorCodes.TokenUsed, "Link invalid, expired or already used"); }   // claim was edited meanwhile

        var baseUrl = (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/');
        await notifications.NotifyAsync(new NotificationRequest(claim.OwnerId, NotificationType.RefereeResponse, "A referee answered",
            $"Your referee {response.ToString().ToLowerInvariant()} the claim \"{claim.Title}\".", $"/candidate/claims/{claim.Id}", "referee-response",
            new Dictionary<string, string> { ["ClaimTitle"] = claim.Title, ["Response"] = response.ToString(), ["Link"] = $"{baseUrl}/candidate/claims/{claim.Id}" }), ct);
        await audit.LogAsync(AuditActions.RefereeResponded, "RefereeRequest", req.Id.ToString(), new { response = response.ToString() }, ct: ct);
        return Result.Ok();
    }

    public async Task<Result> CancelAsync(Guid ownerId, Guid requestId, CancellationToken ct = default)
    {
        var req = await (from r in db.RefereeRequests.AsNoTracking() join c in db.Claims.AsNoTracking() on r.ClaimId equals c.Id
                         where r.Id == requestId && c.OwnerId == ownerId select r).FirstOrDefaultAsync(ct);
        if (req is null) return Result.Fail(ErrorCodes.NotFound, "Request not found.");
        var now = clock.UtcNow;
        var rows = await db.RefereeRequests.Where(r => r.Id == requestId && r.Response == RefereeResponse.Pending)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.Response, RefereeResponse.Cancelled).SetProperty(r => r.ConsumedAt, now), ct);
        if (rows == 0) return Result.Fail(ErrorCodes.Conflict, "This request is no longer open.");
        try { await recorder.CompleteAsync(req.AttemptId, new CompleteAttemptRequest(AttemptOutcome.Expired, null, null, null, "Cancelled by the candidate"), ct); }
        catch (InvalidOperationException) { }
        return Result.Ok();
    }

    // new token + new expiry, max 2 reminders. Concrete method (not on the frozen interface).
    public async Task<Result> ResendAsync(Guid ownerId, Guid requestId, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var row = await (from r in db.RefereeRequests join c in db.Claims on r.ClaimId equals c.Id where r.Id == requestId && c.OwnerId == ownerId select new { Req = r, c.Title }).FirstOrDefaultAsync(ct);
        if (row is null) return Result.Fail(ErrorCodes.NotFound, "Request not found.");
        var req = row.Req;
        if (req.Response != RefereeResponse.Pending) return Result.Fail(ErrorCodes.Conflict, "This request is no longer open.");
        if (req.ReminderCount >= MaxReminders) return Result.Fail(ErrorCodes.Conflict, "You can send at most two reminders.");
        var token = tokens.Create();
        req.TokenHash = token.Hash; req.ExpiresAt = now.AddHours((await policy.GetAsync(ct)).RefereeTokenHours); req.ReminderCount++; req.SentAt = now;
        await db.SaveChangesAsync(ct);
        await invitations.SendInvitationAsync(ownerId, req, row.Title, token.Raw, ct);
        return Result.Ok();
    }
}
