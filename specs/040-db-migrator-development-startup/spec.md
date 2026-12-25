# Feature Specification: The Migration Runner Starts in Development

**Feature Branch:** `fix/db-migrator-development-startup`
**Status:** Implemented
**Created:** 2026-12-25
**Bounded context:** none; `backend/apps/db-migrator` is the shared migration runner (ADR-0033)

## Problem

`db-migrator` crashes before it applies a migration when it runs with `DOTNET_ENVIRONMENT=Development`.
In Development the .NET host validates every registered service when it is built. The runner registers the
full persistence of identity and organization, and their units of work need `IIntegrationEventOutbox`, which
only the API hosts register. In other environments nothing is validated and nothing asks for a unit of work,
so the runner works there.

## Acceptance Scenarios

1. **Given** the environment is Development, **When** the runner's host is built, **Then** it is built without
   an error, with validation on build and scope validation both on.
2. **Given** that host, **When** its migration targets are read, **Then** they are the identity, organization
   and attendance contexts, in that order, and each one resolves and finds its own migrations.

## Requirements

- **FR-001**: The runner MUST register only what it needs to migrate: the `DbContext` of each context, not its
  repositories, unit of work or read models.
- **FR-002**: The configuration of each `DbContext` MUST stay the same, so the runner applies the same
  migrations to the same databases.
- **FR-003**: The fix MUST NOT register a stand-in outbox and MUST NOT turn validation off.
- **FR-004**: The test MUST build the host through the code the runner itself uses, not through a copy.

## Out of Scope

- `dev-seeder` registers the same persistence and is not changed here.
- The registration extensions of the contexts, which the API hosts use.
