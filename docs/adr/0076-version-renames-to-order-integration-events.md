# 0076. Order events about changing state by a version from the publishing aggregate

- **Status:** Accepted
- **Date:** 2026-12-25
- **Deciders:** Heiko Weiß

## Context and problem statement

`OfficeRenamed` and `RoomRenamed` are the first integration events that change something another context has
already copied. So far every event announced something new, and its order did not matter.

Now it does. Each event type has its own queue (ADR-0061), a failing message is retried for about two minutes
while others overtake it (ADR-0073), and delivery is at least once. A consumer can see two renames in reverse
order, a rename before `OfficeOpened`, or `OfficeOpened` again after a rename. How does it know which name is
the latest?

## Decision drivers

- The consumer ends with the state that the publisher stored last, for every order of arrival.
- No lookup in the publishing service (ADR-0014).
- Existing rows and events keep working without a backfill.
- As little new machinery as possible.

## Considered options

- **A version counted by the aggregate** (chosen).
- **Order by `OccurredAt`.** The field is already there, but it does not follow the order of the commits.
  `OutboxUnitOfWork` reads the clock of the service instance *before* the transaction. Of two overlapping
  renames, the one with the earlier time can commit last. Organization then keeps one name and attendance the
  other, for good. Clocks of two instances differ, and a clock can be set back. On a tie there is no right
  answer, and PostgreSQL makes ties more likely because it rounds to microseconds.
- **One version for the whole `Office` aggregate.** It also orders correctly, but two administrators who rename
  different rooms of one office would block each other.
- **One ordered queue per office.** It needs a different routing for these events, and a dead-lettered message
  still breaks the order.

## Decision

- **An event about changing state carries the version of that state.** `Office` and `Room` each have a
  `NameVersion`. A new office or room has version 0, and every rename that changes the name adds one.
- **The publisher guarantees that a version is used once.** `NameVersion` is an EF Core concurrency token: the
  second of two overlapping renames updates no row, and the whole transaction, including the outbox, rolls
  back. The API answers 409.
- **The consumer stores the version and ignores a lower one.** The event that creates the copy counts as
  version 0, so `OfficeOpened` and `RoomAdded` stay unchanged. The stored version is a concurrency token too.
  If two messages for one row are processed at once, the later write fails and Wolverine retries it.
- **The event carries the full copy.** A rename that arrives first creates the row, so it does not depend on
  another message arriving within the retry window. `RoomRenamed` therefore carries the room's capacity, which
  never changes.
- **Consumers are deployed before the publisher.** The consuming service declares and binds its queue when it
  starts. Until then the exchange has no queue for the new event, and RabbitMQ drops it.

## Consequences

**Positive**
- The result depends only on the version, not on order, repetition, clocks or timing.
- Rows from before the migration have version 0 on both sides, so the next rename applies.

**Negative / trade-offs**
- Overlapping renames of the same office or room now fail with a 409. Before, the last one won silently. A
  relocation that overlaps a rename of the same office fails too, because EF Core checks the token on every
  update of the row.
- A version only orders one piece of state. If a room's capacity can change one day, it needs its own version.
- The deployment order has to be followed by hand.

**Follow-ups**
- `OfficeRelocated` follows this pattern if a context ever needs the location.

## Amendment (2026-12-27): the name in EmployeeHired

Since a failed employee can be hired again with another name (ADR-0025), `EmployeeHired` describes state that can change,
so it now carries a `NameVersion` too (#375). Unlike `OfficeOpened`, it is both the first and the following event: the
first hire has version 0, every further one adds one. A message without the field counts as version 0. Here the two
services can be deployed in any order, because the queue already exists and the old consumer ignores the new field.
