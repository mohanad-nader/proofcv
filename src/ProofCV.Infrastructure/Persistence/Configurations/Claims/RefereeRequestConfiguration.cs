namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ RefereeRequestConfiguration ]=========
public sealed class RefereeRequestConfiguration : IEntityTypeConfiguration<RefereeRequest>
{
    public void Configure(EntityTypeBuilder<RefereeRequest> b)
    {
        b.ToTable("RefereeRequests");
        b.Property(x => x.RefereeName).HasMaxLength(120).IsRequired();
        b.Property(x => x.RefereeEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        b.Property(x => x.ReasonText).HasMaxLength(1000);
        b.Property(x => x.ResponderIpHash).HasMaxLength(64);
        b.HasOne(x => x.Claim).WithMany().HasForeignKey(x => x.ClaimId);
        b.HasOne<VerificationAttempt>().WithMany().HasForeignKey(x => x.AttemptId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RequestedByUserId);
        b.HasIndex(x => x.TokenHash).IsUnique();
        b.HasIndex(x => x.ClaimId);
        b.HasIndex(x => new { x.Response, x.ExpiresAt });
    }
}
