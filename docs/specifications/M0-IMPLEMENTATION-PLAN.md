# M0 Implementation Plan

**Project:** NinjaSync  
**Milestone:** M0 — Proof of Concept (POC)  
**Branch:** `feature/step2-adrs-and-plan` (targets `develop`)  
**Status:** Proposed — awaiting architectural review (revision 3)

## 1. POC objective

The first POC demonstrates three core capabilities:

1. **Autenticação com GitHub** — Device Flow, real authentication, Secret Service token storage, logout.
2. **Cadastro, identificação e listagem das máquinas** — persistent GUID machine ID, registration in shared profile, listing, current machine identification, editable display name, removal with confirmation.
3. **Seleção e persistência dos configuráveis** — category selection UI, local and shared (Gist) persistence, recovery on a second machine.

The POC does **not** deliver the full Linux configuration synchronization mechanism. It proves that a shared profile can be created, machines associated to it, and configuration categories visually selected.

## 2. Milestones and dependencies (incremental)

| Milestone | Goal | Depends on | Exit criteria |
|-----------|------|------------|---------------|
| **M0.1** Desktop foundation and architecture | .NET 10 solution builds; four-project structure; DI in Desktop; Avalonia shell | None (done: commit `78a7e6e`) | `dotnet build -c Release` exit 0; `dotnet test` exit 0 |
| **M0.2** Persistent machine identity | `machine-id` GUID generation, atomic write, corruption handling, permission error handling | M0.1 | Machine ID persists across runs; corruption detected and reported; atomic write verified |
| **M0.3** Secure credential storage | `ICredentialStore` interface in Core; Secret Service implementation in Infrastructure; no plaintext fallback | M0.1 | Interface compiles; implementation builds; tokens never in JSON |
| **M0.4** GitHub authentication (Device Flow) | OAuth App configured; welcome screen; device code/polling; token stored in Secret Service; username+avatar displayed; logout | M0.3, M0.1 | Auth flow completes end-to-end; token never on disk in plaintext |
| **M0.5** Gist creation and discovery | Gist create/read; discovery via description field; association on second machine; schema validation | M0.4, M0.2 | Gist round-trips; discovery works on second machine; invalid/duplicate Gists handled |
| **M0.6** Machine registration, listing, removal | Register machine in `machines.json`; list machines; identify current; remove with confirmation; remote registry updated | M0.5, M0.2 | Machine add/remove reflected in shared Gist; current machine identified |
| **M0.7** Selection and persistence of configurables | Category selection UI (Appearance, Desktop, Terminal, Development, Editors, Applications, Others); persist locally and to `profile.json`; recovery on second machine | M0.6, M0.3 | Selections toggle, save locally and to Gist; recoverable on second machine |
| **M0.8** Final integration, tests, POC validation | End-to-end two-machine demo; unit tests; build/run on Zorin 18.2; POC completion report | All above | `dotnet test` green; two-machine scenario demonstrated |

## 3. Acceptance criteria (M0)

The POC is considered concluded when the following **two-machine scenario** can be demonstrated end to end:

1. Install and open NinjaSync on a first machine.
2. Authenticate with GitHub (Device Flow).
3. Create or associate a shared profile (Gist).
4. Register the first machine.
5. Select configurable categories.
6. Persist selections to the shared profile.
7. Install and open NinjaSync on a second machine.
8. Authenticate with the same GitHub account.
9. Discover and associate the same profile.
10. Register the second machine.
11. View both machines in the list.
12. Recover the categories selected on the first machine.
13. Change a selection and verify its shared persistence.

### Screen-level acceptance criteria

**Dashboard**
- Real authentication status (signed in / signed out).
- Current machine identification (display name + hostname).
- Shared profile status (Gist associated or not).
- Summary of registered machines.
- Summary of selected categories.

**My Profile**
- Listing of configurable categories: Appearance, Desktop (GNOME), Terminal (fish), Development (.NET, Node.js, NVM, Git), Editors (Vim, Neovim), Applications (APT, Flatpak), Others (extensible).
- Selection and deselection per category.
- Persistence of preferences locally and to shared Gist.
- Indication of local/remote state.

**My Machines**
- Real listing of registered machines (from `machines.json` in shared Gist).
- Identification of the current machine.
- Editable display name.
- Refresh of the list from shared Gist.
- Removal with explicit confirmation dialog; removal updates remote registry.

**Settings**
- GitHub Account: sign in / sign out; show username and avatar.
- Profile and Gist information; privacy limitations (unlisted, not private).
- Machine display name edit.

**Synchronization (conceptual preview only)**
- Conceptual preview of the profile and selections.
- Does **not** execute effective synchronization of system resources.

**History (future work)**
- If present, explicitly identified as future functionality; no fictitious data.

## 4. Functionality explicitly OUT of M0

- Automatic application of themes, icons, or cursors.
- Synchronization of files and dotfiles.
- Installation and removal of applications.
- Installation of SDKs, plugins, or tools.
- Automatic collection of system configuration.
- Application of remote configuration.
- Complete synchronization history.
- Automatic and universal conflict resolution.
- Synchronization of hardware-specific settings.
- Nextcloud, WebDAV, or Torrent providers.
- Client-side encryption (architecture may be prepared for it, but not implemented).

## 5. Test strategy

- **Unit tests** (`NinjaSync.Tests`, xUnit): Core domain logic (machine-ID validation/corruption detection, profile selection serialization, revision-precondition logic) and Infrastructure adapters with mocked `HttpClient`/`ICredentialStore` (no network, no keyring).
- **Contract tests**: verify JSON round-trips match the Gist schema (`profile.json`, `machines.json`, `metadata.json`).
- **UI smoke tests** (manual, M0.8): launch app on Zorin 18.2, complete navigation, auth, Gist create/read/update, machine add/remove, category selection.
- **No integration against live GitHub in automated tests** (avoids rate limits and credential exposure in CI); live GitHub exercised manually by the engineer.

## 6. Definition of done for M0

- `dotnet build -c Release` exit 0
- `dotnet test` exit 0, all tests pass
- Executable builds and runs on Zorin OS 18.2
- Two-machine end-to-end scenario demonstrated (items 1–13 above)
- Commit hashes and POC completion report documented
- No production code on `main`; all work on `develop`/feature branches
