# 0004. .NET Aspire for orchestration and composition

- **Status:** Accepted
- **Date:** 2026-12-26 (records a decision in force since June 2026)
- **Deciders:** Heiko Weiß

## Context and problem statement

Roomy is several services (ADR-0014) plus PostgreSQL, RabbitMQ and Keycloak. A developer needs all of them running
together with one command, wired with the right connection strings and start order. Integration tests need the same
infrastructure.

This ADR was written afterwards. It records what the repository does and what other ADRs already rely on; the
options show the alternatives, not a comparison made at the time.

## Decision drivers

- One command starts the whole system locally.
- The composition is code: typed, reviewed and testable.
- Tests use the same real infrastructure as development (ADR-0052).

## Considered options

- **.NET Aspire** with an app host project
- Docker Compose with hand-written wiring
- Each developer starts services by hand

## Decision

We use **.NET Aspire**. `backend/apps/apphost` declares every service, database, broker and identity provider, their
references and their start order. Services share telemetry, health checks and resilience through
`backend/libs/service-defaults`. Integration tests start small app hosts of their own under `backend/tests`.

The hosting target builds on the same composition (ADR-0017).

## Consequences

**Positive**
- Start order, connection strings and secrets for development live in one place.
- The dashboard shows logs, traces and health of all services.
- `AppHostCompositionTests` guard the composition.

**Negative / trade-offs**
- Docker is needed for development and for the integration tests.
- Aspire's versions and its CLI bundle have to be kept in step with the .NET SDK (ADR-0067).

**Related**
- ADR-0014, ADR-0015, ADR-0017, ADR-0033, ADR-0067
