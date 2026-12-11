# ERD (Mermaid)

```mermaid
erDiagram
  ApplicationUser ||--o{ Claim : owns
  ApplicationUser ||--o| Profile : has
  ApplicationUser ||--o| RecruiterProfile : has
  ApplicationUser ||--o{ Notification : receives
  ApplicationUser ||--o{ ExternalAccountLink : links
  ApplicationUser ||--o{ ContactRequest : "sends/receives"
  ApplicationUser ||--o{ SavedCandidate : shortlists
  ApplicationUser ||--o| TrustScoreSnapshot : scored
  ClaimType ||--o{ Claim : types
  Claim ||--o{ ClaimSkill : tags
  Claim ||--o{ Evidence : supports
  Claim ||--o{ VerificationAttempt : history
  VerificationAttempt ||--o| VerificationAttempt : supersedes
  VerificationAttempt ||--o| EmailChallenge : opens
  VerificationAttempt ||--o| RefereeRequest : opens
  Organization ||--o{ OrganizationDomain : declares
  Organization ||--o{ OrganizationMember : has
  Organization ||--o{ CertificateTemplate : defines
  Organization ||--o{ Certificate : issues
  Certificate ||--o{ Claim : "referenced by"
  Dispute }o--o| Claim : about
  Dispute }o--o| Certificate : about
  Dispute }o--o| ApplicationUser : about
```

Unlisted standalone tables: AuditLogEntry (no FKs), EmailOutbox, PlatformSetting, JobRunLog, ScoreWeight, KnownCertificateProvider, TrustedEmailDomain.
