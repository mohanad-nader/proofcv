namespace ProofCV.Infrastructure.Persistence.Configurations.Platform;

// ======[ ApplicationUserConfiguration ]=========
public sealed class ApplicationUserConfiguration : IEntityTypeConfiguration<ApplicationUser>
{
    public void Configure(EntityTypeBuilder<ApplicationUser> b)
    {
        b.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
    }
}
