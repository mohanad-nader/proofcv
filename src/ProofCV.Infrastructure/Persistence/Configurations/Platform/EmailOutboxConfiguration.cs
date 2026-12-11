namespace ProofCV.Infrastructure.Persistence.Configurations.Platform;

// ======[ EmailOutboxConfiguration ]=========
public sealed class EmailOutboxConfiguration : IEntityTypeConfiguration<EmailOutbox>
{
    public void Configure(EntityTypeBuilder<EmailOutbox> b)
    {
        b.ToTable("EmailOutbox");
        b.Property(x => x.ToEmail).HasMaxLength(256).IsRequired();
        b.Property(x => x.ToName).HasMaxLength(120);
        b.Property(x => x.TemplateKey).HasMaxLength(60).IsRequired();
        b.Property(x => x.DataJson).IsRequired();
        b.Property(x => x.Subject).HasMaxLength(200);
        b.Property(x => x.LastError).HasMaxLength(1000);
        b.HasIndex(x => new { x.Status, x.NextAttemptAt });
    }
}
