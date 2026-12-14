# Avalonia UI Structure and Navigation Plan

**Project:** NinjaSync  
**Milestone:** M0 — Proof of Concept

## Navigation shell (§5)

The POC prioritizes three core experiences: authentication, machine management, and category selection. Navigation is streamlined to four main sections:

```
NinjaSync
│
├── Dashboard                     — auth status, current machine, shared profile status,
│                                   machine summary, category selection summary
├── My Profile                    — category selection hub
│   ├── Appearance                — themes, icons, cursors, fonts, wallpaper
│   ├── Desktop                   — GNOME settings, extensions, shortcuts, preferences
│   ├── Terminal                  — fish, configuration, functions, plugins, themes
│   ├── Development               — .NET SDKs, global tools, Node.js, NVM, Git
│   ├── Editors                   — Vim, Neovim, and respective configurations
│   ├── Applications              — APT and Flatpak
│   └── Others                    — extensible category for future configurables
├── My Machines                   — registered machine list + removal + current machine
└── Settings                      — GitHub Account, Profile & Gist, Application Settings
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
| Dashboard | Auth status (signed in/out), current machine, shared profile status, machine summary, category summary | loading, error, empty, success |
| My Profile (hub) | List of categories with selection counts | empty, success |
| Appearance | Toggle selection (themes, icons, cursors, fonts, wallpaper); persist selection | success |
| Desktop | Toggle selection (GNOME settings, extensions, shortcuts, prefs); persist selection | success |
| Terminal | Toggle selection (fish, config, functions, plugins, themes); persist selection | success |
| Development | Toggle selection (.NET SDKs, global tools, Node.js, NVM, Git); persist selection | success |
| Editors | Toggle selection (Vim, Neovim, configs); persist selection | success |
| Applications | Toggle selection (APT, Flatpak); persist selection | success |
| Others | Toggle selection (extensible); persist selection | success |
| My Machines | List machines; identify current; editable display name; remove with confirmation; refresh | loading, empty, error, success |
| Synchronization | Conceptual preview of profile and selections; explicit approve before publishing to Gist; display conflicts and errors | empty, error, success |
| History | Identified as future functionality; no fictitious data | empty/future |
| Settings — GitHub Account | Sign in / sign out; show username+avatar | loading, error, success |
| Settings — Profile & Gist | Gist provider info; unlisted-not-private notice | success |
| Settings — Application Settings | Machine display name edit | success |

## Project file layout (M0)

```
src/NinjaSync.Desktop/
├── App.axaml / App.axaml.cs
├── MainWindow.axaml / MainWindow.axaml.cs   — navigation shell
├── Views/
│   ├── Shell.axaml                          — navigation rail + content frame
│   ├── DashboardView.axaml
│   ├── ProfileHubView.axaml
│   ├── CategorySelectionView.axaml          — reused by all category screens
│   ├── MachinesView.axaml
│   ├── SynchronizationView.axaml
│   └── Settings/
│       ├── GitHubAccountView.axaml
│       ├── ProfileGistView.axaml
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

- First launch: Dashboard shows "Sign in with GitHub" → welcome/auth screen (Device Flow) → after auth, Dashboard shows signed-in state; machine ID generated (M0.2).
- After auth: user visits My Profile to select categories (stored locally and to Gist), My Machines to register/list/remove, Settings to manage account.
- Navigation is bi-directional via the shell rail; each section remembers its last state within the session.

## What is NOT in M0 UI (future work)

- Individual resource/subcategory selection within categories (future: "future expansion into individual resources").
- Actual resource synchronization/apply of system resources (M0 only persists selection configuration).
- Sync history with real entries (History screen is identified as future functionality).
- Client-side encryption UI (future improvement, ADR-0004).
- Torrent/Nextcloud/WebDAV provider selection.
