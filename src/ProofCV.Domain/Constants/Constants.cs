namespace ProofCV.Domain.Constants;

// ======[ Roles and policies ]=========
public static class RoleNames
{
    public const string Admin = "Admin", Candidate = "Candidate", Issuer = "Issuer", Recruiter = "Recruiter";
    public static readonly string[] All = [Admin, Candidate, Issuer, Recruiter];
}

public static class Policies
{
    public const string AdminOnly = "AdminOnly";
    public const string CandidateOnly = "CandidateOnly";
    public const string RecruiterOnly = "RecruiterOnly";
    public const string ApprovedIssuer = "ApprovedIssuer";   // registered by C (role Issuer + approved org membership)
    public const string ClaimOwner = "ClaimOwner";           // resource policy, registered by B
}

public static class RateLimitPolicies
{
    public const string Auth = "auth";               // login, register, forgot password: 10 / 5 min / IP
    public const string Referee = "referee";         // 20 / 10 min / IP
    public const string PublicLookup = "public";     // /p, /verify: 60 / min / IP
    public const string VerifyApi = "verify-api";    // starting verifications: 10 / min / user
    public const string ContactRequest = "contact";  // 10 / hour / user
}

public static class ErrorCodes
{
    public const string NotFound = "not_found", Forbidden = "forbidden", Validation = "validation", Conflict = "conflict",
        RateLimited = "rate_limited", TokenExpired = "token_expired", TokenUsed = "token_used", TokenInvalid = "token_invalid",
        ExternalUnavailable = "external_unavailable", NotAllowedMethod = "method_not_allowed", Unsupported = "unsupported";
}

public static class AuditActions
{
    public const string UserRegistered = "user.registered", UserRoleAdded = "user.role.added", UserRoleRemoved = "user.role.removed",
        UserSuspended = "user.suspended", UserReactivated = "user.reactivated", PasswordChanged = "user.password.changed",
        IssuerApplied = "issuer.applied", IssuerApproved = "issuer.approved", IssuerRejected = "issuer.rejected", IssuerSuspended = "issuer.suspended",
        CertificateIssued = "certificate.issued", CertificateRevoked = "certificate.revoked", CertificateRevokedAdmin = "certificate.revoked.admin",
        CertificateClaimed = "certificate.claimed",
        ClaimStatusChanged = "claim.status.changed", ClaimInvalidatedAdmin = "claim.invalidated.admin",
        EvidenceUploaded = "evidence.uploaded", EvidenceRemoved = "evidence.removed",
        RefereeRequested = "referee.requested", RefereeResponded = "referee.responded",
        ExternalLinked = "external.linked", ExternalUnlinked = "external.unlinked",
        ProfileVisibilityChanged = "profile.visibility.changed", ProfileHiddenAdmin = "profile.hidden.admin",
        ContactSent = "contact.sent", ContactAccepted = "contact.accepted", ContactRejected = "contact.rejected",
        DisputeRaised = "dispute.raised", DisputeResolved = "dispute.resolved",
        PolicyUpdated = "policy.updated", ScoreWeightsUpdated = "scoreweights.updated", CatalogUpdated = "catalog.updated";
}
