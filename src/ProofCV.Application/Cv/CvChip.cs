using System.Globalization;
using ProofCV.Domain.Enums;
using ProofCV.Domain.Labels;

namespace ProofCV.Application.Cv;

// ======[ CvChip ]=========
public static class CvChip
{
    public static string Build(ClaimStatus status, VerificationLevel level, DateTime? verifiedAt, DateTime statusChangedAt) => status switch
    {
        ClaimStatus.Verified => $"{VerificationLabels.DisplayName(level)} · {(verifiedAt ?? statusChangedAt).ToString("d MMM yyyy", CultureInfo.InvariantCulture)}",
        ClaimStatus.Pending => "Verification pending", ClaimStatus.Failed => "Verification failed", ClaimStatus.Expired => "Verification expired",
        ClaimStatus.Revoked => $"REVOKED {statusChangedAt.ToString("d MMM yyyy", CultureInfo.InvariantCulture)}", _ => "Self-declared"
    };
}
