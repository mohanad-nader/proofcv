namespace ProofCV.Infrastructure.Persistence.Configurations.Claims;

// ======[ ClaimSkillConfiguration ]=========
public sealed class ClaimSkillConfiguration : IEntityTypeConfiguration<ClaimSkill>
{
    public void Configure(EntityTypeBuilder<ClaimSkill> b)
    {
        b.ToTable("ClaimSkills");
        b.HasKey(x => new { x.ClaimId, x.SkillKey });
        b.Property(x => x.SkillKey).HasMaxLength(60);
        b.Property(x => x.SkillName).HasMaxLength(60).IsRequired();
        b.HasIndex(x => x.SkillKey);
    }
}
