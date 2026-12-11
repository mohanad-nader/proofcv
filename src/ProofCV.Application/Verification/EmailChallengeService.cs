using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace ProofCV.Application.Verification;

public sealed record EmailChallengePreview(Guid ClaimId, string ClaimTitle, string Domain);

// ======[ EmailChallengeService ]=========  raw tokens are never stored, link click never changes state (decision 11)
public sealed class EmailChallengeService(IAppDbContext db, ITokenService tokens, IEmailSender email, IPlatformPolicy policy, IVerificationRecorder recorder,
    IClock clock, IConfiguration cfg)
{
    public const int MaxPerClaimPer24h = 3;

    public async Task CreateAsync(VerificationContext ctx, Guid attemptId, CancellationToken ct)
    {
        var address = ctx.Input.Email!.Trim().ToLowerInvariant();
        var now = clock.UtcNow;

        // older unconsumed challenges of this claim are cancelled together with their pending attempts
        var older = await db.EmailChallenges.Where(e => e.ClaimId == ctx.ClaimId && e.ConsumedAt == null && e.AttemptId != attemptId).ToListAsync(ct);
        foreach (var o in older) o.ConsumedAt = now;
        await db.SaveChangesAsync(ct);
        foreach (var o in older)
            try { await recorder.CompleteAsync(o.AttemptId, new CompleteAttemptRequest(AttemptOutcome.Expired, null, null, null, "replaced by a newer challenge"), ct); } catch (InvalidOperationException) { }

        var p = await policy.GetAsync(ct);
        var token = tokens.Create();
        db.EmailChallenges.Add(new EmailChallenge { ClaimId = ctx.ClaimId, AttemptId = attemptId, Email = address, TokenHash = token.Hash, ExpiresAt = now.AddMinutes(p.EmailChallengeMinutes) });
        await db.SaveChangesAsync(ct);

        var baseUrl = (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/');
        var owner = await db.Users.AsNoTracking().Where(u => u.Id == ctx.OwnerId).Select(u => u.DisplayName).FirstAsync(ct);
        await email.EnqueueAsync(new EmailMessage(address, owner, "email-challenge", new Dictionary<string, string>
        {
            ["DisplayName"] = owner, ["ClaimTitle"] = ctx.Title, ["Minutes"] = p.EmailChallengeMinutes.ToString(),
            ["Link"] = $"{baseUrl}/candidate/verification/confirm-email?token={token.Raw}"
        }), ct);
    }

    public async Task<Result<EmailChallengePreview>> PreviewAsync(Guid userId, string rawToken, CancellationToken ct = default)
    {
        var h = tokens.Hash(rawToken ?? "");
        var row = await (from e in db.EmailChallenges.AsNoTracking() join c in db.Claims.AsNoTracking() on e.ClaimId equals c.Id
                         where e.TokenHash == h select new { e.Email, e.ConsumedAt, e.ExpiresAt, c.Id, c.Title, c.OwnerId }).FirstOrDefaultAsync(ct);
        if (row is null || row.OwnerId != userId) return Result<EmailChallengePreview>.Fail(ErrorCodes.NotFound, "This link is not valid for your account.");
        if (row.ConsumedAt is not null) return Result<EmailChallengePreview>.Fail(ErrorCodes.TokenUsed, "This link was already used or replaced.");
        if (row.ExpiresAt <= clock.UtcNow) return Result<EmailChallengePreview>.Fail(ErrorCodes.TokenExpired, "This link has expired. Start the check again.");
        return Result<EmailChallengePreview>.Ok(new(row.Id, row.Title, DomainOf(row.Email)));
    }

    public async Task<Result<Guid>> ConsumeAsync(Guid userId, string rawToken, CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        var h = tokens.Hash(rawToken ?? "");
        var row = await (from e in db.EmailChallenges.AsNoTracking() join c in db.Claims.AsNoTracking() on e.ClaimId equals c.Id
                         where e.TokenHash == h select new { e.Id, e.AttemptId, e.Email, e.ClaimId, c.OwnerId }).FirstOrDefaultAsync(ct);
        if (row is null) return Result<Guid>.Fail(ErrorCodes.TokenInvalid, "This link is not valid.");
        if (row.OwnerId != userId) return Result<Guid>.Fail(ErrorCodes.Forbidden, "This link belongs to another account.");   // checked before consuming so nobody can burn it

        var rows = await db.EmailChallenges.Where(e => e.Id == row.Id && e.ConsumedAt == null && e.ExpiresAt > now && e.TokenHash == h)
            .ExecuteUpdateAsync(s => s.SetProperty(e => e.ConsumedAt, now), ct);
        if (rows == 0) return Result<Guid>.Fail(ErrorCodes.TokenUsed, "This link is invalid, expired or already used.");

        var domain = DomainOf(row.Email);
        try
        {
            await recorder.CompleteAsync(row.AttemptId, new CompleteAttemptRequest(AttemptOutcome.Succeeded, VerificationLevel.EmailVerified,
                JsonSerializer.Serialize(new { summary = $"Candidate confirmed control of an address at {domain}.", domain }), now.AddMonths(12)), ct);
        }
        catch (InvalidOperationException) { return Result<Guid>.Fail(ErrorCodes.TokenUsed, "This check is no longer active."); }
        return Result<Guid>.Ok(row.ClaimId);
    }

    private static string DomainOf(string email) => email[(email.LastIndexOf('@') + 1)..];
}
