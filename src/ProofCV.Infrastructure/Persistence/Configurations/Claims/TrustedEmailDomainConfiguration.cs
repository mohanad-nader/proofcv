namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ TrustedEmailDomainConfiguration ]=========
public sealed class TrustedEmailDomainConfiguration : IEntityTypeConfiguration<TrustedEmailDomain>
{
    public void Configure(EntityTypeBuilder<TrustedEmailDomain> b)
    {
        b.ToTable("TrustedEmailDomains");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.Domain).HasMaxLength(200).IsRequired();
        b.Property(x => x.InstitutionName).HasMaxLength(150).IsRequired();
        b.HasIndex(x => x.Domain).IsUnique();
    }
}
