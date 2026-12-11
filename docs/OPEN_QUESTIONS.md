# Open questions and plan deviations

Format and protocol: Part 8.8. Append one block per question at the end.

## OQ-A-1  Domain and Application project dependencies
Task: A-0.1   Files: `ProofCV.Domain.csproj`, `ProofCV.Application.csproj`
Question: `ApplicationUser : IdentityUser<Guid>` lives in Domain, but 2.2 says Domain has no package references.
Spec text that conflicts: 2.2 "Domain: entities, enums, constants. No package references." vs 8.1 `ApplicationUser : IdentityUser<Guid>`.
Default I will use meanwhile: Domain and Application take a `FrameworkReference` to `Microsoft.AspNetCore.App` (no NuGet package). Application also references the `Microsoft.EntityFrameworkCore` package for `IAppDbContext`.

## OQ-A-2  Delete-behaviour loop order in AppDbContext
Task: A-0.4   Files: `AppDbContext.cs`
Question: 8.2 runs the "Restrict by default" loop before `ApplyConfigurationsFromAssembly`, so relationships created in configurations would keep EF's default cascade.
Default I will use meanwhile: the loop runs after the configurations and skips any FK whose delete behaviour was set explicitly (Cascade for `ClaimSkill`, `Notification`, `OrganizationDomain`; NoAction for the self-reference). Result is what 2.6 describes.

## OQ-A-3  IssuerReport has no organization id
Task: A-6   Files: `DisputeService.cs`, `DisputeResolutionService.cs`
Question: `RaiseDisputeRequest` and `Dispute` carry no `OrganizationId`, but upholding an `IssuerReport` must call `IIssuerService.SuspendAsync(adminId, organizationId, note)`.
Default I will use meanwhile: an `IssuerReport` is raised with `CertificateId` set; the organization is read from that certificate.

## OQ-A-4  Test database for WebApplicationFactory
Task: A-0.8   Files: `PlatformModule.cs`, `TestWebAppFactory.cs`
Question: EF Core 9+ stores `AddDbContext` option callbacks as separate services, so swapping providers by removing `DbContextOptions<T>` is fragile.
Default I will use meanwhile: new config key `Database:Provider` (`SqlServer` default, `Sqlite` for tests). Other agents do not need to touch it.

## OQ-A-5  Area `_ViewStart` and `_ViewImports`
Task: A-0.6   Files: `Areas/*/Views/_ViewStart.cshtml`, `_ViewImports.cshtml`
Question: CODEOWNERS gives no owner to the per-area view start and imports files.
Default I will use meanwhile: Agent A owns them (rule of thumb in 2.9). Area pages use `_DashboardLayout` automatically.

## OQ-A-6  ForwardedHeaders API on .NET 10
Task: A-3   Files: `PlatformModule.cs`
Question: .NET 10 renames `KnownNetworks` to `KnownIPNetworks` (`System.Net.IPNetwork`). The code uses the new names.
Default I will use meanwhile: if the SDK used is older, rename back to `KnownNetworks` / `Microsoft.AspNetCore.HttpOverrides.IPNetwork`.

## OQ-B-1  Evidence download by a non-owner: 403 or 404?
Task: B-7   Files: `EvidenceDownloadController.cs`
Question: 4.7 and the acceptance card say a non-owner gets 404, the test list in 4.12 says 403.
Default I will use meanwhile: 404 (indistinguishable from a missing file; leaks nothing). The reflection test only asserts "not served".

## OQ-B-2  IpAddressGuard location
Task: B-4   Files: `Application/Verification/IpAddressGuard.cs`
Question: 4.1 puts `IpAddressGuard` in Infrastructure, but `LinkCheckStrategy` (Application) must also reject literal private IPs before any request, and Application cannot reference Infrastructure.
Default I will use meanwhile: the class lives in Application; `SafeHttpClientFactory` (Infrastructure) calls it from the connect callback. Same code as 8.4.

## OQ-B-3  Extra concrete registrations
Task: B-0   Files: `ClaimsModule.cs`
Question: 4.3 lists `IRefereeService, RefereeService` only, but `RefereeService.ResendAsync` is not on the frozen interface and `RefereeStrategy` is reused for the invitation mail.
Default I will use meanwhile: `RefereeService`, `RefereeStrategy` and `EvidenceService` are also registered as themselves, interface registrations resolve to the same instances. `IEvidenceService` is a B-internal interface for tests.

## OQ-B-4  Antiforgery header for the reorder request
Task: B-5   Files: `ClaimsModule.cs`, `claims.js`
Question: the drag-to-reorder call posts JSON, so the antiforgery token travels in a header.
Default I will use meanwhile: `ClaimsModule` sets `AddAntiforgery(o => o.HeaderName = "RequestVerificationToken")`; no other agent is affected.

## OQ-B-5  Candidate area view imports
Task: B-5   Files: `Areas/Candidate/Views/_ViewImports.cshtml` (owner A)
Question: B's views need `ProofCV.Application.Claims` and `ProofCV.Web.Areas.Candidate.Models` namespaces.
Default I will use meanwhile: two `@using` lines appended to that file (A to accept in the merge).

## OQ-B-6  Sections B does not deliver yet
Task: B-3   Files: none
Question: the `ExternalApi` and `IssuerRecord` strategies belong to C. B ships the orchestrator, recorder and the other three strategies.
Default I will use meanwhile: starting those methods returns `unsupported` until C registers its strategies in `IssuerModule`.

## OQ-C-1  Name clash CodeforcesChallenge
Task: C-6   Files: Application/Integrations/CodeforcesChallenge.cs, Abstractions/Issuers.cs
Question: The contract record `CodeforcesChallenge` and the 8.4 static class share a name.
Spec text that conflicts: 2.7 (record) and 8.4 (static class "Codeforces challenge check").
Default I will use meanwhile: static class stays in ProofCV.Application.Integrations; the record is referenced through an alias.

## OQ-C-2  GitHub scheme registration
Task: C-7   Files: Composition/IssuerModule.cs
Question: 5.3 registers AddGitHub unconditionally, but empty ClientId makes the OAuth handler throw on the first request.
Spec text that conflicts: 5.3 "If the GitHub keys are empty, the Connections page shows not configured instead of failing."
Default I will use meanwhile: register the GitHub scheme only when both keys are set.

## OQ-C-3  Admin approve note
Task: C-1   Files: Admin/Controllers/IssuersController.cs
Question: 8.6 lists an optional Note for Approve but IIssuerService.ApproveAsync has no note parameter.
Default I will use meanwhile: the note is accepted and ignored on approve.
