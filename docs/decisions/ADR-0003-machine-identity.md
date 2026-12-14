# ADR-0003: Persistent random GUID machine identity independent of hostname

**Status:** Approved  
**Deciders:** Ygor Lazaro (Product Owner), ChatGPT (Architect), Hermes (Lead Engineer)  
**Date:** 2026-12-14

## Context

§4.3 requires every installation to have a persistent unique machine identifier that is NOT the hostname. On successful authentication, the app must generate or retrieve its machine ID, register the machine in the shared NinjaSync registry, and record display name, hostname, OS version, app version, and registration date. The user must be able to edit the machine display name.

## Decision

Machine identity is a **randomly generated GUID** persisted locally in `~/.config/ninjasync/machine-id`.

- On first run: generate a GUID, write it to `machine-id`, use it as the machine's stable identifier across reinstalls of the app (as long as `machine-id` survives).
- Hostname is recorded only as display metadata, never as the unique identifier.
- **Corrupted `machine-id` state:** if the file exists but contains an invalid GUID, empty, or unreadable content, the application must detect the corruption, report it to the user, and refuse to silently generate a replacement ID. The user must be given an explicit recovery path (e.g., re-register the machine under a new identity, or restore from backup).
- Machine ID and registration record are separate: the ID identifies the machine; the registry record (display name, hostname, OS version, app version, registration date, last check-in) is stored in `machines.json` in the shared Gist (ADR-0004).

## Consequences

### Positive
- Stable, collision-resistant identifier independent of network/hostname changes.
- User can edit the display name without changing the underlying ID.
- Explicit handling of corruption avoids silent identity loss or accidental duplicate registration.

### Negative / Risks
- Deleting or losing `machine-id` makes the machine unrecognizable to the registry; it must re-register as a new machine (documented limitation).
- Corruption handling requires a recovery UI path in Settings/My Machines.

## Related

- ADR-0004 (machines.json in Gist)
