namespace ProofCV.Application.Abstractions;

// ======[ Common.cs ]=========
public sealed record Result(bool Succeeded, string? ErrorCode = null, string? Error = null)
{
    public static Result Ok() => new(true);
    public static Result Fail(string code, string message) => new(false, code, message);
}

public sealed record Result<T>(bool Succeeded, T? Value = default, string? ErrorCode = null, string? Error = null)
{
    public static Result<T> Ok(T value) => new(true, value);
    public static Result<T> Fail(string code, string message) => new(false, default, code, message);
}

public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, int TotalCount);

public interface IClock { DateTime UtcNow { get; } }

public interface ICurrentUser
{
    Guid? UserId { get; }
    string? Email { get; }
    string? IpAddress { get; }
    bool IsAuthenticated { get; }
    bool IsInRole(string role);
}

public interface IAppDbContext
{
    DbSet<ApplicationUser> Users { get; }
    DbSet<ApplicationRole> Roles { get; }
    DbSet<IdentityUserRole<Guid>> UserRoles { get; }
    DbSet<AuditLogEntry> AuditLogEntries { get; }
    DbSet<Notification> Notifications { get; }
    DbSet<EmailOutbox> EmailOutbox { get; }
    DbSet<PlatformSetting> PlatformSettings { get; }
    DbSet<Dispute> Disputes { get; }
    DbSet<JobRunLog> JobRunLogs { get; }
    DbSet<ClaimType> ClaimTypes { get; }
    DbSet<Claim> Claims { get; }
    DbSet<ClaimSkill> ClaimSkills { get; }
    DbSet<Evidence> EvidenceItems { get; }
    DbSet<VerificationAttempt> VerificationAttempts { get; }
    DbSet<EmailChallenge> EmailChallenges { get; }
    DbSet<RefereeRequest> RefereeRequests { get; }
    DbSet<TrustScoreSnapshot> TrustScoreSnapshots { get; }
    DbSet<ScoreWeight> ScoreWeights { get; }
    DbSet<KnownCertificateProvider> KnownCertificateProviders { get; }
    DbSet<TrustedEmailDomain> TrustedEmailDomains { get; }
    DbSet<Organization> Organizations { get; }
    DbSet<OrganizationDomain> OrganizationDomains { get; }
    DbSet<OrganizationMember> OrganizationMembers { get; }
    DbSet<CertificateTemplate> CertificateTemplates { get; }
    DbSet<Certificate> Certificates { get; }
    DbSet<ExternalAccountLink> ExternalAccountLinks { get; }
    DbSet<Profile> Profiles { get; }
    DbSet<RecruiterProfile> RecruiterProfiles { get; }
    DbSet<SavedCandidate> SavedCandidates { get; }
    DbSet<ContactRequest> ContactRequests { get; }
    Task<int> SaveChangesAsync(CancellationToken ct = default);
    DatabaseFacade Database { get; }
}

public interface IModuleSeeder { int Order { get; } Task SeedAsync(IServiceProvider sp, CancellationToken ct); }
