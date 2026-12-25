# Implementation Plan: Office and Room Renames Reach Attendance

**Spec**: [spec.md](spec.md) | **ADR**: [0076](../../docs/adr/0076-version-renames-to-order-integration-events.md)

## Approach

**organization**

- `NameVersion` (value object) on `Office` and on `Room`, starting at 0 and raised by one with every real
  rename. It is mapped as an EF Core concurrency token.
- Domain events `OfficeRenamed` and `RoomRenamed`, mapped to contracts of the same name in
  `OrganizationIntegrationEventMap`. The existing drain publishes them (ADR-0037).
- `DbUpdateConcurrencyException` becomes a 409 in `organization-api`. `PATCH /offices/{id}/location` documents
  the 409 too, because it updates the same row.

**attendance**

- `name_version` on the `offices` and `rooms` read models, also a concurrency token.
- Consumers for the two events, and one rule in the read models: ignore a name with a lower version.
  `OfficeOpenedConsumer` and `RoomAddedConsumer` use the same rule with version 0.
- The rename events are upserts. A rename that arrives first creates the row, so `RoomRenamed` also carries
  the capacity.

The ordering metadata is a pattern for every event that carries changing state, so it has an ADR.

## Data

| Database | Column | Existing rows |
|---|---|---|
| organization | `offices.name_version`, `rooms.name_version` (`integer`, not null, default 0) | 0 |
| attendance | `offices.name_version`, `rooms.name_version` (`integer`, not null, default 0) | 0 |

The first rename after the deployment has version 1, so it applies to every existing row. The column default
also lets the previous version of a service insert rows after the migration.

## Deployment order

1. Run `db-migrator`. It migrates both databases, and the running services keep working.
2. Deploy **attendance** and wait until no old instance is left. At startup it declares its queues for
   `OfficeRenamed` and `RoomRenamed` and binds them to the exchanges.
3. Deploy **organization**.

If organization goes first, it publishes renames to an exchange without a bound queue, and RabbitMQ drops them.
The names then stay old until the next rename. An old attendance instance is a problem as well: it ignores the
version and would let a repeated `OfficeOpened` or `RoomAdded` overwrite a new name.

## Tests

| Level | What |
|---|---|
| Unit, `backend/tests/organization` | Events, versions and no-ops of the aggregate; `NameVersion` rules |
| Integration, `backend/tests/organization-integration` | Published contracts; version stored; overlapping renames; HTTP 409 |
| Integration, `backend/tests/attendance-integration` | The three views; every arrival order for offices and rooms |

No end-to-end test. The testing strategy reserves that level for a few critical journeys, routing works by
message type for every event (ADR-0041), and the saga e2e already covers it over a real broker.
