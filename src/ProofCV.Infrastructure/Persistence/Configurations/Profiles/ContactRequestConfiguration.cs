namespace ProofCV.Infrastructure.Persistence.Configurations.Profiles;

// ======[ ContactRequestConfiguration ]=========
public sealed class ContactRequestConfiguration : IEntityTypeConfiguration<ContactRequest>
{
    public void Configure(EntityTypeBuilder<ContactRequest> b)
    {
        b.ToTable("ContactRequests");
        b.Property(x => x.Subject).HasMaxLength(150).IsRequired();
        b.Property(x => x.Message).HasMaxLength(1500).IsRequired();
        b.Property(x => x.SharedEmail).HasMaxLength(256);
        b.Property(x => x.RowVersion).IsRowVersion();
        b.HasOne(x => x.Recruiter).WithMany().HasForeignKey(x => x.RecruiterId);
        b.HasOne(x => x.Candidate).WithMany().HasForeignKey(x => x.CandidateId);
        b.HasIndex(x => new { x.CandidateId, x.Status });
        b.HasIndex(x => new { x.RecruiterId, x.CreatedAt });
        b.HasIndex(x => new { x.RecruiterId, x.CandidateId }).IsUnique().HasFilter("[Status] = 0").HasDatabaseName("UX_ContactRequest_Pending");
    }
}
