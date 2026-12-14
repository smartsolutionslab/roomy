# 0069. Move Wolverine 7, EF Core 11 and Npgsql 11 together, in one lockstep set

- **Status:** Accepted
- **Date:** 2026-12-14
- **Deciders:** Heiko Weiß
- **Amends:** ADR-0066 (completes its deferred stage), ADR-0068 (the Dependabot group and ignore rules for these
  packages)

## Context and problem statement

ADR-0066 moved the backend to `net11.0` and kept EF Core 10, the Npgsql EF provider 10, WolverineFx 6.14.0 and
JasperFx 2.13.1 until Wolverine 7 was GA. WolverineFx 7.0.0 was published on 2026-12-11, and 7.1.1 is the latest
release.

These packages cannot move one at a time:

- Wolverine 7, JasperFx 3 and Weasel 10 ship as one release train. The Weasel 10 guide calls mixing majors
  across the Critter Stack products unsupported [W10].
- Weasel 10 is built against Npgsql 11. `WolverineFx.EntityFrameworkCore` 7.1.1 requires EF Core 11 on
  `net11.0`, and `Npgsql.EntityFrameworkCore.PostgreSQL` 11.0.0 requires EF Core 11 and Npgsql 11.
- The EF provider 10.x on Npgsql 11 throws `MissingMethodException` whenever it creates or drops a database
  [W10]. The migration runner (ADR-0033) creates databases.
- Dependabot PR #305 moved only part of the set. It moved `WolverineFx*` to 7.1.1 but left
  `WolverineFx.EntityFrameworkCore` on 6.14.0 and EF Core on 10. Restore reported NU1608, and the build mixed
  majors without failing.

Which versions do we take, what do the new majors force on Roomy, and how is the upgrade rolled out?

## Decision drivers

- One lockstep set, so restore never resolves a mix of majors.
- Unchanged behaviour: outbox and inbox semantics, conventional routing and no EF retry strategy (ADR-0041),
  event-store optimistic concurrency (ADR-0012, ADR-0055), and the OpenAPI wire contract (ADR-0036).
- No schema change without a reason. No suppression (golden rule 3).
- Wolverine stays at the edge (ADR-0005): `domain` and `application` never reference it.

## Considered options

- **Move all of them in one change** (chosen).
- **Take Dependabot's partial update (#305).** Rejected: NU1608, a silent mix of majors, and an unsupported
  combination.
- **Stay on the .NET 10 data stack until .NET 12.** Rejected: ADR-0066 planned this stage, and staying keeps
  ASP.NET Core 11 beside EF Core 10.

## Decision

**Versions** (`Directory.Packages.props`; transitive versions are what restore resolves):

| Package | Before | After |
|---|---|---|
| `WolverineFx`, `.EntityFrameworkCore`, `.Postgresql`, `.RabbitMQ`, `.RuntimeCompilation` | 6.14.0 | 7.1.1 |
| `JasperFx` (and `JasperFx.Events`, `JasperFx.SourceGenerator`, transitive) | 2.13.1 | 3.24.2 |
| `Microsoft.EntityFrameworkCore`, `.Design`, `.Relational` | 10.0.16 | 11.0.1 |
| `Npgsql.EntityFrameworkCore.PostgreSQL` | 10.0.4 | 11.0.0 |
| `Npgsql` (transitive) | 10.0.4 | 11.0.0 |
| `Weasel.Core`, `.Postgresql`, `.EntityFrameworkCore` (transitive) | 9.2.3 | 10.0.3 |
| `RabbitMQ.Client` (transitive) | 7.1.2 | 7.2.2 |

Roslyn (`Microsoft.CodeAnalysis.*`) resolves to 5.9.0 through `WolverineFx.EntityFrameworkCore`, without a pin.
Restore runs with NuGet audit and reports no warnings.

**What the new majors forced on Roomy:**

1. **The OpenAPI emit no longer runs through the JasperFx command dispatcher.** JasperFx 3 writes its command
   discovery lines (`Searching '<assembly>' for commands`) to standard error (JasperFx GH-1328) [JFX]. The
   build-time `getdocument` tool runs the host and logs standard error as build errors
   (`LogStandardErrorAsError="true"`). Whether the lines arrived before the tool finished was a race, so the
   emit failed some builds and passed others. `UseRoomyApiPipeline` now runs the plain host (`app.RunAsync()`)
   while `OpenApi:EmitDocument` is set, and calls `RunJasperFxCommands` otherwise. The emit no longer needs
   `JasperFxEnvironment.AutoStartHost`, so `AddRoomyApiDefaults` stops setting it. That toggle came from spec
   026, and this change replaces it. The `codegen` commands and normal startup still go through the
   dispatcher. The committed specs are byte-identical.
