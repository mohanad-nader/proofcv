namespace ProofCV.Infrastructure.Persistence.Configurations.Platform;

// ======[ JobRunLogConfiguration ]=========
public sealed class JobRunLogConfiguration : IEntityTypeConfiguration<JobRunLog>
{
    public void Configure(EntityTypeBuilder<JobRunLog> b)
    {
        b.ToTable("JobRunLogs");
        b.Property(x => x.JobName).HasMaxLength(80).IsRequired();
        b.Property(x => x.Error).HasMaxLength(2000);
        b.HasIndex(x => new { x.JobName, x.StartedAt }).IsDescending(false, true);
    }
}
