# ADR-0006: Four-project .NET 10 solution structure for M0

**Status:** Approved  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14

## Context

§6 proposes a solution structure with seven projects (Domain, Application, Infrastructure with subfolders, Desktop, CLI, plus three test projects). §7 warns against unnecessary abstraction and premature modularization; §6.2 says to evaluate whether each project is justified for M0.

## Decision

Keep the current four-project solution for M0:

- `NinjaSync.Core` — domain models, application use-case contracts (interfaces), and shared kernel. No dependency on Avalonia or GitHub.
- `NinjaSync.Infrastructure` — implementations: GitHub OAuth client, GitHub REST client, Gist client, Secret Service credential store, JSON persistence, logging. Depends on Core only.
- `NinjaSync.Desktop` — Avalonia UI, views, view models, navigation shell. Depends on Core and Infrastructure.
- `NinjaSync.Tests` — xUnit tests for Core and Infrastructure. Depends on Core and Infrastructure.

Dependency rule: `Core ← Infrastructure ← Desktop`; tests reference Core and Infrastructure. No project references Desktop. Avalonia and GitHub implementation details are confined to Desktop and Infrastructure respectively.

## Consequences

### Positive
- Justified for M0: small, cohesive, easy to navigate.
- Strict dependency boundaries preserve the option to split Core into Domain/Application later without rewriting callers.
- Avoids premature modularization and the abstraction tax it brings.

### Negative / Risks
- If the codebase grows beyond ~400 lines per file or multiple bounded domains emerge, a later split into Domain/Application is a foreseeable refactor (documented as future work).

## Related

- §6 (technical architecture)
- §7 (architecture principles)
