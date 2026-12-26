# Feature Specification: The gateway sign-in tested against a real Keycloak

**Feature Branch:** `test/gateway-login`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; the gateway (BFF), test code only
**Issues:** #73. Verifies the behaviour of specs 001 (sign-in, sign-out) and 005 (return URL) and of ADR-0013.

## Problem

The gateway tests replace either Keycloak or the sign-in. Nothing proves that the gateway, the committed realm file and
a real Keycloak work together: a wrong redirect address, scope, role mapper or cookie setting is only noticed by hand.

## Acceptance Scenarios

1. **Given** no session, **When** the browser calls `/bff/user`, **Then** the answer is 401.
2. **Given** no session, **When** a user opens `/bff/login`, signs in on Keycloak's form and Keycloak posts the result
   back, **Then** the gateway sets the session cookie: named `__Host-…`, `Secure`, `HttpOnly`, `SameSite=Lax`,
   `Path=/` and without a domain.
3. **Given** a signed-in user, **When** the browser calls `/bff/user`, **Then** the answer holds the user name and the
   realm roles as a flat list, and nothing else. An employee is not listed as administrator.
4. **Given** a return URL within the own origin, **Then** the sign-in ends there; `//host` leads to `/`.
5. **Given** a complete sign-in, **Then** no answer of the gateway (address, headers, cookies, body) contains the
   access token, the refresh token or the ID token that Keycloak issued.
6. **Given** a signed-in user, **When** the browser posts to `/bff/logout`, **Then** the session cookie is removed, the
   old cookie value is worthless, and the browser is sent to Keycloak's end-session address and from there back to the
   gateway.

## Decisions

- **No browser and no open port.** The gateway runs in-process (`WebApplicationFactory`) under
  `https://localhost:7443`, the address that the realm file allows. The test follows the redirects and posts the forms
  itself. As in a browser, a `Secure` cookie also goes to `http://localhost`, where Keycloak listens. The rules of
  `SameSite` are not simulated; the test checks the attribute.
- **Keycloak comes from the existing test AppHost** `Roomy.Identity.KeycloakTestAppHost`, which imports the committed
  realm file. The test adds only the client secret. A Testcontainers package would be a second way to start the same
  container.
- **The tokens are the real ones.** The test reads them where the gateway receives them, so scenario 5 does not depend
  on what a token looks like.
- **The end-session address carries the ID token** as `id_token_hint`. The OpenID Connect standard intends this, and
  Keycloak would otherwise ask the user to confirm. ADR-0013 keeps access and refresh tokens from the browser, and
  the test checks that this address contains neither.
- **CI shard `identity-integration`.** It already pulls the Keycloak image, so the cost is one container start.
- **Without Docker the tests fail**, like every other integration test here (issue #73 allowed a skip). A skipped test
  would let CI pass without the check. When Keycloak does not start in time, the message names Docker.

## Known gap (closed)

Signing out did not end the user's session in Keycloak, because the gateway asked for `offline_access`. Spec 062 closes
the gap and adds the tests for it here.

## Out of scope

- The refresh of an expired access token, and calls through the gateway to the APIs.
- The SPA; the Playwright journeys cover it.
