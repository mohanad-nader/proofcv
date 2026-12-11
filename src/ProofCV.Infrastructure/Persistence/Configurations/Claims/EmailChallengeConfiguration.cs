namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ EmailChallengeConfiguration ]=========
public sealed class EmailChallengeConfiguration : IEntityTypeConfiguration<EmailChallenge>
{
    public void Configure(EntityTypeBuilder<EmailChallenge> b)
    {
        b.ToTable("EmailChallenges");
        b.Property(x => x.Email).HasMaxLength(256).IsRequired();
        b.Property(x => x.TokenHash).HasMaxLength(64).IsRequired();
        b.HasOne<Claim>().WithMany().HasForeignKey(x => x.ClaimId);
        b.HasOne<VerificationAttempt>().WithMany().HasForeignKey(x => x.AttemptId);
        b.HasIndex(x => x.TokenHash).IsUnique();
    }
}
