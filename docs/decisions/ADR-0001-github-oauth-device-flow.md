# ADR-0001: GitHub OAuth App with Device Flow for authentication

**Status:** Approved  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14

## Context

NinjaSync needs to authenticate the user against GitHub in order to create, read, and update the shared GitHub Gist that holds the synchronization profile. The authentication flow must run inside a graphical desktop application, and the authenticated user's GitHub username and avatar must be displayed after sign-in (§4.1).

Two candidate mechanisms were considered:

1. **GitHub OAuth App + Device Flow** — a public client application registered on GitHub. The device flow shows a user code and verification URL; the user completes authorization in a browser (or embedded web view), and the app polls the token endpoint.
2. **GitHub App** — a server-centric installation model requiring a private key, webhook endpoint, and installation tokens. Designed for bots and integrations acting on behalf of organizations/repositories.

## Decision

Use a **GitHub OAuth App with OAuth 2.0 Device Flow**, requesting the minimum scope `gist` only.

- No client secret is embedded in the distributed desktop application (public client).
- The user sees and completes the authorization through the graphical interface: the app shows the user code and verification URL, and can open the browser or display a QR-able URL.
- After approval, the app retrieves and displays the authenticated GitHub username and avatar via the `GET /user` endpoint (requires no additional scope beyond the profile read that comes with any successful token).
- Access token is stored in the Linux Secret Service (see ADR-0002), never in plain text, never in the Gist.

## Consequences

### Positive
- No embedded client secret; safe to distribute the desktop app.
- Device Flow works well on desktop: no embedded web view, no redirect URI handling, no local web server.
- `gist` scope is sufficient for Gist CRUD; no broader repo/user/write scope needed.

### Negative / Risks
- **The `gist` scope grants access to ALL of the user's Gists, not only the NinjaSync Gist.** GitHub OAuth scopes are coarse-grained; there is no per-Gist scope. This must be documented to the user, and NinjaSync must treat the token as broadly privileged (ADR-0004).
- Device Flow requires the user to switch contexts to a browser and manually enter a user code (or visit a URL). The UI must guide the user through this, handle cancellation, expiry, and network failures gracefully.
- Token expiration and refresh-token support must be investigated (per §4.1); the OAuth App must be configured to allow refresh tokens if long-lived sessions are desired.

## Related

- ADR-0002 (credential storage)
- ADR-0004 (Gist security)
