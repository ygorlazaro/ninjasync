# ADR-0002: Linux Secret Service behind `ICredentialStore` for credential storage

**Status:** Approved (revised for POC scope)  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14  
**Revision:** 3

## Context

The first POC requires real GitHub authentication with Device Flow, secure token storage via Linux Secret Service, token renewal and expiration handling, and functional logout. Tokens must never be stored in JSON files or plain text.

## Decision

Store credentials through an `ICredentialStore` abstraction (defined in `NinjaSync.Core`) backed by the **Linux Secret Service** (libsecret / GNOME Keyring on Zorin OS).

- Investigate a maintained native C# Secret Service library first. Candidate identified: `Ace4896.DBus.Services.Secrets` (D-Bus Secret Service bindings, AOT-friendly, trimmer-friendly, targets .NET 6.0+).
- If no suitable maintained library is confirmed, evaluate direct D-Bus/libsecret integration (P/Invoke to `libsecret-1`).
- Do **not** take a dependency on the external `secret-tool` executable.
- The `ICredentialStore` interface exposes `GetAsync`, `SetAsync`, and `DeleteAsync` keyed by a service name and account name.
- If the secret store is unavailable or locked at runtime, the application reports the failure to the user and refuses to operate rather than silently degrading to plaintext.
- Logout deletes the tokens from the Secret Service via `DeleteAsync`.

## Dependency placement

- `ICredentialStore` interface is defined in `NinjaSync.Core`.
- The Secret Service implementation lives in `NinjaSync.Infrastructure`.
- **Dependency Injection** (`Microsoft.Extensions.DependencyInjection`) is concentrated in `NinjaSync.Desktop` as the composition root. `NinjaSync.Core` does not depend on DI abstractions.
- **Logging** (`Microsoft.Extensions.Logging`) is included only in projects that effectively use its contracts (`NinjaSync.Desktop`, `NinjaSync.Infrastructure`).
- `NinjaSync.Core` has no dependency on D-Bus, libsecret, Avalonia, GitHub, or DI containers.

## Consequences

### Positive
- Credentials are encrypted at rest by the desktop session's keyring, unlocked with the user's login.
- No plaintext tokens on disk; no secrets in source control or the Gist.
- Interface-based design keeps `NinjaSync.Core` free of D-Bus/desktop dependencies.

### Negative / Risks
- If no maintained C# library is confirmed suitable, P/Invoke to libsecret adds native interop complexity and requires `libsecret-1-dev` at build time and `libsecret-1-0` at runtime.
- A locked keyring blocks authentication until the user unlocks it; the UI must surface this clearly.
- Headless/CI environments without a Secret Service cannot run the authenticated flow; tests must mock `ICredentialStore`.

## Related

- ADR-0001 (OAuth token storage)
- ADR-0004 (no secrets in Gist)
