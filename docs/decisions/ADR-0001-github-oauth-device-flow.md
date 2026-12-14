# ADR-0001: GitHub OAuth App with Device Flow for authentication

**Status:** Approved (revised for POC scope)  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14  
**Revision:** 3

## Context

NinjaSync needs to authenticate the user against GitHub in order to create, read, and update the shared GitHub Gist that holds the synchronization profile. This is one of the three core capabilities of the first POC:

1. Autenticação com GitHub.
2. Cadastro, identificação e listagem das máquinas associadas ao perfil.
3. Seleção e persistência dos configuráveis que farão parte do perfil compartilhado.

The authentication flow must run inside a graphical desktop application, and the authenticated user's GitHub username and avatar must be displayed after sign-in.

The application is a distributed desktop client with no backend of its own. It must access and administer Gists on behalf of the user, using the minimum permissions necessary.

Two candidate mechanisms were compared:

1. **GitHub OAuth App with OAuth 2.0 Device Flow** — a public client application registered on GitHub. The device flow shows a user code and verification URL; the user completes authorization in a browser, and the app polls the token endpoint.
2. **GitHub App with Device Flow and user-to-server authentication** — a GitHub App that can also use the device flow to generate a user access token acting on behalf of the user.

## Investigation findings

### GitHub OAuth App + Device Flow

- Uses the OAuth 2.0 Device Authorization Grant (`POST https://github.com/login/device/code`, then poll `POST https://github.com/login/oauth/access_token`).
- Authorizes on behalf of the user; the resulting user access token identifies the app as the authenticated user.
- Uses **OAuth scopes** (coarse-grained). The `gist` scope grants read/write access to all of the user's Gists. There is no per-Gist scope.
- Device flow does **not** use a client secret; the app can be distributed without embedding any secret.
- Starting **January 5, 2027**, newly registered OAuth Apps must use expiring user access tokens: access tokens expire after **8 hours**, and a refresh token (expires after 6 months without use) is issued alongside. The refresh token is used to obtain a new access token + new refresh token via `POST https://github.com/login/oauth/access_token`.
- Registration is simple: application name, homepage URL, description, callback URL, and the "Expire user access tokens" setting (enabled by default, cannot be disabled for new apps from Jan 5, 2027).

### GitHub App + Device Flow (user-to-server token)

- GitHub Apps can also use the device flow to generate a user access token acting on behalf of the user.
- Uses **fine-grained permissions** rather than OAuth scopes. Fine-grained permissions are scoped to repositories and organizations.
- **Gists are user-level resources, not repository resources.** GitHub App fine-grained permissions do not include a permission to access or administer Gists. To access Gists, a GitHub App would still need the `gist` OAuth scope, which is an OAuth App concept.
- Registration is more complex: requires a private key (PEM), app ID, client ID, and optionally a webhook secret. User-to-server tokens also expire after 8 hours with a 6-month refresh token.
- The private key must be managed securely; for a distributed desktop application with no backend, this adds operational complexity without adding capability relevant to NinjaSync.

### Comparison for NinjaSync

| Criterion | GitHub OAuth App + Device Flow | GitHub App + Device Flow |
|-----------|-------------------------------|--------------------------|
| Distributed desktop app, no backend | Simple; no client secret needed in device flow | More complex; private key management required |
| Access and administer Gists | Yes, via `gist` scope | No fine-grained gist permission; would still need `gist` scope |
| Minimum permissions | `gist` scope (broad: all Gists) | Fine-grained permissions (repo/org-scoped; no gist permission) |
| Token expiration | 8h access + 6m refresh (mandatory from Jan 5, 2027) | 8h access + 6m refresh |
| Registration complexity | Low | High (private key, app ID, webhook) |
| User experience | Device flow: user code + browser | Device flow: user code + browser |

## Decision

Use a **GitHub OAuth App with OAuth 2.0 Device Flow**, requesting the minimum scope `gist` only.

### Why this is more adequate for NinjaSync

1. **Gist access requires the `gist` OAuth scope**, which is an OAuth App mechanism. GitHub App fine-grained permissions do not cover Gists, so a GitHub App would not eliminate the need for the `gist` scope while adding registration and key-management complexity.
2. **No backend:** OAuth App with device flow is a public client; no client secret is embedded in the distributed application, and no private key must be managed.
3. **Simpler registration and maintenance:** fewer moving parts for a personal-use desktop application.

## Permissions effectively required

- **`gist`** scope only. This is the minimum scope that allows creating, reading, updating, and listing the user's Gists. No `user`, `repo`, or `write:discussion` scope is needed.
- The `GET /user` endpoint (to retrieve username and avatar) is accessible with any valid user access token and does not require an additional scope.

**Important disclosure:** The `gist` scope grants access to **all** of the user's Gists, not only the NinjaSync Gist. GitHub OAuth scopes are coarse-grained; there is no per-Gist scope. The user must be informed of this before authorizing (see ADR-0004 and ADR-0005).

## Token storage and renewal

- Access token and refresh token are stored in the Linux Secret Service via `ICredentialStore` (ADR-0002), never in plain text, never in the Gist, never in JSON files under `~/.config/ninjasync/`.
- Access tokens expire after 8 hours. Before each GitHub API call, the application checks whether the access token is still valid; if expired, it uses the stored refresh token to obtain a new access token and a new refresh token via the token endpoint.
- Refresh tokens expire after 6 months without use. If the refresh token is expired or invalid, the user must re-authenticate through the Device Flow.
- Token storage and renewal logic lives in `NinjaSync.Infrastructure`; `NinjaSync.Core` depends only on the `ICredentialStore` interface.
- Logout deletes the tokens from the Secret Service.

## Limitations and risks that remain

- **Broad scope:** `gist` gives access to all user Gists. NinjaSync treats the token as broadly privileged and documents this to the user.
- **No per-Gist access control:** anyone who obtains the token can access all of the user's Gists. Token confidentiality relies on Secret Service protection.
- **Token rotation required:** the application must handle access token expiration (8h) and refresh token expiration (6 months) gracefully, with user re-authentication when the refresh token is no longer valid.
- **Device Flow UX:** the user must switch to a browser and enter a user code. The UI must guide the user through this, handle cancellation, expiry, and network failures gracefully.
- Starting January 5, 2027, non-expiring tokens are no longer available for new apps; expiring-token support is mandatory and must be implemented before the app can be registered.

## Related

- ADR-0002 (credential storage)
- ADR-0004 (Gist discovery and security)
