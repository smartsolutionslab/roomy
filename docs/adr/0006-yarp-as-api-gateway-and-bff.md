# 0006. YARP as API gateway and BFF

- **Status:** Accepted
- **Date:** 2026-12-26 (records a decision in force since June 2026)
- **Deciders:** Heiko Weiß

## Context and problem statement

The browser must not reach the context APIs directly, and it must not hold tokens (ADR-0013). Something has to be the
single public entry point: it routes requests, keeps the session and attaches the access token.

This ADR was written afterwards. It records what the repository does and what other ADRs already rely on; the
options show the alternatives, not a comparison made at the time.

## Decision drivers

- One public origin for the web app and the APIs (ADR-0030).
- The session logic runs in the same process as the routing.
- The team knows .NET; a gateway in another stack adds operating cost.

## Considered options

- **YARP** in an ASP.NET Core host
- A standalone gateway product such as NGINX, Envoy or Kong
- No gateway: the browser calls each API

## Decision

We use **YARP** in `backend/apps/gateway`. It is the only public entry point. Routes and clusters come from
configuration. The same host is the backend for frontend: it runs the OpenID Connect sign-in, keeps the session behind
a cookie and adds the access token to forwarded requests. It holds no business logic.

## Consequences

**Positive**
- Context APIs stay internal, and tokens stay out of the browser.
- Sign-in, routing and forwarding use ordinary ASP.NET Core middleware and tests.

**Negative / trade-offs**
- Every request passes the gateway, so it must be highly available in production.
- Rate limiting, TLS and similar edge concerns must be configured by us or by the hosting platform.

**Related**
- ADR-0013, ADR-0018, ADR-0030
