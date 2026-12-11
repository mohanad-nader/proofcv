namespace ProofCV.Domain.Labels;

// ======[ Display text for levels and statuses ]=========
public static class VerificationLabels
{
    public static string DisplayName(VerificationLevel l) => l switch
    {
        VerificationLevel.IssuerVerified => "Issuer-verified", VerificationLevel.AccountApiVerified => "Account/API-verified",
        VerificationLevel.RefereeConfirmed => "Referee-confirmed", VerificationLevel.EmailVerified => "Email-verified",
        VerificationLevel.LinkChecked => "Link-checked", _ => "Self-claimed"
    };

    public static string Limitation(VerificationLevel l) => l switch
    {
        VerificationLevel.IssuerVerified => "Credential matches a record from an approved issuer.",
        VerificationLevel.AccountApiVerified => "The candidate showed control of the account and the platform read its data. This does not prove overall skill or work quality.",
        VerificationLevel.RefereeConfirmed => "A person invited to review this claim answered. The platform cannot guarantee that person's honesty or authority.",
        VerificationLevel.EmailVerified => "The candidate showed control of an email address. This alone does not prove enrollment or graduation.",
        VerificationLevel.LinkChecked => "The URL is reachable and passes basic domain checks. Reachability does not prove the credential is genuine.",
        _ => "The candidate entered this claim without independent verification."
    };

    public static string CssClass(VerificationLevel l) => l switch
    {
        VerificationLevel.IssuerVerified => "lvl-issuer", VerificationLevel.AccountApiVerified => "lvl-api", VerificationLevel.RefereeConfirmed => "lvl-referee",
        VerificationLevel.EmailVerified => "lvl-email", VerificationLevel.LinkChecked => "lvl-link", _ => "lvl-self"
    };

    public static string Icon(VerificationLevel l) => l switch   // Bootstrap Icons names
    {
        VerificationLevel.IssuerVerified => "patch-check-fill", VerificationLevel.AccountApiVerified => "plug-fill", VerificationLevel.RefereeConfirmed => "person-check-fill",
        VerificationLevel.EmailVerified => "envelope-check-fill", VerificationLevel.LinkChecked => "link-45deg", _ => "person-fill"
    };

    public static string Describe(ClaimStatus s) => s switch
    {
        ClaimStatus.Verified => "Verified", ClaimStatus.Pending => "Verification pending", ClaimStatus.Failed => "Verification failed",
        ClaimStatus.Expired => "Verification expired", ClaimStatus.Revoked => "Revoked", _ => "Self-claimed"
    };
}
