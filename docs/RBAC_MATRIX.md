# RBAC matrix

| Area / route | Anonymous | Candidate | Recruiter | Issuer (approved) | Admin |
|---|---|---|---|---|---|
| `/`, `/how-verification-works`, `/privacy`, `/terms`, `/p/{slug}`, `/verify/{id}`, `/r/{token}` | yes | yes | yes | yes | yes |
| `/account/register`, `login`, `forgot-password`, `reset-password`, `confirm-email` | yes | redirect | redirect | redirect | redirect |
| `/account/settings`, `/notifications`, `/workspace` | no | yes | yes | yes | yes |
| `/candidate/**` | no | yes | no | no | no (decision 16) |
| `/recruiter/**` | no | no | yes | no | no |
| `/issuer/apply` | no | yes | yes | yes | yes |
| `/issuer/**` (others) | no | no | no | yes | no |
| `/admin/**` | no | no | no | no | yes |
| `/evidence/{id}` | no | owner only | no | no | yes |

Roles are never self-selected beyond Candidate and Recruiter at registration. Issuer is granted on organization approval. Admin is seeded or granted by another admin.
