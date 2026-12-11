# GitHub OAuth app setup (Agent C)

GitHub is used only to prove that a candidate controls a GitHub account. It is never used to sign in. Scope is `read:user`. The access token is not saved.

1. GitHub: Settings > Developer settings > OAuth Apps > New OAuth App.
2. Homepage URL: your `App:PublicBaseUrl` (for example `https://localhost:7001`).
3. Authorization callback URL: `{App:PublicBaseUrl}/signin-github`.
4. Copy the Client ID and generate a Client secret.
5. Store them as user secrets, never in git:
   `dotnet user-secrets set "Authentication:GitHub:ClientId" "<id>"`
   `dotnet user-secrets set "Authentication:GitHub:ClientSecret" "<secret>"`
6. Optional, for higher public API limits: `dotnet user-secrets set "GitHub:ApiToken" "<fine-grained token with no scopes>"`.
7. Also set `Certificates:SigningKey` (long random string) the same way.
8. Restart. `/candidate/connections` shows "Connect GitHub". If the keys are empty the page says "GitHub linking is not configured" and the GitHub scheme is not registered at all.

Check: link an account, then search the database and log files for the access token. Nothing should be found.
