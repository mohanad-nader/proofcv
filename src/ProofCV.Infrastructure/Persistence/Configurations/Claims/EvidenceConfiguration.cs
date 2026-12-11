namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ EvidenceConfiguration ]=========
public sealed class EvidenceConfiguration : IEntityTypeConfiguration<Evidence>
{
    public void Configure(EntityTypeBuilder<Evidence> b)
    {
        b.ToTable("EvidenceItems");
        b.Property(x => x.Label).HasMaxLength(200).IsRequired();
        b.Property(x => x.Url).HasMaxLength(2000);
        b.Property(x => x.StoredPath).HasMaxLength(300);
        b.Property(x => x.OriginalFileName).HasMaxLength(200);
        b.Property(x => x.ContentType).HasMaxLength(100);
        b.Property(x => x.Sha256).HasMaxLength(64);
        b.HasOne<Certificate>().WithMany().HasForeignKey(x => x.CertificateId);
    }
}
