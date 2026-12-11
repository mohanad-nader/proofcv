namespace ProofCV.Infrastructure.Persistence.Configurations.Platform;

// ======[ PlatformSettingConfiguration ]=========
public sealed class PlatformSettingConfiguration : IEntityTypeConfiguration<PlatformSetting>
{
    public void Configure(EntityTypeBuilder<PlatformSetting> b)
    {
        b.ToTable("PlatformSettings");
        b.HasKey(x => x.Key);
        b.Property(x => x.Key).HasMaxLength(80);
        b.Property(x => x.JsonValue).IsRequired();
    }
}
