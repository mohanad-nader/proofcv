# Architecture

Layers: `Domain` (entities, enums, constants, labels) <- `Application` (contracts in `Abstractions`, business services) <- `Infrastructure` (EF, Identity, email, files, QR, jobs, stubs) <- `Web` (MVC host, areas, composition).

Composition: `Program.cs` calls `AddClaimsModule` (B), `AddIssuerModule` (C), `AddPublicModule` (D), `AddPlatformCore` (A), `AddMissingModuleStubs` (A, `TryAdd*`, removed at CP5).

Platform pieces owned by A:
- **Audit**: `IAuditLogger` writes `AuditLogEntry` (no FKs), never throws.
- **Notifications and email**: `INotificationService` inserts a row and optionally queues an `EmailOutbox` row; `EmailDispatcher` (run by `EmailDispatchJob`) locks, renders, sends, retries at 1, 5, 30, 120 minutes and marks `Failed` after 5 attempts.
- **Jobs**: `TimedJob` base class runs every tick inside `IJobRunLogger`.
- **Security**: global anti-forgery, security headers + CSP middleware, rate limit policies, `SuspendedUserMiddleware`, hashed tokens.
- **Disputes**: `DisputeService` raises, `DisputeResolutionService` applies outcomes through B, C and D contracts.
