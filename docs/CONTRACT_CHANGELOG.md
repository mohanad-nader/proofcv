# Contract changelog

Contracts live in `src/ProofCV.Application/Abstractions`, enums in `Domain/Enums`, constants in `Domain/Constants`.
After the freeze they are additive only: add a member or interface in a PR that touches only `Abstractions/*` and this file.

## Freeze (Step A-0)

- Commit: `contract freeze` (fill in the SHA when pushing to main).
- Every service method has `CancellationToken ct = default` as its last parameter (Part 2.7 says "include it in code"). Sync members (`ITokenService`, `IQrCodeService`) have none.
- `IJobRunLogger.RunAsync` and `IModuleSeeder.SeedAsync` already carried a token and are unchanged.
- `AuditActions.PasswordChanged = "user.password.changed"` added before the freeze (used by the account settings page).
- `IAppDbContext` exposes the exact property list of Part 8.2.

## Changes after freeze

(none yet)

### Agent B (no contract change)
B added no member to `Application/Abstractions`. B-internal types live under `Application/Claims`, `Verification`, `Referee`, `TrustScore`.

### Agent C (no contract change)
C added no member to `Application/Abstractions`. Name clash `CodeforcesChallenge` is logged as OQ-C-1.

### Agent D (no contract change)
D added no member to `Application/Abstractions`.

## Merge of A + B + C + D
- Base: A skeleton + B. C and D overlaid; paths are disjoint by ownership, so only five files needed a decision.
- `Web/Composition/IssuerModule.cs` and `PublicModule.cs`: the agents' filled versions replace A's empty forms.
- `Areas/Issuer/Views/_ViewImports|_ViewStart` and `Areas/Recruiter/Views/_ViewImports|_ViewStart`: A's versions kept (superset of usings, explicit layout path); D's two extra usings appended to the Recruiter imports.
- `Areas/Candidate/Models/CandidateModels.cs` existed in both B and D with different classes. B's file is unchanged; D's classes moved to `ProfileCvModels.cs` (same namespace, no type renamed).
- `Infrastructure/Stubs`, `StubController`, `Views/Stub` and `AddMissingModuleStubs()` are removed (final integration): all 16 contracts have real registrations and every route has a real controller. `StubCoverageTests` was removed with them; `CrossModuleTests` still asserts nothing resolves to a stub.
- Not done: the `InitialCreate` migration (needs `dotnet ef`). The app uses `Database:Strategy = EnsureCreated`; the CI `schema-check` job only runs once a Migrations folder exists.
