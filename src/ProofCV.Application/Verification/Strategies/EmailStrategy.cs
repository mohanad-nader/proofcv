using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;

namespace ProofCV.Application.Verification.Strategies;

// ======[ EmailStrategy ]=========
public sealed class EmailStrategy(IAppDbContext db, EmailChallengeService challenges, IClock clock) : IVerificationStrategy, IPendingStrategy
{
    public VerificationMethod Method => VerificationMethod.Email;

    public async Task<StrategyResult> StartAsync(VerificationContext ctx, Guid attemptId, CancellationToken ct = default)
    {
        var address = (ctx.Input.Email ?? "").Trim().ToLowerInvariant();
        if (address.Length is 0 or > 256 || !MailAddress.TryCreate(address, out var parsed) || parsed.Address != address || address.Count(c => c == '@') != 1)
            throw new StrategyValidationException(ErrorCodes.Validation, "Enter a valid email address.");
        var domain = address[(address.IndexOf('@') + 1)..];

        var trusted = await db.TrustedEmailDomains.AsNoTracking().Where(d => d.IsActive).ToListAsync(ct);
        bool Matches(TrustedEmailDomain d) => domain == d.Domain || domain.EndsWith("." + d.Domain, StringComparison.Ordinal);

        if (ctx.ClaimTypeKey == "education")
        {
            if (!trusted.Any(d => d.Kind == EmailDomainKind.Academic && Matches(d)))
                throw new StrategyValidationException(ErrorCodes.Validation, "Education claims need an address on a recognised academic domain.");
        }
        else if (!trusted.Any(Matches) && FreeMailDomains.Set.Contains(domain))
            throw new StrategyValidationException(ErrorCodes.Validation, "Use an organisation address. Free mail providers cannot show affiliation.");

        var since = clock.UtcNow.AddHours(-24);
        if (await db.EmailChallenges.CountAsync(e => e.ClaimId == ctx.ClaimId && e.CreatedAt > since, ct) >= EmailChallengeService.MaxPerClaimPer24h)
            throw new StrategyValidationException(ErrorCodes.RateLimited, "Too many confirmation emails for this claim today. Try again tomorrow.");

        var key = "email:" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(address))).ToLowerInvariant()[..12];
        return new StrategyResult(AttemptOutcome.Pending, null, key, "Email control check");
    }

    public Task OnAttemptCreatedAsync(VerificationContext ctx, Guid attemptId, StrategyResult result, CancellationToken ct = default) => challenges.CreateAsync(ctx, attemptId, ct);
}
