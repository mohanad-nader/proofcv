namespace ProofCV.Application.Abstractions;

// ======[ Platform.cs ]=========  (implemented by A)
public interface IAuditLogger
{
    // Actor is taken from ICurrentUser. Pass actorOverride for background jobs.
    Task LogAsync(string action, string targetType, string? targetId, object? metadata = null, Guid? actorOverride = null, CancellationToken ct = default);
}

public sealed record NotificationRequest(Guid UserId, NotificationType Type, string Title, string Body,
    string? LinkUrl = null, string? EmailTemplate = null, IReadOnlyDictionary<string, string>? EmailData = null);

public interface INotificationService { Task NotifyAsync(NotificationRequest request, CancellationToken ct = default); }   // EmailTemplate != null also queues an email

public sealed record NotificationView(Guid Id, NotificationType Type, string Title, string Body, string? LinkUrl, bool IsRead, DateTime CreatedAt);

public interface INotificationQuery
{
    Task<int> UnreadCountAsync(Guid userId, CancellationToken ct = default);
    Task<PagedResult<NotificationView>> ListAsync(Guid userId, int page, int pageSize, bool unreadOnly, CancellationToken ct = default);
    Task MarkReadAsync(Guid userId, Guid? notificationId, CancellationToken ct = default);   // null = mark all
}

public sealed record EmailMessage(string To, string? ToName, string TemplateKey, IReadOnlyDictionary<string, string> Data, string? SubjectOverride = null);
public interface IEmailSender { Task EnqueueAsync(EmailMessage message, CancellationToken ct = default); }   // writes EmailOutbox row only

public sealed record GeneratedToken(string Raw, string Hash);
public interface ITokenService
{
    GeneratedToken Create(int byteLength = 32);      // Raw = base64url of RandomNumberGenerator bytes, Hash = hex SHA-256 of Raw
    string Hash(string rawToken);
    bool HashEquals(string a, string b);             // CryptographicOperations.FixedTimeEquals
}

public sealed record PolicyValues(
    int RefereeTokenHours = 168, int EmailChallengeMinutes = 30, int MaxRefereeRequestsPerClaim = 3,
    int MaxUploadBytes = 5_242_880, int MaxEvidencePerClaim = 10, int MaxContactRequestsPerDay = 10,
    int LinkCheckTimeoutSeconds = 5, int ContactRequestExpiryDays = 30);
public interface IPlatformPolicy { Task<PolicyValues> GetAsync(CancellationToken ct = default); Task SaveAsync(PolicyValues values, CancellationToken ct = default); }

public sealed record StoredFile(string StoredPath, string OriginalName, string ContentType, long SizeBytes, string Sha256);
public interface IFileStorage
{
    Task<StoredFile> SaveAsync(Stream content, string originalName, string contentType, string container, CancellationToken ct = default);   // random file name, outside wwwroot
    Task<Stream?> OpenReadAsync(string storedPath, CancellationToken ct = default);
    Task DeleteAsync(string storedPath, CancellationToken ct = default);
}

public interface IQrCodeService { byte[] RenderPng(string content, int pixelsPerModule = 10); string RenderSvg(string content); }

public sealed record RaiseDisputeRequest(DisputeType Type, string Reason, Guid? ClaimId = null, Guid? CertificateId = null, Guid? TargetUserId = null);
public interface IDisputeService { Task<Result<Guid>> RaiseAsync(Guid raisedById, RaiseDisputeRequest request, CancellationToken ct = default); }

public interface IUserRoleService
{
    Task<Result> AddToRoleAsync(Guid userId, string role, CancellationToken ct = default);       // also refreshes the security stamp
    Task<Result> RemoveFromRoleAsync(Guid userId, string role, CancellationToken ct = default);
    Task<IReadOnlyList<string>> GetRolesAsync(Guid userId, CancellationToken ct = default);
}

public interface IJobRunLogger { Task<int> RunAsync(string jobName, Func<CancellationToken, Task<int>> work, CancellationToken ct); }   // work returns items processed
