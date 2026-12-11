namespace ProofCV.Domain.Entities.Platform;

// ======[ Identity ]=========
public class ApplicationUser : IdentityUser<Guid>
{
    public ApplicationUser() { Id = Guid.CreateVersion7(); }
    public string DisplayName { get; set; } = "";
    public AccountStatus Status { get; set; } = AccountStatus.Active;
    public bool EmailNotificationsEnabled { get; set; } = true;
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public class ApplicationRole : IdentityRole<Guid>
{
    public ApplicationRole() { Id = Guid.CreateVersion7(); }
    public ApplicationRole(string name) : this() { Name = name; }
}

// ======[ Audit, notifications, email ]=========
public class AuditLogEntry : BaseEntity
{
    public DateTime OccurredAt { get; set; }
    public Guid? ActorUserId { get; set; }             // no FK on purpose
    public string? ActorEmail { get; set; }
    public string Action { get; set; } = "";
    public string TargetType { get; set; } = "";
    public string? TargetId { get; set; }
    public string? MetadataJson { get; set; }
    public string? IpAddress { get; set; }
}

public class Notification : BaseEntity
{
    public Guid UserId { get; set; }
    public NotificationType Type { get; set; }
    public string Title { get; set; } = ""; public string Body { get; set; } = ""; public string? LinkUrl { get; set; }
    public bool IsRead { get; set; } public DateTime? ReadAt { get; set; }
}

public class EmailOutbox : BaseEntity
{
    public string ToEmail { get; set; } = ""; public string? ToName { get; set; }
    public string TemplateKey { get; set; } = ""; public string DataJson { get; set; } = "{}"; public string? Subject { get; set; }
    public EmailStatus Status { get; set; } public int Attempts { get; set; }
    public DateTime NextAttemptAt { get; set; } public DateTime? LockedUntil { get; set; }
    public string? LastError { get; set; } public DateTime? SentAt { get; set; }
}

// ======[ Settings, disputes, jobs ]=========
public class PlatformSetting
{
    public string Key { get; set; } = ""; public string JsonValue { get; set; } = "{}";
    public DateTime UpdatedAt { get; set; } public Guid? UpdatedById { get; set; }
}

public class Dispute : BaseEntity
{
    public DisputeType Type { get; set; } public Guid RaisedById { get; set; }
    public Guid? ClaimId { get; set; } public Guid? CertificateId { get; set; } public Guid? TargetUserId { get; set; }
    public string Reason { get; set; } = ""; public DisputeStatus Status { get; set; }
    public string? ResolutionNote { get; set; } public Guid? ResolvedById { get; set; } public DateTime? ResolvedAt { get; set; }
}

public class JobRunLog : BaseEntity
{
    public string JobName { get; set; } = ""; public DateTime StartedAt { get; set; } public DateTime? FinishedAt { get; set; }
    public bool Success { get; set; } public int ItemsProcessed { get; set; } public string? Error { get; set; }
}
