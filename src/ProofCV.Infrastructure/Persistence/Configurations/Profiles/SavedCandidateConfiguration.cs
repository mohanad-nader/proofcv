namespace ProofCV.Infrastructure.Persistence.Configurations.Profiles;

// ======[ SavedCandidateConfiguration ]=========
public sealed class SavedCandidateConfiguration : IEntityTypeConfiguration<SavedCandidate>
{
    public void Configure(EntityTypeBuilder<SavedCandidate> b)
    {
        b.ToTable("SavedCandidates");
        b.Property(x => x.ShortlistName).HasMaxLength(80);
        b.Property(x => x.Note).HasMaxLength(1000);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.RecruiterId);
        b.HasOne<ApplicationUser>().WithMany().HasForeignKey(x => x.CandidateId);
        b.HasIndex(x => new { x.RecruiterId, x.CandidateId }).IsUnique();
    }
}
