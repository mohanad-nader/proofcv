namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ ClaimTypeConfiguration ]=========
public sealed class ClaimTypeConfiguration : IEntityTypeConfiguration<ClaimType>
{
    public void Configure(EntityTypeBuilder<ClaimType> b)
    {
        b.ToTable("ClaimTypes");
        b.HasKey(x => x.Id);
        b.Property(x => x.Id).ValueGeneratedOnAdd();
        b.Property(x => x.Key).HasMaxLength(40).IsRequired();
        b.Property(x => x.DisplayName).HasMaxLength(80).IsRequired();
        b.Property(x => x.Icon).HasMaxLength(40).IsRequired();
        b.Property(x => x.FieldSchemaJson).IsRequired();
        b.HasIndex(x => x.Key).IsUnique();
    }
}
