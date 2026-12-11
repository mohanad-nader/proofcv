namespace ProofCV.Infrastructure.Persistence.Configurations.Issuers;

// ======[ CertificateConfiguration ]=========
public sealed class CertificateConfiguration : IEntityTypeConfiguration<Certificate>
{
    public void Configure(EntityTypeBuilder<Certificate> b)
    {
        b.ToTable("Certificates");
        b.Property(x => x.PublicId).HasMaxLength(20).IsRequired();
        b.Property(x => x.Title).HasMaxLength(200).IsRequired();
        b.Property(x => x.RecipientName).HasMaxLength(120).IsRequired();
        b.Property(x => x.RecipientEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.RevocationReason).HasMaxLength(500);
        b.Property(x => x.Signature).HasMaxLength(64).IsRequired();
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne(x => x.Organization).WithMany().HasForeignKey(x => x.OrganizationId);
        b.HasOne<CertificateTemplate>().WithMany().HasForeignKey(x => x.TemplateId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RecipientUserId);
        b.HasIndex(x => x.PublicId).IsUnique();
        b.HasIndex(x => new { x.OrganizationId, x.IssuedAt });
        b.HasIndex(x => x.RecipientEmail);
        b.HasIndex(x => x.RecipientUserId);
    }
}
