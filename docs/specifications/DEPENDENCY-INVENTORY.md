# Dependency Inventory

**Project:** NinjaSync  
**Milestone:** M0 — Proof of Concept

## Principle

Every external package must have a concrete, justified use in M0. No package is added "just in case." Avalonia and GitHub implementation details are confined to `NinjaSync.Desktop` and `NinjaSync.Infrastructure` respectively (ADR-0006).

## Dependency placement rules

- **Dependency Injection** (`Microsoft.Extensions.DependencyInjection`) is concentrated in `NinjaSync.Desktop` as the composition root. `NinjaSync.Core` does not depend on DI abstractions.
- **Logging** (`Microsoft.Extensions.Logging`) is included only in projects that effectively use its contracts (`NinjaSync.Desktop`, `NinjaSync.Infrastructure`). No unnecessary or duplicated logging dependencies.
- **Avalonia.ReactiveUI is NOT included.** MVVM does not require ReactiveUI; Avalonia's native data binding is sufficient for M0. This dependency is not added without a concrete justification.

## Approved / candidate packages

| Package | Project | Purpose | Status | Justification |
|---------|---------|---------|--------|---------------|
| Avalonia | Desktop | UI framework | Required by spec (§6) | First-class graphical UI from M0 |
| Avalonia.Desktop | Desktop | Linux desktop backend | Required by spec (§6) | Runs Avalonia on Zorin/Linux |
| Microsoft.Extensions.DependencyInjection | Desktop | DI container (composition root) | Required by spec (§6) | DI per spec (§6), Desktop only |
| Microsoft.Extensions.Logging | Desktop, Infrastructure | Structured logging | Required by spec (§7) | Logging per spec (§7), only where contracts used |
| System.Text.Json | All | JSON serialization | Included in .NET 10 BCL | Local + shared JSON persistence (§4.6) |
| (Secret Service client) | Infrastructure | Linux Secret Service access | Candidate: `Ace4896.DBus.Services.Secrets` | Credential storage per ADR-0002 — D-Bus Secret Service bindings, AOT-friendly; investigate maintained C# library first; else P/Invoke libsecret; never `secret-tool` |

## Not used / explicitly avoided

- **No database package** (SQLite, PostgreSQL, MySQL, Entity Framework) — §4.6 prohibits databases for M0.
- **No `secret-tool` runtime dependency** — per architect instruction (ADR-0002).
- **No Avalonia.ReactiveUI** — MVVM via Avalonia native binding; no concrete need justifies this package.
- **No torrent / Nextcloud / WebDAV provider** — deferred to future milestones.
- **No KDE/Qt dependencies** — §6 avoids them.
- **No C, C++, or Rust dependencies in the core** — per engineering rules.

## Pending decision

A maintained native C# Linux Secret Service library has not been finally confirmed. `Ace4896.DBus.Services.Secrets` is a candidate (D-Bus Secret Service bindings, AOT-friendly, targets .NET 6.0+). The selection will be confirmed during M0.2/M0.4. If none is suitable, direct libsecret P/Invoke (with `libsecret-1` runtime dependency documented) is the fallback, never silent plaintext fallback.

## Local file security (non-package)

- `~/.config/ninjasync/` directory and files are created with owner-only permissions (`0700` directories, `0600` files).
- No tokens or credentials stored in JSON files under `~/.config/ninjasync/`.

## Target framework

- .NET 10 (LTS) for all projects.
