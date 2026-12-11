namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ TrustScoreSnapshotConfiguration ]=========
public sealed class TrustScoreSnapshotConfiguration : IEntityTypeConfiguration<TrustScoreSnapshot>
{
    public void Configure(EntityTypeBuilder<TrustScoreSnapshot> b)
    {
        b.ToTable("TrustScoreSnapshots");
        b.HasKey(x => x.UserId);
        b.Property(x => x.UserId).ValueGeneratedNever();
        b.Property(x => x.Band).HasMaxLength(30).IsRequired();
        b.Property(x => x.BreakdownJson).IsRequired();
        b.HasOne<ApplicationUser>().WithOne().HasForeignKey<TrustScoreSnapshot>(x => x.UserId);
    }
}
