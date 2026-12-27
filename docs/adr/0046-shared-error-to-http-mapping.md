# 0046. One shared domain-Error → HTTP mapping at the API edge

- **Status:** Accepted
- **Date:** 2026-06-10
- **Deciders:** Heiko Weiß

## Context and problem statement

Every context API turns a domain `Error`/`Result` failure into an HTTP response, but the three hosts did it
differently:

- **Attendance** had a complete, correct mapper (`ErrorResults.ToHttpResult`): `Validation→422`, `NotFound→404`,
  `Conflict→409`, `Forbidden→403`, `Unauthorized→401`, else `500`, with body `{ code, message }`.
- **Organization** (`OfficeEndpoints.MapError`) mapped only `NotFound→404` (empty body) and `Conflict→409`
  (plain-text message), and **everything else — including `Validation` — fell through to `Results.Problem` →
  500**, with no `{code,message}` body.
- **Identity** mapped inline: `grant-administrator` on a not-yet-activated account returns
  `Error.Validation("user.not_active", …)`, which the endpoint mapped to `Results.Problem` → **500**, when the
  client error is **422**. Its 404s returned an empty body and its 400 used ProblemDetails.

So the same domain error kind produced different status codes and different bodies depending on the service —
and one was an outright bug (a client validation error surfaced as a 500).

## Decision

Introduce **`backend/libs/web-http`** (`SmartSolutionsLab.Roomy.Web.Http`) holding the single mapping, extracted from
attendance's (the correct one):

- `Error.ToHttpResult()` — the kind→status table above, body always `ErrorResponse(code, message)`.
- `Error.ToBadRequest()` — a 400 with the same `{code,message}` body, for request-shape validation (a malformed
  cursor/limit) that is not a domain rule.
- public `ErrorResponse(string Code, string Message)`.

All three hosts reference it and call `ToHttpResult()`/`ToBadRequest()` for their domain-error responses; the
per-host mappers (`MapError`, the inline `Results.Problem`/`Results.NotFound()`/`Results.Conflict`) are deleted.
The lib depends only on shared-kernel + ASP.NET and carries no `Domain/Application/Infrastructure` namespace
segment, so the architecture layer rules never select it. Request-shape `400`s that are not built from an
`Error` (organization's `Results.BadRequest("An office requires …")`) stay as-is.

## Consequences

**Positive**
- One definition of the error contract; the same domain error kind now yields the same status + `{code,message}`
  body across all three services. The **identity `user.not_active` 500→422 bug is fixed** (a regression test was
  added first). Organization's 404/409 now carry the `{code,message}` body.
- New error kinds map correctly everywhere for free.

**Negative / trade-offs**
- The behaviour fix shipped first with the OpenAPI metadata unchanged, so a separate follow-up aligns the specs
  to match: every `404`/`409`/`422` response (which always carries an `ErrorResponse` body) now declares
  `.Produces<ErrorResponse>(status)`, the three committed specs were re-emitted, and the typed Angular clients
  were regenerated (a new `ErrorResponse` model). The `400`/`401`/`403` responses keep `ProducesProblem`
  deliberately: those are either an auth-policy challenge (no `ErrorResponse` body) or organization's
  request-shape `400` (a plain string, not an `Error`), so declaring `ErrorResponse` there would be inaccurate —
  reconciling them would mean changing those response bodies, a separate decision.

## Notes
Third slice of the backend de-duplication pass (after the test-support lib and the shared Keycloak auth lib /
ADR-0045). Behaviour change is intentional and limited to the error status/body; no use-case logic changed.

## Amendment (2026-12-26): errors of the framework carry the same body

The answers ASP.NET Core gives by itself had no body (no session, missing role) or a `ProblemDetails` (malformed
JSON, unexpected exception), so a route could not truthfully declare an `ErrorResponse` for its `401`, its policy
`403` or its `400`. `web-http` now registers its own `IProblemDetailsWriter` and `UseStatusCodePages`, so each of
these answers carries `{ code, message }`, taken from the status: `unauthorized`, `forbidden`, `bad_request`,
`internal_server_error`. Status and headers stay as they are, and so does an answer that has a body. No API sends a
`ProblemDetails` any more (spec 051, issue #240).

## Amendment (2026-12-27): the body may name a field

The body gets an optional third property, `field`, for a refused value of the request (ADR-0081).