2. **`WolverineFx.Analyzers` is on by default** [W7], and the build treats warnings as errors. WOLV0004 flagged
   two tests that resolved `IMessageBus` from `IHost.Services`. They now call `host.MessageBus()`.
3. **The committed Wolverine code is regenerated** (ADR-0034, ADR-0056). The changes, all generated:
   - The EF transaction frame commits first (`CommitAsync(…, flushOutgoingMessages: false)`) and then flushes
     the outbox in a frame of its own (`EfCoreOutboxFlushing.FlushOutgoingMessagesAsync`, Wolverine GH-4742).
     The order is the same as before: commit, then flush.
   - A handler that resolves services from a scope sets `ScopedMessageContextHolder.Context` first, so a
     scoped service that asks for the message context gets the ambient one.
   - The handler tags go on the message's own activity (`WolverineTracing.MessageActivity`) instead of
     `Activity.Current`.
   - `GeneratedHandlerRegistry` gains `RootedTypes()` and an `AotRoots` class: Native AOT roots, unused while
     Roomy does not publish with AOT.

   Every handler file keeps its name, so each message type still has exactly one handler chain.
4. **Dead letters keep the 6.x retention.** Wolverine 7 deletes stored dead letters ten days after storing
   them [W7]. Under ADR-0060, a dead letter is the only record of a saga step that ran out of retries, so the
   shared messaging setup sets `Durability.DeadLetterQueueExpirationEnabled = false`.

**Wolverine 7 defaults Roomy accepts** [W7]:

- Outbox and inbox stale time of one hour (6.x: none). A node now takes over envelopes that another node has
  owned for longer than that. Delivery stays at least once.
- `DrainWaitForPrefetch` on RabbitMQ listeners. On shutdown, a listener waits for its prefetched deliveries,
  bounded by `DrainTimeout`.
- Durable scheduled local messages and agent-command compression. Roomy schedules no messages.
- Transport timestamp headers in ISO 8601. 6.x reads both formats [W7].
- `EnableRelayOfUserName`. In Wolverine core, only Wolverine.Http sets the user name, and Roomy uses plain
  minimal APIs and never sets `IMessageBus.UserName`. No `user-name` header leaves a service.
- One handler chain per handler type. Every Roomy message type has one handler per host.

**EF Core 11 and Npgsql 11 changes checked against Roomy** [EF11] [NPG11] [NPGEF11]:

- **Model and snapshot.** `dotnet ef migrations has-pending-model-changes` (dotnet-ef 11.0.1) reports no
  changes for `IdentityDbContext`, `OrganizationDbContext` and `AttendanceDbContext`. No migration is added and
  no snapshot changes. The snapshots keep their `ProductVersion` 10.0.x annotation until the next
  `migrations add` rewrites it. An empty migration would only bump that annotation.
- **Timestamps, JSON, enums.** None of the three release notes changes these mappings, and the model diff
  confirms it. The event store maps its `jsonb` columns as strings, and enums are stored as strings
  (`HasConversion<string>()`).
- **`Migrate` throws when an assembly has no migrations.** Every context has migrations, so the migration
  runner is unaffected.
- **New migrations are named after their ID** (`_20261214…_Name`), which can trigger CA1707 under
  warnings-as-errors. The next `migrations add` must deal with that without a suppression.
- **Concurrency.** The provider now reports serialization failures (40001) and deadlocks (40P01) as
  `DbUpdateConcurrencyException`. The event store detects a version clash by a unique violation (23505) on
  `(stream_id, version)`, which is unaffected. The non-retrying strategy no longer wraps transient errors in
  `InvalidOperationException`. No Roomy code catches that wrapper, and no context uses a retrying strategy
  (ADR-0041).
- **The provider targets PostgreSQL 16 or later by default.** Aspire runs PostgreSQL 18.
- **Removed from Npgsql 11:** multiplexing, large objects and the separate DI package. Roomy uses none of them.
- **JasperFx 3** fails at startup, rather than at first use, when a pre-generated type is missing
  (`ExpectedTypeMissingException`) [JFX]. Wolverine 7 and Weasel 10 compile their `net11.0` assemblies with
  runtime-async, so async stack traces look different [W10].

**The message store migrates itself at host startup.** Each API host keeps its Wolverine store in the
`wolverine` schema of its own context database. The EF migration runner (ADR-0033) does not own those tables.
`AutoBuildMessageStorageOnStartup` stays at Wolverine's default, `CreateOrUpdate`, so the first 7.x instance of a
service migrates its store [W7]. A dev AppHost started on 6.14.0 volumes showed what that migration does. It
only adds objects, keeps every existing column and row, and does the same in all three databases:

