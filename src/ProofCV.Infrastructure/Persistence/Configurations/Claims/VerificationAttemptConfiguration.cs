namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ VerificationAttemptConfiguration ]=========
public sealed class VerificationAttemptConfiguration : IEntityTypeConfiguration<VerificationAttempt>
{
    public void Configure(EntityTypeBuilder<VerificationAttempt> b)
    {
        b.ToTable("VerificationAttempts");
        b.Property(x => x.SourceKey).HasMaxLength(120).IsRequired();
        b.Property(x => x.VerifierDisplay).HasMaxLength(200).IsRequired();
        b.Property(x => x.ErrorMessage).HasMaxLength(1000);
        b.HasOne<VerificationAttempt>().WithMany().HasForeignKey(x => x.SupersedesAttemptId).OnDelete(DeleteBehavior.NoAction);
        b.HasIndex(x => new { x.ClaimId, x.StartedAt });
        b.HasIndex(x => x.SourceKey);
        b.HasIndex(x => new { x.Outcome, x.ExpiresAt });
    }
}
