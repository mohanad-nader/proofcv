namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ ClaimConfiguration ]=========
public sealed class ClaimConfiguration : IEntityTypeConfiguration<Claim>
{
    public void Configure(EntityTypeBuilder<Claim> b)
    {
        b.ToTable("Claims");
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.Organization).HasMaxLength(200);
        b.Property(x => x.Description).HasMaxLength(2000);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne(x => x.Owner).WithMany().HasForeignKey(x => x.OwnerId);
        b.HasOne(x => x.ClaimType).WithMany().HasForeignKey(x => x.ClaimTypeId);
        b.HasOne(x => x.Certificate).WithMany().HasForeignKey(x => x.CertificateId);
        b.HasMany(x => x.Skills).WithOne().HasForeignKey(s => s.ClaimId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Evidence).WithOne().HasForeignKey(e => e.ClaimId);
        b.HasMany(x => x.Attempts).WithOne().HasForeignKey(a => a.ClaimId);
        b.HasIndex(x => new { x.OwnerId, x.IsArchived });
        b.HasIndex(x => new { x.Status, x.CurrentLevel });
        b.HasIndex(x => x.ClaimTypeId);
    }
}
