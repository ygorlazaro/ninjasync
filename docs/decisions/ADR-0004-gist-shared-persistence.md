# ADR-0004: GitHub Gist as shared persistence; discovery, association, and security

**Status:** Approved (revised for POC scope)  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14  
**Revision:** 3

## Context

§4.5 requires using a GitHub Gist as the initial shared persistence provider, containing versioned JSON files: `profile.json`, `machines.json`, `metadata.json`. The Gist must be created automatically on first setup if it does not exist; its ID persisted locally. §7 requires safe handling of credentials and no arbitrary shell command execution from remote configuration.

A fundamental gap exists in the initialization flow on a second machine: the laptop does not know the Gist ID stored locally on the desktop. The laptop must discover and associate itself with the existing Gist after logging in with the same GitHub account.

## Decision

Use a **secret (unlisted) GitHub Gist** as the shared persistence layer, accessed via the GitHub REST API authenticated with the user's OAuth token (scope `gist`). Gist discovery and association are handled as follows.

### Gist identification

Each NinjaSync Gist is marked with a stable identifier in its **description** field:

```
NinjaSync Profile — <machine-id-prefix>
```

The description is set at creation time and never modified afterward. The description is a user-visible, searchable field on the Gist and is returned by the Gist list API (`GET /gists`), making it suitable for reliable discovery without depending on file names.

### Discovery strategy

After successful GitHub authentication (Device Flow), the application lists the authenticated user's Gists (`GET /gists`, paginated) and filters by description prefix `NinjaSync Profile —`. Each matching Gist is then inspected by fetching its file list to confirm it contains `profile.json`, `machines.json`, and `metadata.json` with a compatible schema version.

### Scenarios at initial configuration

| Scenario | Behavior |
|----------|----------|
| No NinjaSync Gist found | Offer to create a new shared profile. On confirmation, create a secret Gist with the three JSON files and the description identifier. Persist the Gist ID locally. |
| Exactly one NinjaSync Gist found | Offer to associate with it. Validate schema compatibility before offering. On confirmation, persist the Gist ID locally and load the shared state. |
| More than one NinjaSync Gist found | Present all candidates to the user (creation date, description, last updated). Require explicit selection. Do not auto-select. |
| Gist found but invalid or schema-incompatible | Inform the user of the problem. Do not associate, do not overwrite. Offer to create a new Gist or select another. |
| Gist belongs to another account | Cannot happen in discovery (only the authenticated user's Gists are listed). No silent association with another account. |
| Gist removed or inaccessible | Offer recovery (re-create) or re-initiation (discover again) upon explicit user confirmation. |

### Gist structure

- `profile.json` — shared resource selection and profile metadata (categories selected by the user)
- `machines.json` — registered machine records and status
- `metadata.json` — schema version (`schemaVersion`), profile revision (`profileRevision`), `lastUpdatedAt`, `lastUpdatedBy`

### Security and privacy

- **Never** store credentials, access tokens, passwords, or secrets in the Gist.
- Avoid storing unnecessary sensitive machine information. Machine records are limited to display name, hostname, OS version, app version, registration date, and last check-in. No personal paths.
- Secret Gists are unlisted: anyone with the Gist URL can access them. They are NOT access-controlled private storage. This must be documented to the user before initial setup or publication of information.
- Client-side encryption is a possible future improvement (not POC); the Gist client is behind an interface so encryption can be layered later without changing callers.
- Gist ID is persisted locally (in the local profile JSON), never hard-coded.

### Machine removal and offline machines

- Removal of a machine from the registry means deleting its record from `machines.json` in the shared Gist. This is a registry-side operation.
- Removal does **not** revoke the machine's locally stored OAuth token. A machine that was removed but still has a valid token and `machine-id` could attempt to register again when it comes back online.
- The UI must inform the user that removal removes the machine from the shared registry but does not block or revoke the removed machine's credentials.

## Integration with authentication flow

1. User authenticates via GitHub OAuth Device Flow (ADR-0001).
2. On successful authentication, the application runs Gist discovery.
3. If a NinjaSync Gist is found and compatible, the user is offered association. If not, the user is offered creation.
4. Only after Gist association/creation does machine registration (ADR-0003) proceed.

## Related

- ADR-0001 (OAuth scope `gist`)
- ADR-0002 (tokens never in Gist)
- ADR-0005 (concurrency)
