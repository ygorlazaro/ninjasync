# ADR-0004: GitHub Gist as shared persistence; secret gists are unlisted, not private

**Status:** Approved  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14

## Context

§4.5 requires using a GitHub Gist as the initial shared persistence provider, containing versioned JSON files: `profile.json`, `machines.json`, `metadata.json`. The Gist must be created automatically on first setup if it does not exist; its ID persisted locally. §7 requires safe handling of credentials and no arbitrary shell command execution from remote configuration.

## Decision

Use a **secret (unlisted) GitHub Gist** as the shared persistence layer, accessed via the GitHub REST API authenticated with the user's OAuth token (scope `gist`).

- Gist structure:
  - `profile.json` — shared resource selection and profile metadata
  - `machines.json` — registered machine records and status
  - `metadata.json` — schema version and profile revision information
- **Never** store credentials, access tokens, passwords, or secrets in the Gist.
- Avoid storing unnecessary sensitive machine information; keep machine records limited to display name, hostname, OS version, app version, registration date, and last check-in.
- Secret Gists are unlisted: anyone with the Gist URL can access them. They are NOT access-controlled private storage. This must be documented to the user.
- Client-side encryption is a possible future improvement (not M0); the architecture keeps the Gist client behind an interface so encryption can be layered later without changing callers.
- Gist ID is persisted locally (in the local profile JSON), never hard-coded.

## Consequences

### Positive
- Zero infrastructure to operate; GitHub provides hosting, revision history, and auth.
- Gist revision history gives change detection and rollback material for free.
- Simple CRUD via REST: create, get, patch, list revisions.

### Negative / Risks
- Unlisted ≠ private: confidentiality relies on URL obscurity. Users must be told not to share the Gist URL.
- No access control per machine or per user beyond the OAuth token holder.
- Concurrent updates from multiple machines can overwrite each other; handled via explicit revision tracking (ADR-0005).
- GitHub API rate limits apply (5,000/hr authenticated); polling must be throttled.

## Related

- ADR-0001 (OAuth scope `gist`)
- ADR-0002 (tokens never in Gist)
- ADR-0005 (concurrency)
