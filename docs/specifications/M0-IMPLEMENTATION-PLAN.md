# M0 Implementation Plan

**Project:** NinjaSync  
**Milestone:** M0 — Foundation & Graphical Application  
**Branch:** `feature/step2-adrs-and-plan` (targets `develop`)  
**Status:** Proposed — awaiting architectural review

## 1. Milestones and dependencies

| Milestone | Goal | Depends on | Exit criteria |
|-----------|------|------------|---------------|
| **M0.1** Solution skeleton & build | .NET 10 solution builds; CI-style `dotnet build` + `dotnet test` green | None (done: commit `78a7e6e`) | `dotnet build -c Release` exit 0; `dotnet test` exit 0 |
| **M0.2** Core domain & contracts | Machine identity, profile/resource-selection models, `ICredentialStore`, `IGistClient`, `IGitHubClient` interfaces in Core | M0.1 | Core project compiles; interfaces documented |
| **M0.3** Avalonia foundation & navigation | Shell window, navigation rail, all §5 navigation sections present with real (not placeholder) screens | M0.1 | App launches on Zorin 18.2; navigation switches sections |
| **M0.4** Local persistence & machine identity | `machine-id` GUID generation/corruption handling; local JSON settings; machine registration record | M0.2 | Machine ID persists across runs; corruption detected and reported |
| **M0.5** GitHub auth (Device Flow) | OAuth App configured; welcome screen; device code/polling; token stored in Secret Service; username+avatar displayed | M0.2, M0.3 | Auth flow completes end-to-end; token never on disk in plaintext |
| **M0.6** Gist persistence & machine registry | Gist create/read/update; `machines.json`/`profile.json`/`metadata.json`; machine listing and removal with confirmation | M0.4, M0.5 | Gist round-trips; machine add/remove reflected in registry |
| **M0.7** Resource selection UI | Selection categories (Appearance, GNOME, Dev Environment, Applications); persist locally and to shared profile manifest | M0.3, M0.6 | Selections toggle and save to `profile.json` |
| **M0.8** Testing & verification | Unit tests (Core/Infrastructure), build/run on Zorin 18.2, M0 completion report | All above | `dotnet test` green; app runs unattended on Zorin 18.2 |

## 2. Acceptance criteria (from §10)

1. Complete architecture proposal (ADRs, this plan) ✔ in this step
2. Initial ADRs ✔ in this step
3. Executable Avalonia desktop application
4. Functional graphical navigation (§5 structure)
5. GitHub authentication flow (Device Flow)
6. Local machine identity (random GUID, corruption handling)
7. Gist creation and persistence (profile/machines/metadata JSON)
8. Machine registration and listing
9. Machine removal (explicit, confirmed)
10. Resource selection interface (categories, toggleable)
11. Local and shared JSON persistence
12. Automated tests
13. Build and execution instructions
14. Initial README
15. M0 completion report

Items 3–15 remain implementation work (M0.3–M0.8); this step covers items 1–2 only.

## 3. Test strategy

- **Unit tests** (`NinjaSync.Tests`, xUnit): Core domain logic (machine-ID validation/corruption detection, profile selection serialization, revision-precondition logic) and Infrastructure adapters with mocked `HttpClient`/`ICredentialStore` (no network, no keyring).
- **Contract tests**: verify JSON round-trips match the Gist schema (`profile.json`, `machines.json`, `metadata.json`).
- **UI smoke tests** (manual, M0.8): launch app on Zorin 18.2, complete navigation, auth, Gist create/read/update, machine add/remove.
- **No integration against live GitHub in automated tests** (avoids rate limits and credential exposure in CI); live GitHub exercised manually by the engineer.

## 4. Definition of done for M0

- `dotnet build -c Release` exit 0
- `dotnet test` exit 0, all tests pass
- Executable builds and runs on Zorin OS 18.2
- All §10 deliverables 3–15 implemented
- Commit hashes and M0 completion report documented
- No production code on `main`; all work on `develop`/feature branches
