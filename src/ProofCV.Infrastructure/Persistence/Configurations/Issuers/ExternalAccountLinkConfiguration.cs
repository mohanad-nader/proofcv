namespace ProofCV.Infrastructure.Persistence.Configurations.Issuers;

// ======[ ExternalAccountLinkConfiguration ]=========
public sealed class ExternalAccountLinkConfiguration : IEntityTypeConfiguration<ExternalAccountLink>
{
    public void Configure(EntityTypeBuilder<ExternalAccountLink> b)
    {
        b.ToTable("ExternalAccountLinks");
        b.Property(x => x.ExternalUserId).HasMaxLength(100).IsRequired();
        b.Property(x => x.Handle).HasMaxLength(100).IsRequired();
        b.Property(x => x.ProfileUrl).HasMaxLength(300).IsRequired();
        b.Property(x => x.ChallengeCode).HasMaxLength(40);
        b.Property(x => x.LastSyncError).HasMaxLength(500);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId);
        b.HasIndex(x => new { x.UserId, x.Provider }).IsUnique();
        b.HasIndex(x => new { x.Provider, x.ExternalUserId }).IsUnique();
    }
}
