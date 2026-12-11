using System.Net.Mail;
using System.Text.RegularExpressions;
using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace ProofCV.Application.Verification.Strategies;

// ======[ RefereeStrategy ]=========
public sealed class RefereeStrategy(IAppDbContext db, IPlatformPolicy policy, ITokenService tokens, IEmailSender email, IAuditLogger audit, IClock clock, IConfiguration cfg)
    : IVerificationStrategy, IPendingStrategy
{
    public VerificationMethod Method => VerificationMethod.Referee;

    public async Task<StrategyResult> StartAsync(VerificationContext ctx, Guid attemptId, CancellationToken ct = default)
    {
        var name = Regex.Replace((ctx.Input.RefereeName ?? "").Trim(), @"\s+", " ");
        var address = (ctx.Input.RefereeEmail ?? "").Trim().ToLowerInvariant();
        if (name.Length is < 2 or > 120) throw new StrategyValidationException(ErrorCodes.Validation, "Enter the referee's name (2 to 120 characters).");
        if (address.Length is 0 or > 256 || !MailAddress.TryCreate(address, out var parsed) || parsed.Address != address)
            throw new StrategyValidationException(ErrorCodes.Validation, "Enter a valid email address for the referee.");

        var ownerEmail = await db.Users.AsNoTracking().Where(u => u.Id == ctx.OwnerId).Select(u => u.Email).FirstOrDefaultAsync(ct);
        if (string.Equals(ownerEmail, address, StringComparison.OrdinalIgnoreCase)) throw new StrategyValidationException(ErrorCodes.Validation, "You cannot be your own referee.");

        var now = clock.UtcNow;
        var active = await db.RefereeRequests.AsNoTracking().Where(r => r.ClaimId == ctx.ClaimId && r.Response == RefereeResponse.Pending && r.ExpiresAt > now)
            .Select(r => r.RefereeEmail).ToListAsync(ct);
        var max = (await policy.GetAsync(ct)).MaxRefereeRequestsPerClaim;
        if (active.Count >= max) throw new StrategyValidationException(ErrorCodes.Conflict, $"A claim can have at most {max} open referee requests.");
        if (active.Contains(address)) throw new StrategyValidationException(ErrorCodes.Conflict, "This referee already has an open request for this claim.");

        var key = "referee:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(address))).ToLowerInvariant()[..12];
        return new StrategyResult(AttemptOutcome.Pending, null, key, $"Referee: {name}");   // the name stays private; public notes say "A referee"
    }

    public async Task OnAttemptCreatedAsync(VerificationContext ctx, Guid attemptId, StrategyResult result, CancellationToken ct = default)
    {
        var p = await policy.GetAsync(ct);
        var now = clock.UtcNow;
        var name = result.VerifierDisplay["Referee: ".Length..];
        var address = ctx.Input.RefereeEmail!.Trim().ToLowerInvariant();
        var token = tokens.Create();
        var req = new RefereeRequest
        {
            ClaimId = ctx.ClaimId, AttemptId = attemptId, RequestedByUserId = ctx.OwnerId, RefereeName = name, RefereeEmail = address,
            TokenHash = token.Hash, SentAt = now, ExpiresAt = now.AddHours(p.RefereeTokenHours)
        };
        db.RefereeRequests.Add(req);
        await db.SaveChangesAsync(ct);
        await SendInvitationAsync(ctx.OwnerId, req, ctx.Title, token.Raw, ct);
        await audit.LogAsync(AuditActions.RefereeRequested, "RefereeRequest", req.Id.ToString(), new { claimId = ctx.ClaimId }, ctx.OwnerId, ct);
    }

    // shared with RefereeService.ResendAsync
    public async Task SendInvitationAsync(Guid ownerId, RefereeRequest req, string claimTitle, string rawToken, CancellationToken ct)
    {
        var owner = await db.Users.AsNoTracking().Where(u => u.Id == ownerId).Select(u => u.DisplayName).FirstAsync(ct);
        var baseUrl = (cfg["App:PublicBaseUrl"] ?? "").TrimEnd('/');
        await email.EnqueueAsync(new EmailMessage(req.RefereeEmail, req.RefereeName, "referee-invitation", new Dictionary<string, string>
        {
            ["RefereeName"] = req.RefereeName, ["CandidateName"] = owner, ["ClaimTitle"] = claimTitle,
            ["ExpiresOn"] = req.ExpiresAt.ToString("d MMM yyyy") + " (UTC)", ["Link"] = $"{baseUrl}/r/{rawToken}"
        }), ct);
    }
}
