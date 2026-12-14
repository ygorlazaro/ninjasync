# ADR-0005: Explicit revision tracking, concurrent-update detection, and user-directed conflict resolution

**Status:** Approved (revised in second documentation round)  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14  
**Revision:** 2

## Context

§4.5 requires the application to detect unexpected concurrent updates and handle network failures gracefully. §8 requires that no machine overwrite shared state without revision/concurrency checks, and that local changes are never published automatically without user approval.

The shared persistence layer is a GitHub Gist accessed via the GitHub REST API. It was previously assumed that the Gist API might support an atomic compare-and-swap or conditional write (ETag/If-Match) to prevent overwriting a stale revision. This assumption must be verified against the official API documentation.

## Investigation findings: GitHub Gist API concurrency guarantees

The GitHub REST API endpoint for updating a gist is `PATCH /gists/{gist_id}`. The official documentation for this endpoint does not mention support for `If-Match`, `If-Unmodified-Since`, or any other conditional-write header that would make the update atomic with respect to a previously read revision.

The GitHub REST API best-practices documentation states explicitly:

> "Conditional requests for unsafe methods, such as POST, PUT, PATCH, and DELETE are not supported unless otherwise noted in the documentation for a specific endpoint."

The Gist update endpoint documentation does not note conditional-request support. Therefore:

1. **Detection of concurrent changes is possible** — by reading the gist's `updated_at` field (or an explicit `profileRevision` stored in `metadata.json`) before writing, and comparing it at write time.
2. **Atomic conditional write is NOT guaranteed** — the API does not reject a PATCH based on a stale revision. If the remote revision changed between the client's read and its PATCH, the PATCH is still accepted.
3. **Post-hoc detection of overwrites is possible** — after a write, the client can re-read the gist and compare its content/revision against what it intended to publish, detecting that a concurrent modification occurred.

### Scenario: Clarisse and Leila

- Clarisse reads the Gist at revision 10 (`updated_at` = T10).
- Leila also reads the Gist at revision 10 (`updated_at` = T10).
- Clarisse PATCHes the Gist. The GitHub API accepts and creates revision 11 (`updated_at` = T11).
- Leila PATCHes the Gist using data based on revision 10. The GitHub API **accepts** and creates revision 12 (`updated_at` = T12), overwriting Clarisse's changes.

**This scenario can happen.** The API does not prevent it. NinjaSync can only detect it (by comparing revisions before and after the write) and inform the user.

## Decision

NinjaSync adopts an **optimistic detection-and-resolution** strategy, not a prevention strategy. The application honestly acknowledges that it cannot guarantee atomic conditional writes against the Gist API.

### Revision tracking

- `metadata.json` carries a `profileRevision` integer and `lastUpdatedAt`/`lastUpdatedBy` fields.
- On every read of `machines.json` or `profile.json`, the client records the remote `updated_at` value as the `lastKnownRevision`.
- `lastKnownRevision` is persisted locally alongside the local copy of the shared state.

### Write protocol (publish to Gist)

1. Read the remote Gist; capture current `updated_at` as `lastKnownRevision`.
2. Compare remote state with local intended changes. If the remote has changed since the client's previous read, surface a conflict to the user before writing.
3. Present the user with a **sync preview**: what will be written, what changed remotely, and the detected conflict (if any).
4. Require **explicit user approval** before any PATCH to the Gist. No automatic publishing.
5. Send the PATCH with the intended file contents.
6. After the PATCH, re-read the Gist and verify that the published content matches what was intended. If the remote `updated_at` has advanced beyond expected, report a possible overwrite.
7. On success, update the local `lastKnownRevision` to the new remote value.

### Timeout handling for PATCH

- If a PATCH operation times out, the client **does not automatically retry the write**. The first request may have been processed by GitHub even though the response did not reach the client.
- The client must consult the remote state (re-read the Gist) before deciding how to proceed: if the remote content already reflects the intended change, treat as success; if not, surface the conflict to the user.

### Conflict handling for M0

- Detect the conflict (remote `updated_at` differs from `lastKnownRevision`).
- Surface it to the user in the Synchronization screen.
- Ask the user to resolve: keep local, keep remote, or merge manually.
- Do **not** implement speculative automatic merge logic.

### Recovery

- Gist revision history is available via the GitHub API (`GET /gists/{gist_id}` includes `versions`). Previous versions can be retrieved and restored manually by the user.
- In case of conflict or overwrite, the user can inspect revision history and revert to a previous revision.

## Consequences

### Positive
- No silent overwrites; conflicts are detected and surfaced to the user.
- User remains in control of conflict resolution (matches §8 approval requirement).
- Simple to implement and reason about; no complex merge engine.
- Gist revision history provides free recovery material.

### Negative / Risks
- **No guarantee against data loss from concurrent writes.** The Clarisse/Leila scenario can result in one user's changes being overwritten. NinjaSync detects this after the fact but cannot prevent it at the API level.
- Conflict resolution shifts burden to the user; acceptable for M0 per architect decision.
- Read-before-write round trips increase API calls (throttle accordingly; respect 5,000/hr authenticated rate limit).

## Related

- ADR-0004 (metadata.json structure)
- §8 (synchronization workflow)
