namespace ProofCV.Infrastructure.Persistence.Configurations.Issuers;

// ======[ OrganizationDomainConfiguration ]=========
public sealed class OrganizationDomainConfiguration : IEntityTypeConfiguration<OrganizationDomain>
{
    public void Configure(EntityTypeBuilder<OrganizationDomain> b)
    {
        b.ToTable("OrganizationDomains");
        b.HasKey(x => new { x.OrganizationId, x.Domain });
        b.Property(x => x.Domain).HasMaxLength(200);
    }
}
