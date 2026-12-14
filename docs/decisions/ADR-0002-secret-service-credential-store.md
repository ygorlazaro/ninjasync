# ADR-0002: Linux Secret Service behind `ICredentialStore` for credential storage

**Status:** Approved  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14

## Context

§4.1 and §4.6 require that authentication credentials (GitHub OAuth access/refresh tokens) be stored using the Linux Secret Service/keyring integration, never in plain-text JSON or the Gist. The application must not require elevated privileges to start or operate (§7), and must never silently fall back to plaintext token storage.

## Decision

Store credentials through an `ICredentialStore` abstraction (defined in `NinjaSync.Core`) backed by the **Linux Secret Service** (libsecret / GNOME Keyring on Zorin OS).

- Investigate a maintained native C# Secret Service library first.
- If no suitable maintained library exists, evaluate direct D-Bus/libsecret integration (P/Invoke to `libsecret-1`).
- Do **not** take a dependency on the external `secret-tool` executable (per architect instruction).
- The `ICredentialStore` interface exposes `GetAsync`, `SetAsync`, and `DeleteAsync` keyed by a service name and account name.
- If the secret store is unavailable or locked at runtime, the application reports the failure to the user and refuses to operate rather than silently degrading to plaintext.

## Consequences

### Positive
- Credentials are encrypted at rest by the desktop session's keyring, unlocked with the user's login.
- No plaintext tokens on disk; no secrets in source control or the Gist.
- Interface-based design keeps `NinjaSync.Core` free of D-Bus/desktop dependencies.

### Negative / Risks
- If no maintained C# library exists, P/Invoke to libsecret adds native interop complexity and requires `libsecret-1-dev` at build time and `libsecret-1-0` at runtime.
- A locked keyring blocks authentication until the user unlocks it; the UI must surface this clearly.
- Headless/CI environments without a Secret Service cannot run the authenticated flow; tests must mock `ICredentialStore`.

## Related

- ADR-0001 (OAuth token storage)
- ADR-0004 (no secrets in Gist)
