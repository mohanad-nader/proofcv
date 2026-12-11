namespace ProofCV.Infrastructure.Persistence.Configurations.Platform;

// ======[ DisputeConfiguration ]=========
public sealed class DisputeConfiguration : IEntityTypeConfiguration<Dispute>
{
    public void Configure(EntityTypeBuilder<Dispute> b)
    {
        b.ToTable("Disputes");
        b.Property(x => x.Reason).HasMaxLength(2000).IsRequired();
        b.Property(x => x.ResolutionNote).HasMaxLength(2000);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RaisedById);
        b.HasOne<Claim>().WithMany().HasForeignKey(x => x.ClaimId);
        b.HasOne<Certificate>().WithMany().HasForeignKey(x => x.CertificateId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.TargetUserId);
        b.HasIndex(x => new { x.Status, x.CreatedAt });
    }
}
