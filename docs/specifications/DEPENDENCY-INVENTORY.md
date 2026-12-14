# Dependency Inventory

**Project:** NinjaSync  
**Milestone:** M0

## Principle

Every external package must have a concrete, justified use in M0. No package is added "just in case." Avalonia and GitHub implementation details are confined to `NinjaSync.Desktop` and `NinjaSync.Infrastructure` respectively (ADR-0006).

## Approved / candidate packages

| Package | Project | Purpose | Status | Justification |
|---------|---------|---------|--------|---------------|
| Avalonia | Desktop | UI framework | Required by spec (§6) | First-class graphical UI from M0 |
| Avalonia.Desktop | Desktop | Linux desktop backend | Required by spec (§6) | Runs Avalonia on Zorin/Linux |
| Avalonia.ReactiveUI | Desktop | MVVM binding | Recommended | MVVM per spec (§6) |
| Microsoft.Extensions.DependencyInjection | All | DI container | Required by spec (§6) | DI per spec (§6) |
| Microsoft.Extensions.Logging | All | Structured logging | Required by spec (§7) | Structured logging per spec (§7) |
| System.Text.Json | All | JSON serialization | Included in .NET 10 BCL | Local + shared JSON persistence (§4.6) |
| (Secret Service client) | Infrastructure | Linux Secret Service access | To be selected | Credential storage per ADR-0002 — investigate maintained C# library first; else P/Invoke libsecret; never `secret-tool` |

## Not used / explicitly avoided

- **No database package** (SQLite, PostgreSQL, MySQL, Entity Framework) — §4.6 prohibits databases for M0.
- **No `secret-tool` runtime dependency** — per architect instruction (ADR-0002).
- **No torrent / Nextcloud / WebDAV provider** — §9 defers these to future milestones.
- **No KDE/Qt dependencies** — §6 avoids them.

## Pending decision

A maintained native C# Linux Secret Service library has not yet been confirmed. The search surface will be re-checked during M0.2/M0.4; if none is suitable, direct libsecret P/Invoke (with `libsecret-1` runtime dependency documented) is the fallback, never silent plaintext fallback.
