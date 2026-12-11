namespace ProofCV.Infrastructure.Persistence.Configurations.Platform;

// ======[ AuditLogEntryConfiguration ]=========
public sealed class AuditLogEntryConfiguration : IEntityTypeConfiguration<AuditLogEntry>
{
    public void Configure(EntityTypeBuilder<AuditLogEntry> b)
    {
        b.ToTable("AuditLogEntries");
        b.Property(x => x.ActorEmail).HasMaxLength(256);
        b.Property(x => x.Action).HasMaxLength(100).IsRequired();
        b.Property(x => x.TargetType).HasMaxLength(60).IsRequired();
        b.Property(x => x.TargetId).HasMaxLength(64);
        b.Property(x => x.IpAddress).HasMaxLength(45);
        b.HasIndex(x => x.OccurredAt);
        b.HasIndex(x => x.Action);
        b.HasIndex(x => new { x.TargetType, x.TargetId });
        b.HasIndex(x => x.ActorUserId);                       // no HasOne calls: audit rows never cascade
    }
}
