# Agent C notes

## Config keys used
Authentication:GitHub:ClientId/ClientSecret, GitHub:ApiToken, Integrations:Codeforces:MinIntervalMs (2000), ChallengeProblem (4A), ChallengeMinutes (20), RetryDelayMs (1000, optional), Certificates:SigningKey, Jobs:ExternalRefresh:IntervalHours (6), App:PublicBaseUrl.

## CODEOWNERS lines to add (A owns the file)
/docs/GITHUB_OAUTH.md /docs/AGENT_C_NOTES.md @agent-c

## Assumptions
- `User.GetUserId()` lives in `ProofCV.Web.Extensions`. The `Pagination` component was not used because its generic signature is unknown; Issuer views use a small local `_Pager`.
- Issuer area has its own `_ViewImports` and `_ViewStart`. Candidate and Admin area views set `Layout = "_DashboardLayout"` themselves and rely on A's `Areas/_ViewImports.cshtml` for tag helpers.
- `IssuerService`, `ExternalAccountService` are also registered by concrete type because the catalogue calls their extra methods (`UpdateProfileAsync`, `SetLogoAsync`, `SetPublicAsync`, `GetEditAsync`).
- Extra C classes: `IssuerAdminQueries`, `ExternalRefreshRunner` (job logic, testable), `ExternalClients.cs` (client contracts).
- Not compiled: no .NET SDK was available where this was written. Run `dotnet build -warnaserror` and the tests first.
