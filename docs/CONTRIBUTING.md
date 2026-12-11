# Contributing (all agents)

1. Read Parts 1 and 2 of the plan, then your own part. Branch from the `contract freeze` commit: `a|b|c|d/<topic>`.
2. One owner per path (`.github/CODEOWNERS`). Never edit another agent's files; use the contract-change or stop-and-ask routes.
3. **No inline scripts.** The CSP is `script-src 'self'`. Put JS in your own `wwwroot/js/<feature>.js` and reference it from the `Scripts` section. Inline `style=""` attributes are tolerated but avoid them.
4. Layout sections every page may define: `Styles`, `Scripts`, `PageActions`.
5. Shared view components (call with `await Component.InvokeAsync("Name", new { ... })`):
   `VerificationBadge(level, status)`, `TrustScoreBadge(score, band)`, `Pagination(page, pageSize, totalCount, baseUrl)`, `EmptyState(icon, title, text)`, `Flash`, `NotificationBell`, `WorkspaceSwitcher`.
   Flash messages: `TempData["flash.success|error|info|warning"]`.
6. The acting user is `User.GetUserId()` (`ProofCV.Web.Extensions`). Never read an owner id from a form.
7. Inject `IClock`. Never call `DateTime.UtcNow` in services.
8. Feature branches: `Database:Strategy=EnsureCreated`, reset with `dotnet run --project src/ProofCV.Web -- --reset-db`. Never commit migrations.
9. Tests: `TestDb` (SQLite in memory), `FakeClock`, `FakeCurrentUser`, `TestServices` (real Identity + platform services), `TestWebAppFactory` (HTTP tests; sets `Database:Provider=Sqlite`). `ClientAsAsync(roles)` creates a user row and a client authenticated as it.
10. Stub controller: `Controllers/StubController.cs` serves "Coming soon" for unmerged routes at route order 1000. A real attribute route (order 0) wins automatically. A deletes it at CP5.
11. Email templates: add `Infrastructure/Email/Templates/<key>.html` (embedded automatically). Every `{{Placeholder}}` must be supplied by the caller or the renderer throws. Keys named `Link`, `VerifyUrl`, `ClaimLink` must be absolute http(s) URLs.
12. Libraries: `libman restore` fetches Bootstrap and Bootstrap Icons into `wwwroot/lib` (git-ignored).
