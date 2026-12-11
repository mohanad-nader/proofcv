namespace ProofCV.Infrastructure.Persistence.Configurations.Issuers;

// ======[ CertificateTemplateConfiguration ]=========
public sealed class CertificateTemplateConfiguration : IEntityTypeConfiguration<CertificateTemplate>
{
    public void Configure(EntityTypeBuilder<CertificateTemplate> b)
    {
        b.ToTable("CertificateTemplates");
        b.Property(x => x.Name).HasMaxLength(120).IsRequired();
        b.Property(x => x.TitleText).HasMaxLength(200).IsRequired();
        b.Property(x => x.BodyText).HasMaxLength(1000).IsRequired();
        b.Property(x => x.AccentColor).HasMaxLength(7).IsRequired();
        b.HasOne<Organization>().WithMany().HasForeignKey(x => x.OrganizationId);
    }
}
