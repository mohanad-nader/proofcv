# Security notes (Agent A)

- Passwords: 10+ characters, lockout after 5 failures for 15 minutes, confirmed email required. Cookie: HttpOnly, Secure, SameSite=Lax, 8 hours sliding.
- Account enumeration: login failure, forgot-password and resend-confirmation return the same text whether or not the account exists.
- Tokens (email confirmation and reset) are URL-safe base64 of the Identity token. Referee and email-challenge tokens use `ITokenService`: only the SHA-256 hash is stored.
- Anti-forgery on every POST (global filter). Output encoding by Razor. Emails HTML-encode all values; URL values must be absolute http(s).
- Headers: nosniff, X-Frame-Options SAMEORIGIN, Referrer-Policy strict-origin-when-cross-origin (the referee page overrides with no-referrer), Permissions-Policy, CSP without inline scripts.
- Rate limits: auth 10/5 min/IP, referee 20/10 min/IP, public 60/min/IP, verify-api 10/min/user, contact 10/hour/user.
- `X-Forwarded-For` is ignored unless `Proxy:KnownNetworks` lists the reverse proxy.
- Uploads live outside `wwwroot`, random names, path traversal refused in `LocalFileStorage`.
- Suspended accounts are signed out on their next request; security stamp changes kill cookies within a minute.
- Logs never contain tokens, passwords or recipient addresses (dispatcher logs ids only).
- Secrets via user-secrets: `Seed:AdminPassword`, `Seed:DemoPassword`, `Security:IpSalt`, `Certificates:SigningKey`, `Authentication:GitHub:*`, SMTP password.
