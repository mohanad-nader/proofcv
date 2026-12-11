# ProofCV UI redesign — actions, open questions, and decisions

## Scope and safety boundary

This update is presentation-only. It changes the shared dashboard shell, shared theme/motion styling, the shell's client-side theme interaction, and the candidate dashboard view. It does not intentionally change controllers, services, domain models, persistence, database schema, authentication, authorization, routes, request handlers, API contracts, or business rules.

### Files changed

- `src/ProofCV.Web/Views/Shared/_DashboardLayout.cshtml`
  - Reorganized the dashboard shell into a persistent left navigation rail, compact sticky top bar, page content region, and restrained footer.
  - Kept the existing role-specific sidebar partials, notification component, workspace switcher, flash component, page action section, and logout POST endpoint.
- `src/ProofCV.Web/wwwroot/css/site.css`
  - Replaced the previous basic palette with shared light/dark design tokens, refined surfaces, typography, navigation, cards, forms, tables, badges, responsive behavior, and reduced-motion support.
  - Added page entrance, card hover, list-row, trust-ring, and in-view reveal motion.
- `src/ProofCV.Web/wwwroot/js/site.js`
  - Preserved the existing `pcv-theme` local-storage key and notification fetch/render behavior.
  - Added an animated light/dark theme transition centered on the theme button when the browser supports View Transitions; includes a smooth fallback and respects reduced-motion preferences.
  - Added accessible `aria-label`, `aria-pressed`, and title updates for the theme control.
- `src/ProofCV.Web/Areas/Candidate/Views/Home/Index.cshtml`
  - Reworked the candidate dashboard layout while retaining its existing `DashboardVm` data, route destinations, status labels, score component, and verification badge component.

> No non-UI source files were intentionally edited. The ZIP contains the original project tree plus this documentation file.

## Decisions taken

1. **No emoji UI.** Existing Bootstrap Icons are used for interface iconography; no emoji-based decoration was introduced.
2. **No invented dashboard data.** Counts, trust score, score band, disclaimer, attention items, notifications, public-profile state, and headline completion all come from the existing view model.
3. **Trust score stays explanatory.** The score is displayed with its existing disclaimer and a route to the score breakdown; the UI does not present it as a measure of candidate quality.
4. **Verification meaning remains intact.** Existing verification labels and badge component output are preserved. Status colors are paired with text labels.
5. **Navigation remains role-aware.** Candidate, issuer, recruiter, and admin sidebars are still rendered through their existing partials.
6. **Theme preference persists.** Light/dark selection is saved under the existing `pcv-theme` local-storage key. If there is no saved choice, the system color preference is used.
7. **Telegram-like theme transition.** Theme changes expand from the theme control using the browser View Transition API where supported; otherwise the interface uses a short coordinated color transition. The control itself has a sliding thumb and sun/moon glyphs.
8. **Motion has a purpose.** Page entrance, hover lift, active navigation, score ring, and reveal transitions provide feedback without continuous decorative movement.
9. **Accessibility takes precedence.** Theme control state is exposed to assistive technology, keyboard focus remains visible, and reduced-motion preferences disable/shorten animations.
10. **No backend behavior was redesigned.** Existing actions and links remain connected to their original routes.

## Actions implemented

- [x] Apply a consistent ProofCV visual system to the authenticated dashboard shell.
- [x] Add a persistent dark navigation rail and compact top bar.
- [x] Add a light/dark switch with animated in/out transition and saved preference.
- [x] Restyle shared Bootstrap cards, forms, tables, badges, and notification surfaces.
- [x] Add responsive sidebar behavior for narrower screens.
- [x] Add restrained page, hover, reveal, and trust-ring animations.
- [x] Redesign candidate dashboard using only existing model values and existing destinations.
- [x] Preserve notification loading behavior and workspace/role navigation.
- [x] Add this handoff document.

## Decisions on the previously open items (final, nothing left for the product owner)

| Area | Decision |
|---|---|
| Workspace switcher | Label stays "Workspace"; it lists the signed-in account's available workspaces (role areas) from `WorkspaceEntry`. |
| Needs attention | Shows exactly what `ClaimQueries.NeedsAttentionAsync` returns, in that order. No extra UI rule. |
| Latest notifications | Dashboard list is read-only. Opening and marking read happens in the bell dropdown and `/notifications`. |
| Manage profile | Opens `/candidate/profile`; the headline hint shown is the only completeness prompt (no invented checklist). |
| Trust score | Shows the badge (score and band once) plus the disclaimer; the factor breakdown lives on `/candidate/trust-score`. |
| Add a claim | Direct link to `/candidate/claims/create`; the type is chosen on that page. |
| Theme | Browser-local (`pcv-theme`), follows the OS until the user picks, syncs across open tabs. Not account-synced. |

## Fixes made in the final pass

- Public shell: "How verification works" was white on a light bar; theme toggle now uses the same sliding switch as the dashboard; Register/Sign in use themed buttons.
- `lvl-*` classes were both badge fills and text colours, producing unreadable level lines on the public profile and recruiter search. Fills are now scoped to `.pcv-badge`; text colours are theme variables. Dark-mode badges use dark text for contrast.
- Dashboard showed the score band twice, the second time always green. Removed the duplicate.
- Dark-mode outline buttons had low contrast; fixed.
- `site.js`: theme now follows OS changes until a choice is saved and syncs between tabs.
- Added `Properties/launchSettings.json` (https://localhost:7001, matching `App:PublicBaseUrl` and the GitHub callback).
- Bundled Bootstrap 5.3.3, Bootstrap Icons 1.11.3 and the Noto Sans / Noto Sans Arabic fonts (SIL OFL) so PDFs render Arabic.
- Removed the temporary stubs (see CONTRACT_CHANGELOG).

## Verification record

- Domain project: `dotnet build -warnaserror` passes (.NET SDK 10.0.115).
- JavaScript: all four files pass `node --check`; the real `site.js` was run in headless Chromium against the real layouts and CSS (theme toggle, persistence, ARIA state, no console errors), light and dark. Screenshots: `docs/screenshots/`. These are static renders of the real markup with sample data, not the running ASP.NET app.
- All internal links in views and JS were matched against the controller route table.
- NOT run: `dotnet build` for Application/Infrastructure/Web and `dotnet test`. The authoring sandbox cannot reach NuGet, so EF Core, QuestPDF and the other packages could not be restored. Run `dotnet build -warnaserror` and `dotnet test` once on a machine with internet (see `docs/SETUP.md`); earlier agent reports also note that code was never compiled.
