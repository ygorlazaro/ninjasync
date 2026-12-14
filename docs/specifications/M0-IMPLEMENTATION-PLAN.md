# M0 Implementation Plan

**Project:** NinjaSync  
**Milestone:** M0 — Foundation & Graphical Application  
**Branch:** `feature/step2-adrs-and-plan` (targets `develop`)  
**Status:** Proposed — awaiting architectural review (revision 2)

## 1. Milestones and dependencies

| Milestone | Goal | Depends on | Exit criteria |
|-----------|------|------------|---------------|
| **M0.1** Solution skeleton & build | .NET 10 solution builds; CI-style `dotnet build` + `dotnet test` green | None (done: commit `78a7e6e`) | `dotnet build -c Release` exit 0; `dotnet test` exit 0 |
| **M0.2** Core domain & contracts | Machine identity, profile/resource-selection models, `ICredentialStore`, `IGistClient`, `IGitHubClient` interfaces in Core | M0.1 | Core project compiles; interfaces documented |
| **M0.3** Avalonia foundation & navigation | Shell window, navigation rail, all §5 navigation sections present with real screens (not placeholders) | M0.1 | App launches on Zorin 18.2; navigation switches sections; all screens render with real content |
| **M0.4** Local persistence & machine identity | `machine-id` GUID generation/corruption handling; local JSON settings; machine registration record | M0.2 | Machine ID persists across runs; corruption detected and reported; atomic write verified |
| **M0.5** GitHub auth (Device Flow) | OAuth App configured; welcome screen; device code/polling; token stored in Secret Service; username+avatar displayed; token refresh flow | M0.2, M0.3 | Auth flow completes end-to-end; token never on disk in plaintext |
| **M0.6** Gist persistence & machine registry | Gist discovery/association/creation; `machines.json`/`profile.json`/`metadata.json`; machine listing and removal with confirmation | M0.4, M0.5 | Gist round-trips; machine add/remove reflected in registry; discovery works on second machine |
| **M0.7** Resource selection UI | Selection categories (Appearance, GNOME, Dev Environment, Applications); persist locally and to shared profile manifest | M0.3, M0.6 | Selections toggle and save to `profile.json` |
| **M0.8** Testing & verification | Unit tests (Core/Infrastructure), build/run on Zorin 18.2, M0 completion report | All above | `dotnet test` green; app runs unattended on Zorin 18.2 |

## 2. Acceptance criteria (from §10)

1. Complete architecture proposal (ADRs, this plan) ✔ in this step
2. Initial ADRs ✔ in this step
3. Executable Avalonia desktop application
4. Functional graphical navigation (§5 structure — all screens real, none placeholder)
5. GitHub authentication flow (Device Flow)
6. Local machine identity (random GUID, corruption handling, atomic write)
7. Gist creation and persistence (profile/machines/metadata JSON)
8. Machine registration and listing
9. Machine removal (explicit, confirmed, updates remote registry)
10. Resource selection interface (categories, toggleable)
11. Local and shared JSON persistence
12. Automated tests
13. Build and execution instructions
14. Initial README
15. M0 completion report

Items 3–15 remain implementation work (M0.3–M0.8); this step covers items 1–2 only.

## 3. What is functional in M0 vs future work

### Dashboard (functional in M0)
- Real authentication status (signed in / signed out).
- Identification of the current machine (display name + hostname).
- Shared profile status (Gist associated or not, last sync timestamp).
- Sync status when applicable (idle, syncing, error, conflict detected).

### My Profile (functional in M0)
- Categories of resources available: Appearance, GNOME, Developer Environment, Applications.
- Selection and deselection per category.
- Count of selected items per category.
- Persistence: selections saved locally and published to `profile.json` in the shared Gist (via the M0 sync flow with explicit user approval).

### My Machines (functional in M0)
- Real listing of registered machines (from `machines.json` in the shared Gist).
- Identification of the current machine.
- Refresh of the list from the shared Gist.
- Removal of a machine with explicit confirmation dialog; removal updates the remote registry (`machines.json` in the Gist).

### Synchronization (functional in M0, within M0 scope)
- Real preview of selected configuration categories.
- Identification of pending changes (local selections not yet published).
- Explicit user approval before any publication to the Gist.
- Real display of conflicts and errors (detected per ADR-0005).
- Does **not** execute effective synchronization of system resources (files, packages, settings). That is future work.

### History (M0: empty state)
- Presents an appropriate empty state when no sync operations have occurred yet.
- Does **not** invent history or present fictitious data as real.
- Real history entries are future work.

### Settings (functional in M0)
- GitHub Account: sign in / sign out; show username and avatar.
- Storage Provider: Gist information and its privacy limitations (unlisted, not private).
- Application Settings: local configuration; machine display name edit.

## 4. Test strategy

- **Unit tests** (`NinjaSync.Tests`, xUnit): Core domain logic (machine-ID validation/corruption detection, profile selection serialization, revision-precondition logic) and Infrastructure adapters with mocked `HttpClient`/`ICredentialStore` (no network, no keyring).
- **Contract tests**: verify JSON round-trips match the Gist schema (`profile.json`, `machines.json`, `metadata.json`).
- **UI smoke tests** (manual, M0.8): launch app on Zorin 18.2, complete navigation, auth, Gist create/read/update, machine add/remove.
- **No integration against live GitHub in automated tests** (avoids rate limits and credential exposure in CI); live GitHub exercised manually by the engineer.

## 5. Definition of done for M0

- `dotnet build -c Release` exit 0
- `dotnet test` exit 0, all tests pass
- Executable builds and runs on Zorin OS 18.2
- All §10 deliverables 3–15 implemented
- Commit hashes and M0 completion report documented
- No production code on `main`; all work on `develop`/feature branches
