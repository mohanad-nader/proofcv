namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ KnownCertificateProviderConfiguration ]=========
public sealed class KnownCertificateProviderConfiguration : IEntityTypeConfiguration<KnownCertificateProvider>
{
    public void Configure(EntityTypeBuilder<KnownCertificateProvider> b)
    {
        b.ToTable("KnownCertificateProviders");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.Name).HasMaxLength(100).IsRequired();
        b.Property(x => x.Domain).HasMaxLength(200).IsRequired();
        b.Property(x => x.Notes).HasMaxLength(300);
        b.HasIndex(x => x.Domain).IsUnique();
    }
}
