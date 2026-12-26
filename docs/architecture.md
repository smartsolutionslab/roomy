# Architecture overview

How Roomy fits together at runtime: which service owns what, and how a request or an event travels
through the system. The *why* is in the [ADRs](adr/README.md). The domain model and the component diagram
are in the [README](../README.md) (sections 2 and 3), and the rules for changing the code are in
[`CLAUDE.md`](../CLAUDE.md).

Update this file in the same change that alters a service, an integration event or one of the flows below.

## The system in short

- **Three services, one per bounded context:** identity, organization and attendance. Each has its own
  PostgreSQL database and can be deployed on its own (ADR-0014).
- **One public entry point:** the YARP gateway, which is also the backend for the frontend (BFF). The
  context APIs are internal (ADR-0013).
- **Services integrate only through integration events**, over RabbitMQ with a transactional outbox and
  inbox (ADR-0005, ADR-0015). They do not call each other over HTTP and do not read each other's data.
- **One Angular app** that talks only to the gateway (ADR-0016, ADR-0030).

## Who owns what

| Context | Owns | Persistence | Copies from other contexts |
|---|---|---|---|
| `identity` | `User`: email, role, link to the Keycloak subject | State-based (EF Core). Passwords are only in Keycloak | None |
| `organization` | `Company`, `Office` with its `Room`s, `Employee` with its provisioning state | State-based (EF Core) | None |
| `attendance` | `AttendanceDay` with its `Reservation`s | Event-sourced: append-only event table (ADR-0012), plus read models | `Offices`, `Rooms` and `Employees` read models, from organization's events |

Occupancy is not a service. It is a query over attendance's `Reservations`, `Rooms` and `Offices` read
models (ADR-0038).

Inside a service, dependencies point inward: host → infrastructure → application → domain. Architecture
tests enforce this (`backend/tests/architecture`).

## Integration events

Each publishing context owns its events in `backend/libs/<context>/contracts` (ADR-0031).

| Event | Published by | Consumed by | Effect |
|---|---|---|---|
| `OfficeOpened` | organization | attendance | Adds the office to the `Offices` read model |
| `OfficeRenamed` | organization | attendance | Updates the name in the `Offices` read model |
| `RoomAdded` | organization | attendance | Adds the room and its capacity to the `Rooms` read model |
| `RoomRenamed` | organization | attendance | Updates the name in the `Rooms` read model |
| `EmployeeHired` | organization | identity | Provisions the Keycloak account and the `User` |
| `EmployeeHired` | organization | attendance | Adds the employee to the `Employees` read model |
| `UserRegistered` | identity | organization | Marks the employee as provisioned |
| `UserProvisioningFailed` | identity | organization | Marks the provisioning as failed, with the reason |
| `AdministratorGranted` | identity | Nobody yet | – |

Attendance publishes no integration events.

**Delivery.** An event is written to the outbox in the same database transaction as the change that caused
it. Every consuming service has its own queue per event, so two services that consume the same event each
get a copy (ADR-0061). A failing consumer is retried five times over about two minutes and then
dead-lettered; a failure that no retry can fix is dead-lettered at once (ADR-0073). Dead letters do not expire.

**Order.** Events can arrive late, twice or in the wrong order. `OfficeRenamed` and `RoomRenamed` therefore
carry a version, and attendance ignores a name with a lower version than the one it has. A rename that arrives
before `OfficeOpened` or `RoomAdded` creates the row (ADR-0076).

**Deploying a new event.** Deploy the consuming service first and let it start. It declares its queue at
startup, and RabbitMQ drops an event that no queue is bound for.

## Key flows

### A request from the browser

```mermaid
sequenceDiagram
    participant B as Browser
    participant G as Gateway (BFF)
    participant K as Keycloak
    participant A as Context API

    B->>G: GET /bff/login
    G->>K: OIDC authorization code flow with PKCE
    K-->>G: Tokens
    G-->>B: Session cookie (HTTP-only)
    B->>G: GET /occupancy with the cookie
    G->>A: GET /occupancy with the access token
    A->>A: Validate the token, authorize, run the use case
    A-->>G: JSON
    G-->>B: JSON
```

Tokens never reach the browser. The gateway routes by path:

| Path | Service |
|---|---|
| `/account`, `/admin` | identity |
| `/offices`, `/employees` | organization |
| `/reservations`, `/occupancy`, `/rooms` | attendance |

These are API paths. The pages of the Angular app live under the path of their context instead, for example
`/organization/offices`, so a reload reaches the app and not an API (spec 043).

### Hiring an employee

```mermaid
sequenceDiagram
    participant O as organization
    participant Q as RabbitMQ
    participant I as identity
    participant K as Keycloak

    O->>O: Save the Employee as provisioning, encrypt the initial password
    O->>Q: EmployeeHired
    Q->>I: EmployeeHired
    I->>K: Create the account
    alt Account created
        I->>Q: UserRegistered
        Q->>O: Employee becomes active
    else Email taken or password rejected
        I->>Q: UserProvisioningFailed
        Q->>O: Provisioning is marked as failed
    else Any other error
        I->>I: Retry, then dead-letter
    end
```

The employee can sign in once this has finished, not when the hire request returns (ADR-0025). The initial
password crosses the broker only in encrypted form (ADR-0063).

A work email belongs to one employee. Hiring again with the email of a failed employee starts a new attempt for that
employee with the newly entered values; any other known email is a conflict (spec 045).

### Reserving a place

1. The handler loads the `AttendanceDay` for the company and date by replaying its events.
2. The aggregate checks the rules: the room is not full, and the employee has no other reservation that day.
   Both hold because the whole company's day is one consistency boundary (ADR-0026).
3. The new event and the `Reservations` read model are saved in one transaction, so the next read already
   shows the reservation (ADR-0038).
4. If someone else changed the same day in the meantime, the event store rejects the write. The repository
   reloads and decides again, at most three times in total (ADR-0055).

## Running it

The Aspire AppHost (`backend/apps/apphost`) starts everything locally. `db-migrator` applies the EF Core
migrations of all three databases and exits; the APIs wait for it (ADR-0033). Wolverine creates and migrates
its own message tables when an API starts. When upgrading Wolverine, read the deployment constraint in
ADR-0069.

## Known limits

- **Old renames do not reach attendance.** Offices and rooms renamed before attendance consumed
  `OfficeRenamed` and `RoomRenamed` (spec 039) keep their old name there until the next rename. There is no
  backfill.
- **Moving an office raises no event.** Attendance does not store the location, so nothing is out of date.
- **The gateway keeps sessions in memory.** A restart signs everyone out; signing in again needs no password
  as long as the Keycloak session lasts (10 hours, spec 062). Several gateway instances would not share sessions.
- **Serving the built Angular app in production is not solved yet.** The gateway only proxies to the
  development server (ADR-0030).
- **RabbitMQ is the only transport implemented.** Azure Service Bus and Amazon SQS are planned (ADR-0015).
