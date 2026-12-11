namespace ProofCV.Domain.Enums;

// ======[ Identity / platform ]=========
public enum AccountStatus { Active = 0, Suspended = 1, Deactivated = 2 }

public enum NotificationType
{
    Generic = 0, VerificationResult = 1, RefereeResponse = 2, CertificateIssued = 3, CertificateRevoked = 4,
    IssuerDecision = 5, ContactRequestReceived = 6, ContactRequestAnswered = 7, DisputeUpdate = 8,
    ExternalSyncChange = 9, ClaimExpiring = 10, SystemMessage = 11
    // stretch: ApplicationStatus = 20, InterviewScheduled = 21, NewMessage = 22
}

public enum EmailStatus { Pending = 0, Sent = 1, Failed = 2 }
public enum DisputeType { ClaimChallenge = 0, ProfileReport = 1, IssuerReport = 2, CertificateReport = 3 }
public enum DisputeStatus { Open = 0, UnderReview = 1, Upheld = 2, Dismissed = 3 }

// ======[ Claims / verification ]=========
[Flags]
public enum VerificationMethod
{
    None = 0, SelfClaimed = 1, LinkCheck = 2, Email = 4, Referee = 8,
    ExternalApi = 16, IssuerRecord = 32, AdminDecision = 64
}

public enum VerificationLevel          // numeric order = display rank, NOT score weight
{
    SelfClaimed = 0, LinkChecked = 1, EmailVerified = 2, RefereeConfirmed = 3,
    AccountApiVerified = 4, IssuerVerified = 5
}

public enum ClaimStatus { SelfClaimed = 0, Pending = 1, Verified = 2, Failed = 3, Expired = 4, Revoked = 5 }
public enum AttemptOutcome { Pending = 0, Succeeded = 1, Failed = 2, Rejected = 3, Declined = 4, Expired = 5, Revoked = 6, Error = 7 }
public enum EvidenceKind { File = 0, Url = 1, ExternalResource = 2, CredentialRecord = 3 }
public enum RefereeResponse { Pending = 0, Confirmed = 1, Rejected = 2, Declined = 3, Expired = 4, Cancelled = 5 }
public enum EmailDomainKind { Academic = 0, Employer = 1 }

// ======[ Issuers / integrations ]=========
public enum IssuerStatus { Pending = 0, Approved = 1, Rejected = 2, Suspended = 3 }
public enum ExternalProvider { GitHub = 1, Codeforces = 2 }
public enum LinkStatus { PendingChallenge = 0, Linked = 1, Error = 2 }

// ======[ Recruiting ]=========
public enum ContactRequestStatus { Pending = 0, Accepted = 1, Rejected = 2, Withdrawn = 3, Expired = 4 }
