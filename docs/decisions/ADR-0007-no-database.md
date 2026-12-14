# ADR-0007: No database for POC; JSON local + JSON shared Gist + Secret Service

**Status:** Approved (preserved from previous revision)  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14  
**Revision:** 3

## Context

The POC explicitly prohibits a database server or embedded database. Local configuration and the shared manifest use JSON; shared persistence uses GitHub Gist; credentials use Linux Secret Service.

## Decision

No SQLite, PostgreSQL, MySQL, or other database dependency for the POC.

- Local state: JSON files under `~/.config/ninjasync/` (`machine-id`, `settings.json`, `last-sync-state.json`).
- Shared manifest: versioned JSON in the Gist (`profile.json`, `machines.json`, `metadata.json`).
- Credentials: Secret Service (ADR-0002).

### Local file permissions

- The `~/.config/ninjasync/` directory and all files within it are created with permissions restricted to the owner user only (`0700` for directories, `0600` for files).
- Write errors and permission errors are reported to the user; the application does not silently degrade or fall back to less secure storage.
- No tokens or credentials are stored in any JSON file under `~/.config/ninjasync/`.

## Consequences

### Positive
- Zero database operational overhead; matches the personal/single-user scale of the POC.
- Simple backup/restore (copy JSON files; export Gist).
- Easy to inspect and hand-edit for debugging.
- Restricted file permissions protect local configuration from other users on the same machine.

### Negative / Risks
- No concurrent local writers, no query indexing, no ACID transactions — acceptable for a single-user desktop app in the POC.
- Future migration to a database (if needed) is a deliberate later milestone, not POC.

## Related

- §4.6 (no database)
- ADR-0004 (Gist structure)
