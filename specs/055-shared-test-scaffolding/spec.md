# Feature Specification: Shared integration-test scaffolding and an observable saga start

**Feature Branch:** `test/shared-scaffolding`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; test code under `backend/tests`
**Issues:** #244, #245, #214

## Summary

The integration tests of the three contexts carry copies of the same plumbing: the test host with its fake settings
and test sign-in, a capturing outbox, a capturing command handler, a module initializer and Keycloak admin calls. Two
of the outbox copies look alike but differ in whether they save, which a reader of a test cannot see. The saga fixture
sleeps 30 seconds without naming what it waits for. One AppHost composition test failed once without a code change.
No production code changes.

## Requirements

- **FR-001:** `backend/tests/test-support` SHALL hold the only implementation of: the common fake host settings, the
  removal of hosted services, the test sign-in and its client headers, the capturing outbox, the capturing and the
  failing command handler, the JasperFx module initializer and the Keycloak admin calls.
- **FR-002:** Every test SHALL keep its name, its cases and its assertions. The number of tests per project SHALL
  stay the same.
- **FR-003:** Whether the capturing outbox saves SHALL be stated where a test creates it; there is no default.
- **FR-004:** The saga fixture SHALL contain no unconditional delay. It SHALL continue when both conditions hold:
  1. each of the three APIs answers `GET /alive` with 200, and
  2. the seeded administrator is `Active` in the organization database.
- **FR-005:** Each wait SHALL be bounded, and a timeout SHALL name the condition and its last observed state.

## Decisions

- **A setting that only one test needs stays in that test**, for example `Messaging:Enabled` or the company id.
  Settings that every test of a context needs live once in that test project, so that `test-support` does not hide
  which settings a host requires. Tests that check the start with few settings (`StartWithoutBrokerTests`,
  `BusinessTimeZoneConfigurationTests`) keep their own list, because the shared one would undo what they prove.
- **The module initializer is a linked source file.** A module initializer only runs for its own assembly.
- **The gateway tests keep their own sign-in handler.** It marks a request as signed in with a fixed subject and shares
  neither headers nor roles with the APIs; sharing would couple the gateway's unit tests to Aspire and Wolverine.
- **An HTTP answer proves that the consumers listen.** Without a health check, Aspire reports a project as healthy as
  soon as its process runs. The web server of an API is the last hosted service to start. Before it, Wolverine's start
  has declared the queues with their bindings and has registered the consumers, and it waits for each of these steps.
  Asking the RabbitMQ management API for queues would need the management plugin and the queue names in the test.
- **The identity API runs in Development in the saga stack, like the other two.** In Production it refuses Keycloak's
  plain HTTP address and answers every request with 500, and it does not serve `/alive`.
- **The administrator proves the round trip.** The hire of the seeded administrator goes from organization to identity
  and back through the broker, and every saga test signs in with that account. The bound of three minutes covers the
  retry schedule of a failing consumer (111 seconds, ADR-0073).
- **The composition test stays as it is (#214).** After `BuildAsync` the entry point of the AppHost continues with
  `Run()`, and Aspire then adds an annotation to every project while the test reads them. In Aspire 13.4.6 the
  annotations were a plain `List<T>`, so such a read could throw `Collection was modified`. Aspire made the collection
  thread-safe in microsoft/aspire#18259, and the version used now contains it: a read sees a consistent snapshot. The
  list of resources is still a plain list, but nothing in our composition changes it after `Build()`.

## Acceptance

- The lists of test names of all affected projects are the same before and after the change (FR-002).
- The endpoint, unit-of-work and consumer tests pass on the shared implementation (FR-001, FR-003).
- The saga suite passes in CI without the delay (FR-004, FR-005).

## Out of scope

- The order in which the APIs start in the saga stack, which copies the real composition (#189).
