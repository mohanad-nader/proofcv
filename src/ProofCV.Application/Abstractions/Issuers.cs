namespace ProofCV.Application.Abstractions;

// ======[ Issuers.cs ]=========  (C)
public sealed record IssuerApplicationRequest(string Name, string? Description, string? Website, string ContactEmail, string ApplicationNote, IReadOnlyList<string> Domains);
public sealed record OrganizationView(Guid Id, string Name, IssuerStatus Status, string? ReviewNote, string ContactEmail, string? Website);

public interface IIssuerService
{
    Task<Result<Guid>> ApplyAsync(Guid userId, IssuerApplicationRequest request, CancellationToken ct = default);
    Task<Result> ApproveAsync(Guid adminId, Guid organizationId, CancellationToken ct = default);       // adds Issuer role via IUserRoleService, notifies, audit
    Task<Result> RejectAsync(Guid adminId, Guid organizationId, string note, CancellationToken ct = default);
    Task<Result> SuspendAsync(Guid adminId, Guid organizationId, string note, CancellationToken ct = default);   // suspended orgs cannot issue; existing certificates stay valid
    Task<OrganizationView?> GetForMemberAsync(Guid userId, CancellationToken ct = default);
}

public sealed record IssueCertificateRequest(Guid TemplateId, string RecipientName, string RecipientEmail, DateTime? ExpiresAt);
public sealed record CertificateIssued(Guid CertificateId, string PublicId, string VerificationUrl);

public interface ICertificateService
{
    Task<Result<CertificateIssued>> IssueAsync(Guid issuerUserId, IssueCertificateRequest request, CancellationToken ct = default);
    Task<Result> RevokeAsync(Guid issuerUserId, Guid certificateId, string reason, CancellationToken ct = default);
    Task<Result> RevokeByAdminAsync(Guid adminId, Guid certificateId, string reason, CancellationToken ct = default);
    Task<Result<Guid>> ClaimForCandidateAsync(Guid candidateId, string publicId, CancellationToken ct = default);   // binds RecipientUserId if candidate's confirmed email matches; returns certificateId
}

public sealed record CertificatePublicView(string PublicId, string Title, string RecipientName, string OrganizationName, bool OrganizationApproved,
    DateTime IssuedAt, DateTime? ExpiresAt, DateTime? RevokedAt, string? RevocationReason, string State /* Valid|Expired|Revoked|OrganizationSuspended */, bool SignatureValid);
public interface ICertificatePublicQuery { Task<CertificatePublicView?> GetByPublicIdAsync(string publicId, CancellationToken ct = default); }

public sealed record ExternalAccountView(ExternalProvider Provider, string Handle, string ProfileUrl, LinkStatus Status, DateTime? LastSyncAt, string? SnapshotJson, bool IsPublic);
public sealed record CodeforcesChallenge(string Handle, string Code, DateTime ExpiresAt, string Instructions);

public interface IExternalAccountService
{
    Task<IReadOnlyList<ExternalAccountView>> ListAsync(Guid userId, CancellationToken ct = default);
    Task<Result<CodeforcesChallenge>> BeginCodeforcesLinkAsync(Guid userId, string handle, CancellationToken ct = default);
    Task<Result> ConfirmCodeforcesLinkAsync(Guid userId, CancellationToken ct = default);
    Task<Result> CompleteGitHubLinkAsync(Guid userId, string githubUserId, string login, CancellationToken ct = default);
    Task<Result> UnlinkAsync(Guid userId, ExternalProvider provider, CancellationToken ct = default);            // supersedes API attempts by SourceKey, audit
}
