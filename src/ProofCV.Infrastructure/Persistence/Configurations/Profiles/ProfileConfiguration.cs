namespace ProofCV.Infrastructure.Persistence.Configurations.Profiles;

// ======[ ProfileConfiguration ]=========
public sealed class ProfileConfiguration : IEntityTypeConfiguration<Profile>
{
    public void Configure(EntityTypeBuilder<Profile> b)
    {
        b.ToTable("Profiles");
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).ValueGeneratedNever();
        b.Property(x => x.Slug).HasMaxLength(60).IsRequired();
        b.Property(x => x.Headline).HasMaxLength(160);
        b.Property(x => x.Summary).HasMaxLength(1500);
        b.Property(x => x.Location).HasMaxLength(100);
        b.Property(x => x.PublicEmail).HasMaxLength(256);
        b.Property(x => x.TemplateKey).HasMaxLength(30).IsRequired();
        b.HasOne(x => x.User).WithOne().HasForeignKey<Profile>(x => x.UserId);
        b.HasIndex(x => x.Slug).IsUnique();
        b.HasIndex(x => x.IsPublic);
    }
}
