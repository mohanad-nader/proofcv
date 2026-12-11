using ProofCV.Application.Abstractions;
using ProofCV.Domain.Enums;

namespace ProofCV.Application.Profiles;

// ======[ Banner text for revoked and expired claims (used by the profile view) ]=========
public sealed record ClaimBannerInfo(string Kind, string Text);

public static class ClaimBanner
{
    public static ClaimBannerInfo? For(PublicClaimView c) => c.Status switch
    {
        ClaimStatus.Revoked => new("revoked", LastRevokedAt(c) is { } d ? $"Revoked on {d:d MMM yyyy}" : "Revoked"),
        ClaimStatus.Expired => new("expired", c.ExpiresAt is { } e ? $"Verification expired on {e:d MMM yyyy}" : "Verification expired"),
        _ => null
    };

    private static DateTime? LastRevokedAt(PublicClaimView c) =>
        c.History.Where(h => h.Outcome == AttemptOutcome.Revoked).Select(h => (DateTime?)h.At).OrderByDescending(d => d).FirstOrDefault();
}
