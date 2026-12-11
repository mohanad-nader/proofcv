using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace ProofCV.Infrastructure.Persistence;

// ======[ AppDbContext ]=========
public sealed class AppDbContext(DbContextOptions<AppDbContext> options, IClock clock)
    : IdentityDbContext<ApplicationUser, ApplicationRole, Guid>(options), IAppDbContext
{
    public DbSet<AuditLogEntry> AuditLogEntries => Set<AuditLogEntry>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<EmailOutbox> EmailOutbox => Set<EmailOutbox>();
    public DbSet<PlatformSetting> PlatformSettings => Set<PlatformSetting>();
    public DbSet<Dispute> Disputes => Set<Dispute>();
    public DbSet<JobRunLog> JobRunLogs => Set<JobRunLog>();
    public DbSet<ClaimType> ClaimTypes => Set<ClaimType>();
    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<ClaimSkill> ClaimSkills => Set<ClaimSkill>();
    public DbSet<Evidence> EvidenceItems => Set<Evidence>();
    public DbSet<VerificationAttempt> VerificationAttempts => Set<VerificationAttempt>();
    public DbSet<EmailChallenge> EmailChallenges => Set<EmailChallenge>();
    public DbSet<RefereeRequest> RefereeRequests => Set<RefereeRequest>();
    public DbSet<TrustScoreSnapshot> TrustScoreSnapshots => Set<TrustScoreSnapshot>();
    public DbSet<ScoreWeight> ScoreWeights => Set<ScoreWeight>();
    public DbSet<KnownCertificateProvider> KnownCertificateProviders => Set<KnownCertificateProvider>();
    public DbSet<TrustedEmailDomain> TrustedEmailDomains => Set<TrustedEmailDomain>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<OrganizationDomain> OrganizationDomains => Set<OrganizationDomain>();
    public DbSet<OrganizationMember> OrganizationMembers => Set<OrganizationMember>();
    public DbSet<CertificateTemplate> CertificateTemplates => Set<CertificateTemplate>();
    public DbSet<Certificate> Certificates => Set<Certificate>();
    public DbSet<ExternalAccountLink> ExternalAccountLinks => Set<ExternalAccountLink>();
    public DbSet<Profile> Profiles => Set<Profile>();
    public DbSet<RecruiterProfile> RecruiterProfiles => Set<RecruiterProfile>();
    public DbSet<SavedCandidate> SavedCandidates => Set<SavedCandidate>();
    public DbSet<ContactRequest> ContactRequests => Set<ContactRequest>();

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);                                   // Identity tables first
        b.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

        // ======[ Restrict by default for our own entities ]=========
        // Runs after the configurations so FKs created there are covered; anything configured explicitly (Cascade, NoAction) is kept.
        foreach (var fk in b.Model.GetEntityTypes().Where(e => e.ClrType.Namespace?.StartsWith("ProofCV.Domain", StringComparison.Ordinal) == true).SelectMany(e => e.GetForeignKeys()))
        {
            var source = ((IConventionForeignKey)fk).GetDeleteBehaviorConfigurationSource();
            if (source is not (ConfigurationSource.Explicit or ConfigurationSource.DataAnnotation)) fk.DeleteBehavior = DeleteBehavior.Restrict;
        }

        // ======[ SQLite (tests) has no rowversion ]=========
        if (Database.IsSqlite())
            foreach (var p in b.Model.GetEntityTypes().SelectMany(e => e.GetProperties()).Where(p => p.Name == "RowVersion"))
            { p.IsNullable = true; p.ValueGenerated = ValueGenerated.Never; p.IsConcurrencyToken = false; }
    }

    // ======[ UTC convention ]=========
    protected override void ConfigureConventions(ModelConfigurationBuilder cb)
    {
        cb.Properties<DateTime>().HaveConversion<UtcConverter>();
        cb.Properties<DateTime?>().HaveConversion<NullableUtcConverter>();
    }

    public override Task<int> SaveChangesAsync(CancellationToken ct = default)
    {
        var now = clock.UtcNow;
        foreach (var e in ChangeTracker.Entries())
        {
            if (e.State == EntityState.Added && e.Entity is BaseEntity be && be.CreatedAt == default) be.CreatedAt = now;
            if (e.State == EntityState.Added && e.Entity is ApplicationUser u && u.CreatedAt == default) u.CreatedAt = now;
            if (e.State is EntityState.Added or EntityState.Modified && e.Entity is IHasUpdatedAt h) h.UpdatedAt = now;
        }
        return base.SaveChangesAsync(ct);
    }
}

public sealed class UtcConverter() : ValueConverter<DateTime, DateTime>(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
public sealed class NullableUtcConverter() : ValueConverter<DateTime?, DateTime?>(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);
