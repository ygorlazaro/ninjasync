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
| Tmds.DBus.Protocol | Infrastructure | D-Bus protocol layer for Secret Service communication | Candidate (approved architecture) | Direct D-Bus transport to Secret Service daemon |
| Tmds.DBus.Generator | Infrastructure | Source generator for Secret Service D-Bus proxies | Candidate (approved architecture) | Generates C# proxies from official `org.freedesktop.Secrets.xml` |
| BouncyCastle.Cryptography | Infrastructure | Cryptographic primitives (DH, HKDF, AES) for Secret Service session encryption | Candidate (pending PO approval) | Diffie-Hellman key agreement, HKDF-SHA256 key derivation, AES-128-CBC with PKCS#7 |

## Not used / explicitly avoided

- **No database package** (SQLite, PostgreSQL, MySQL, Entity Framework) — §4.6 prohibits databases for M0.
- **No `secret-tool` runtime dependency** — per architect instruction (ADR-0002).
- **No Avalonia.ReactiveUI** — MVVM via Avalonia native binding; no concrete need justifies this package.
- **No torrent / Nextcloud / WebDAV provider** — deferred to future milestones.
- **No KDE/Qt dependencies** — §6 avoids them.
- **No C, C++, or Rust dependencies in the core** — per engineering rules.

## Pending decision

`BouncyCastle.Cryptography 2.7.0` remains a candidate dependency pending explicit Product Owner approval. It has not been installed or added to any `.csproj`. Approval is required before the package can be used for Diffie-Hellman key agreement, HKDF-SHA256 key derivation, and AES-128-CBC encryption in the Secret Service session implementation.

`Ace4896.DBus.Services.Secrets`, P/Invoke to `libsecret-1`, and `secret-tool` are explicitly avoided and are not candidate dependencies.

## Local file security (non-package)

- `~/.config/ninjasync/` directory and files are created with owner-only permissions (`0700` directories, `0600` files).
- No tokens or credentials stored in JSON files under `~/.config/ninjasync/`.

## Target framework

- .NET 10 (LTS) for all projects.
