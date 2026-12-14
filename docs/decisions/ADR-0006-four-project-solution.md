# ADR-0006: Four-project .NET 10 solution structure for POC

**Status:** Approved (preserved from previous revision)  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14  
**Revision:** 3

## Context

The POC scope requires a minimal, cohesive solution. The original proposal of seven projects (Domain, Application, Infrastructure with subfolders, Desktop, CLI, plus three test projects) would be premature modularization for a proof of concept.

## Decision

Keep the current four-project solution for the POC:

- `NinjaSync.Core` — domain models, application use-case contracts (interfaces), and shared kernel. **No dependency on Avalonia, GitHub, or DI containers.** No `Microsoft.Extensions.DependencyInjection` reference.
- `NinjaSync.Infrastructure` — implementations: GitHub OAuth client, GitHub REST client, Gist client, Secret Service credential store, JSON persistence, logging. Depends on Core only.
- `NinjaSync.Desktop` — Avalonia UI, views, view models, navigation shell. **Composition root: Dependency Injection is concentrated here.** Depends on Core and Infrastructure.
- `NinjaSync.Tests` — xUnit tests for Core and Infrastructure. Depends on Core and Infrastructure.

Dependency rule: `Core ← Infrastructure ← Desktop`; tests reference Core and Infrastructure. No project references Desktop. Avalonia and GitHub implementation details are confined to Desktop and Infrastructure respectively.

### DI and logging placement

- **Dependency Injection** (`Microsoft.Extensions.DependencyInjection`) is used only in `NinjaSync.Desktop` as the composition root. Core does not depend on DI abstractions.
- **Logging** (`Microsoft.Extensions.Logging`) is included only in projects that use its contracts (`NinjaSync.Desktop` and `NinjaSync.Infrastructure` where logging is implemented). Core defines no logging interface dependency unless concretely needed.
- **Avalonia.ReactiveUI is NOT used.** MVVM is implemented using Avalonia's native data binding, without introducing a ReactiveUI dependency.

## Consequences

### Positive
- Justified for POC: small, cohesive, easy to navigate.
- Strict dependency boundaries preserve the option to split Core into Domain/Application later without rewriting callers.
- Avoids premature modularization and the abstraction tax it brings.
- DI confined to Desktop keeps Core free of infrastructure concerns.

### Negative / Risks
- If the codebase grows beyond ~400 lines per file or multiple bounded domains emerge, a later split into Domain/Application is a foreseeable refactor (documented as future work).

## Related

- §6 (technical architecture)
- §7 (architecture principles)
