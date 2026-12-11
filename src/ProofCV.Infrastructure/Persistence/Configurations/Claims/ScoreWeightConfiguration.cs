namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ ScoreWeightConfiguration ]=========
public sealed class ScoreWeightConfiguration : IEntityTypeConfiguration<ScoreWeight>
{
    public void Configure(EntityTypeBuilder<ScoreWeight> b)
    {
        b.ToTable("ScoreWeights");
        b.HasKey(x => x.Level);
        b.Property(x => x.Level).ValueGeneratedNever();
    }
}
