namespace ProofCV.Infrastructure.Persistence.Configurations.Issuers;

// ======[ OrganizationMemberConfiguration ]=========
public sealed class OrganizationMemberConfiguration : IEntityTypeConfiguration<OrganizationMember>
{
    public void Configure(EntityTypeBuilder<OrganizationMember> b)
    {
        b.ToTable("OrganizationMembers");
        b.HasKey(x => new { x.OrganizationId, x.UserId });
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.UserId);
    }
}
