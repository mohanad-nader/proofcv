namespace ProofCV.Infrastructure.Persistence.Configurations.Issuers;

// ======[ OrganizationConfiguration ]=========
public sealed class OrganizationConfiguration : IEntityTypeConfiguration<Organization>
{
    public void Configure(EntityTypeBuilder<Organization> b)
    {
        b.ToTable("Organizations");
        b.Property(x => x.Name).HasMaxLength(200).IsRequired();
        b.Property(x => x.Description).HasMaxLength(1000);
        b.Property(x => x.Website).HasMaxLength(300);
        b.Property(x => x.ContactEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.LogoPath).HasMaxLength(300);
        b.Property(x => x.ApplicationNote).HasMaxLength(1500);
        b.Property(x => x.ReviewNote).HasMaxLength(1000);
        b.HasMany(x => x.Domains).WithOne().HasForeignKey(d => d.OrganizationId).OnDelete(DeleteBehavior.Cascade);
        b.HasMany(x => x.Members).WithOne(m => m.Organization).HasForeignKey(m => m.OrganizationId);
    }
}
