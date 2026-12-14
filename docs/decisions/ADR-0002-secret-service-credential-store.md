# ADR-0002: Linux Secret Service behind `ICredentialStore` for credential storage

**Status:** Approved (revised for M0.3 scope)  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14  
**Revision:** 4

## Context

The first POC requires real GitHub authentication with Device Flow, secure token storage via Linux Secret Service, token renewal and expiration handling, and functional logout. Tokens must never be stored in JSON files or plain text.

Credential storage must use the freedesktop Secret Service protocol directly over D-Bus, without depending on external helper executables or native C libraries for the D-Bus transport.

## Decision

Store credentials through an `ICredentialStore` abstraction (defined in `NinjaSync.Core`) backed by the **Linux Secret Service** via direct D-Bus communication:

- **D-Bus protocol layer:** `Tmds.DBus.Protocol` — handles connection and message exchange with the Secret Service daemon.
- **Source generator:** `Tmds.DBus.Generator` — Roslyn source generator that produces C# proxies from the official XML `org.freedesktop.Secrets.xml`.
- **Proxy generation:** Proxies are generated in `NinjaSync.Infrastructure` from the official Secret Service XML definition file.
- **Proxies effectively used:** `CredentialStore` and `SecretSession` call the Secret Service through the generated proxies (`NinjaSync.Infrastructure.Secrets.Service`, `Collection`, `Item`, `Session`, `Prompt`) produced by `Tmds.DBus.Generator` at build time (`AdditionalFiles` + `DBusGeneratorMode=Proxy`). No manual `CallMethodAsync` with string interface/method names remains in the credential store implementation.
- **Transport library:** only `Tmds.DBus.Protocol` is used for D-Bus transport; the `Tmds.DBus` (dbus-sharp) library is not used for Secret Service communication.
- **Direct D-Bus communication:** The application speaks directly to the Secret Service D-Bus interface; no intermediary executable or native library is used for D-Bus transport.
- The `ICredentialStore` interface exposes `GetAsync`, `SetAsync`, and `DeleteAsync` keyed by a service name and account name.
- If the secret store is unavailable or locked at runtime, the application reports the failure to the user and refuses to operate rather than silently degrading to plaintext.
- Logout deletes the tokens from the Secret Service via `DeleteAsync`.

## Dependency placement

- `ICredentialStore` interface is defined in `NinjaSync.Core`.
- The Secret Service implementation lives in `NinjaSync.Infrastructure`.
- **Dependency Injection** (`Microsoft.Extensions.DependencyInjection`) is concentrated in `NinjaSync.Desktop` as the composition root. `NinjaSync.Core` does not depend on DI abstractions.
- **Logging** (`Microsoft.Extensions.Logging`) is included only in projects that effectively use its contracts (`NinjaSync.Desktop`, `NinjaSync.Infrastructure`).
- `NinjaSync.Core` has no dependency on D-Bus, libsecret, Avalonia, GitHub, or DI containers.
- `Tmds.DBus.Protocol` and `Tmds.DBus.Generator` are dependencies of `NinjaSync.Infrastructure`.

## Consequences

### Positive

- Credentials are encrypted at rest by the desktop session's keyring, unlocked with the user's login.
- No plaintext tokens on disk; no secrets in source control or the Gist.
- Interface-based design keeps `NinjaSync.Core` free of D-Bus/desktop dependencies.
- Direct D-Bus communication avoids external helper executables (`secret-tool`) and native library build/runtime dependencies (`libsecret-1-dev`, `libsecret-1-0`).
- Source-generated proxies provide compile-time type safety for Secret Service D-Bus interfaces.

### Negative / Risks

- A locked keyring blocks authentication until the user unlocks it; the UI must surface this clearly.
- Headless/CI environments without a Secret Service cannot run the authenticated flow; tests must mock `ICredentialStore`.
- Direct D-Bus communication requires correct handling of D-Bus errors, object paths, and session lifecycle (OpenSession/Close, Prompt flow).

## Related

- ADR-0001 (OAuth token storage)
- ADR-0004 (no secrets in Gist)
