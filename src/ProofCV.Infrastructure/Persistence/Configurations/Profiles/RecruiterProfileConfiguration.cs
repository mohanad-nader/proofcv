namespace ProofCV.Infrastructure.Persistence.Configurations.Profiles;

// ======[ RecruiterProfileConfiguration ]=========
public sealed class RecruiterProfileConfiguration : IEntityTypeConfiguration<RecruiterProfile>
{
    public void Configure(EntityTypeBuilder<RecruiterProfile> b)
    {
        b.ToTable("RecruiterProfiles");
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).ValueGeneratedNever();
        b.Property(x => x.CompanyName).HasMaxLength(200).IsRequired();
        b.Property(x => x.CompanyWebsite).HasMaxLength(300);
        b.Property(x => x.JobTitle).HasMaxLength(120);
        b.Property(x => x.About).HasMaxLength(1000);
        b.HasOne<ApplicationUser>().WithOne().HasForeignKey<RecruiterProfile>(x => x.UserId);
    }
}
