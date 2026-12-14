# Avalonia UI Structure and Navigation Plan

**Project:** NinjaSync  
**Milestone:** M0

## Navigation shell (§5)

```
NinjaSync
│
├── Dashboard                     — welcome, auth status, sync status, quick actions
├── My Profile                    — resource selection hub
│   ├── Appearance                — cursors, fonts, icons, themes/colors, wallpapers
│   ├── GNOME                     — GNOME settings, extensions, shortcuts, desktop prefs
│   ├── Developer Environment     — shell, plugins, vim/neovim, nvm, node, npm, .NET, git, CLI, dotfiles, Hermes
│   └── Applications              — APT user apps, Flatpak apps
├── My Machines                   — registered machine list + removal + refresh
├── Synchronization               — sync plan preview, approval, conflict display
├── History                       — sync history (empty state in M0)
└── Settings                      — GitHub Account, Storage Provider, Application Settings
```

## Visual identity & UX requirements (per §5, §7)

- Clean, modern, intuitive; suitable for everyday use on Zorin OS / GNOME.
- Native-feeling Linux desktop integration (Avalonia on Linux), no KDE/Qt.
- **User feedback states required on every screen:** loading, error, empty, success. No screen may be a blank placeholder or a decorative-only screen.
- No arbitrary shell command execution from remote configuration (§7).
- Explicit permission before any system modification (§7) — for M0 this means confirmation dialogs for machine removal and any write to shared state.
- Application does not require elevated privileges to start or operate (§7).
- Before publishing any information to the Gist, the UI must inform the user of the Gist's privacy limitations (secret/unlisted = anyone with the URL can access).

## Screens and their M0 responsibilities

| Screen | M0 responsibility | State handling |
|--------|-------------------|----------------|
| Dashboard | Auth status (signed in/out), last sync, machine count, shared profile status, "Sign in with GitHub" / "Continue" | loading, error, empty, success |
| My Profile (hub) | Category list with selection counts | empty, success |
| Appearance | Toggle per category (cursors, fonts, icons, themes, wallpapers); persist selection | success |
| GNOME | Toggle per category (settings, extensions, shortcuts, prefs); persist selection | success |
| Developer Environment | Toggle per category (shell, vim, nvm, node, npm, dotnet, git, CLI, dotfiles, Hermes); persist selection | success |
| Applications | Toggle per category (APT, Flatpak); persist selection | success |
| My Machines | List machines; identify current; remove with confirmation; refresh | loading, empty, error, success |
| Synchronization | Sync plan preview of selected categories; identify pending changes; explicit approve before publishing to Gist; display conflicts and errors | empty, error, success |
| History | Empty state when no sync operations have occurred | empty |
| Settings — GitHub Account | Sign in / sign out; show username+avatar | loading, error, success |
| Settings — Storage Provider | Gist provider info; unlisted-not-private notice | success |
| Settings — Application Settings | App version, machine display name edit | success |

## Project file layout (M0)

```
src/NinjaSync.Desktop/
├── App.axaml / App.axaml.cs
├── MainWindow.axaml / MainWindow.axaml.cs   — navigation shell
├── Views/
│   ├── Shell.axaml                          — navigation rail + content frame
│   ├── DashboardView.axaml
│   ├── ProfileHubView.axaml
│   ├── CategorySelectionView.axaml          — reused by Appearance/GNOME/DevEnv/Applications
│   ├── MachinesView.axaml
│   ├── SynchronizationView.axaml
│   ├── HistoryView.axaml
│   └── Settings/
│       ├── GitHubAccountView.axaml
│       ├── StorageProviderView.axaml
│       └── ApplicationSettingsView.axaml
├── ViewModels/
│   ├── ShellViewModel.cs
│   ├── DashboardViewModel.cs
│   ├── ProfileHubViewModel.cs
│   ├── CategorySelectionViewModel.cs
│   ├── MachinesViewModel.cs
│   ├── SynchronizationViewModel.cs
│   └── SettingsViewModel.cs
├── Controls/                                — shared: loading spinner, error banner, empty state, confirm dialog
└── Assets/                                  — app icon, placeholder graphics
```

## Navigation flow

- First launch: Dashboard shows "Sign in with GitHub" → welcome/auth screen (Device Flow) → after auth, Dashboard shows signed-in state; machine ID generated (M0.4).
- After auth: user can visit My Profile to select categories (stored locally and to Gist), My Machines to register/list/remove, Settings to manage account.
- Navigation is bi-directional via the shell rail; each section remembers its last state within the session.

## What is NOT in M0 UI (future work)

- Individual resource/subcategory selection within categories (future: "future expansion into individual resources" per §4.2).
- Actual resource synchronization/apply of system resources (M0 only persists selection configuration; §4.2).
- Sync history with real entries (History screen shows empty state in M0; real entries are future work).
- Client-side encryption UI (future improvement, ADR-0004).
- Torrent/Nextcloud/WebDAV provider selection (§9).
