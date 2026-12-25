# Feature Specification: The Dev Seeder Starts in Development

**Feature Branch:** `fix/dev-seeder-development-startup`
**Status:** Implemented
**Created:** 2026-12-25
**Bounded context:** none; `backend/apps/dev-seeder` is a development tool that writes demo data to all three contexts

## Problem

`dev-seeder` crashes before it seeds anything when it runs with `DOTNET_ENVIRONMENT=Development`. The cause is
the one spec 040 fixed in `db-migrator`: in Development the .NET host validates every registered service when it
is built. The seeder registers the full persistence of identity and organization, and their units of work need
`IIntegrationEventOutbox`, which only the API hosts register. The seeder never uses a unit of work; it writes
through the `DbContext`s and the event store.

## Acceptance Scenarios

1. **Given** the environment is Development, **When** the seeder's host is built, **Then** it is built without
   an error, with validation on build and scope validation both on.
2. **Given** that host, **When** the seeder is resolved from a scope, **Then** it resolves with everything it
   depends on.

## Requirements

- **FR-001**: For identity and organization the seeder MUST register only the `DbContext`, not the units of work
  or repositories. For attendance it MUST use `AddAttendancePersistence`: the seeder needs the event store and
  the rebuilder of the reservations read model from it, the extension needs no outbox, and a second copy of
  that wiring could drift from the one the API uses.
- **FR-002**: The configuration of each `DbContext`, the event serialization and the seeded data MUST stay the same.
- **FR-003**: The fix MUST NOT register a stand-in outbox and MUST NOT turn validation off.
- **FR-004**: The test MUST build the host through the code the seeder itself uses, not through a copy.

## Out of Scope

- The registration extensions of the contexts, which the API hosts use.