- inbox: `group_id` and `timestamp` columns, and indexes on `group_id`, `keep_until`, the owner, and the
  envelopes to recover and to schedule;
- outbox: a `timestamp` column, and indexes on the owner, the envelopes to recover and the stale envelopes;
- `wolverine_nodes.load_factor`;
- dead letters: `failure_group`, `failure_title`, `failed_at`, `first_failed_at`, `replay_count`,
  `last_replayed_at`, `archived_at`, `saga_id` and `tag`, with indexes on `failure_group`, `replayable`,
  `saga_id` and `tag`. Wolverine adds an `expires` column only while dead-letter expiry is on, so Roomy (4.)
  gets none;
- the tables `wolverine_dead_letter_history`, `wolverine_deduplication_hashed` and
  `wolverine_deduplicated_responses`.

The outbox `timestamp` column defaults to `clock_timestamp()`. That default is volatile, so PostgreSQL rewrites
the outbox table under an exclusive lock when it adds the column. The upgrade therefore runs while the outbox is
drained.

**Deployment constraint: per service, no Wolverine 6.x node runs beside a 7.x node.** Every 6.x release through
6.67.0 migrates the store at startup and drops the objects that 7.0 added (Wolverine GH-6211, with the root
cause in GH-6137). 6.67.1 made those migrations add-only. Nodes older than 6.44 also reject the compressed agent
commands that 7.0 sends [W7]. Roomy runs 6.14.0, so all instances of a service stop on 6.x before the first 7.x
instance starts. That rules out a rolling or blue/green deployment across this upgrade. Each service has its own
store (ADR-0014), and 6.x reads 7.x headers, so services could move one at a time. They ship from one commit,
though, so they move together. A rollback to the 6.x build drops the 7.0 objects again, together with their
data, so the plan is to roll forward.

**Dev databases and volumes need no reset.**

- `roomy-postgres-data`: the migration runner applies no migration, and each API host adds the Wolverine 7
  objects on its first start.
- `roomy-rabbitmq-data` and `roomy-keycloak-data` are unaffected. The exchanges, queues, queue arguments and
  bindings stay exactly as 6.14 declared them, in the conventional routing scheme of ADR-0041.
- Checking out a pre-upgrade branch against the same volume starts 6.14 hosts, which drop the 7.0 objects. The
  next 7.x start adds them again. In dev this loses nothing that matters.

## Consequences

**Positive**

- One supported combination of the data and messaging stack on .NET 11. ADR-0066's mixed majors are gone.
- Behaviour stays the same: outbox and inbox, routing, the no-retry rule, event-store concurrency, dead-letter
  retention and the OpenAPI specs.
- Dependabot proposes these packages as one group from now on (ADR-0068).

**Negative / trade-offs**

- Stop-the-world deployment per service for this upgrade, and only roll-forward afterwards.
- The OpenAPI emit and normal startup take different paths through `UseRoomyApiPipeline`.
- The 7.0 defaults Roomy accepts change failure-recovery details: stale-envelope takeover and shutdown drain.

**Follow-ups**

- When a production rollout exists (ADR-0033 follow-up), decide whether the message store is migrated by the
  rollout step (`resources setup` with `AutoBuildMessageStorageOnStartup = AutoCreate.None`) instead of the
  serving hosts, so the runtime identity keeps only DML rights.
- Revisit the dead-letter retention once dead letters are monitored or replayed.

## References

- [W7] Wolverine, *Migration guide*, "Migrating to 7.0": <https://wolverinefx.net/guide/migration.html>;
  GH-6211 <https://github.com/JasperFx/wolverine/issues/6211>, GH-6137
  <https://github.com/JasperFx/wolverine/issues/6137>.
- [JFX] JasperFx, *Migration guide*, "Key Changes in 3.0.0":
  <https://github.com/JasperFx/jasperfx/blob/main/docs/migration-guide.md>; GH-1328
  <https://github.com/JasperFx/jasperfx/issues/1328>.
- [W10] Weasel, *Migrating from 9.x to 10.0*: <https://github.com/JasperFx/weasel/blob/master/docs/migration-guide-10.md>.
- [EF11] *Breaking changes in EF Core 11*:
  <https://learn.microsoft.com/en-us/ef/core/what-is-new/ef-core-11.0/breaking-changes>.
- [NPG11] *Npgsql 11.0 release notes*: <https://www.npgsql.org/doc/release-notes/11.0.html>.
- [NPGEF11] *Npgsql EF Core provider 11.0 release notes*: <https://www.npgsql.org/efcore/release-notes/11.0.html>.
