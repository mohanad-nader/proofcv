using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;
namespace ProofCV.Application.Certificates;

// ======[ IssuerRecordStrategy ]=========  strategy never writes attempts; the recorder does
public sealed class IssuerRecordStrategy(IAppDbContext db, IClock clock, CertificateSigner signer) : IVerificationStrategy
{
    public VerificationMethod Method => VerificationMethod.IssuerRecord;
    private static StrategyResult Fail(string key, string message) => new(AttemptOutcome.Failed, null, key, "Issuer record check", ErrorMessage: message);

    public async Task<StrategyResult> StartAsync(VerificationContext context, Guid attemptId, CancellationToken ct = default)
    {
        var id = PublicIdGenerator.Normalize(context.Input.CertificatePublicId);
        if (id is null) return Fail("cert:unknown", "Enter a valid credential id.");
        var c = await db.Certificates.AsNoTracking().Include(x => x.Organization).FirstOrDefaultAsync(x => x.PublicId == id, ct);
        if (c?.Organization is null) return Fail("cert:unknown", "No credential with this id was found.");
        var key = $"cert:{c.Id}";
        if (c.RecipientUserId != context.OwnerId) return Fail(key, "This credential is not linked to your account. Claim it first.");
        if (!signer.Verify(c)) return Fail(key, "The credential record failed its integrity check.");
        if (c.RevokedAt is not null) return Fail(key, "This credential has been revoked by the issuer.");
        if (c.ExpiresAt is not null && c.ExpiresAt <= clock.UtcNow) return Fail(key, "This credential has expired.");
        if (c.Organization.Status != IssuerStatus.Approved) return Fail(key, "The issuing organization is not currently approved.");
        var json = JsonSerializer.Serialize(new { summary = $"Credential {PublicIdGenerator.Format(c.PublicId)} matches a record issued by {c.Organization.Name}.", publicId = c.PublicId });
        return new StrategyResult(AttemptOutcome.Succeeded, VerificationLevel.IssuerVerified, key, $"{c.Organization.Name} (approved issuer)", json, c.ExpiresAt);
    }
}
