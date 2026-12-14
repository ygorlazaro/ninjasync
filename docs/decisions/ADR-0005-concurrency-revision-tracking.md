# ADR-0005: Explicit revision tracking, concurrent-update detection, and user-directed conflict resolution

**Status:** Approved  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14

## Context

§4.5 requires the application to detect unexpected concurrent updates and handle network failures gracefully. §8 requires that no machine overwrite shared state without revision/concurrency checks, and that local changes are never published automatically without user approval.

## Decision

Define explicit revision tracking on the shared Gist:

- `metadata.json` carries a `profileRevision` integer and `lastUpdatedAt`/`lastUpdatedBy` fields.
- Every write to `machines.json` or `profile.json` includes the expected current revision (ETag/If-Match semantics via the Gist's `updated_at` or an explicit revision number).
- On read, the app captures the current revision; on write, it sends that revision as a precondition. If the remote revision has changed since the read, the write is rejected with a conflict.
- **Conflict handling for M0:** detect the conflict, surface it to the user in the UI (Synchronization/History screen), and ask the user to resolve (keep local, keep remote, or merge manually). Do **not** implement speculative automatic merge logic.
- Network failures: retry with exponential backoff, surface transient errors, and allow offline operation using the last-known local copy with a "sync when online" indicator.

## Consequences

### Positive
- No silent overwrites; machines cannot clobber each other's state without detection.
- User remains in control of conflict resolution (matches §8 approval requirement).
- Simple to implement and reason about; no complex merge engine.

### Negative / Risks
- Conflict resolution shifts burden to the user; acceptable for M0 per architect decision.
- Revision precondition requires a read-before-write round trip, increasing API calls (throttle accordingly).

## Related

- ADR-0004 (metadata.json structure)
- §8 (synchronization workflow)
