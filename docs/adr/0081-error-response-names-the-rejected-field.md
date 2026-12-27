# 0081. An error response may name the rejected field

- **Status:** Accepted
- **Date:** 2026-12-27
- **Deciders:** Heiko Weiß

## Context and problem statement

A value that the backend refuses at the edge is answered with `bad_request` and a technical English message
(ADR-0046). The answer does not say which field it is about, so a form can only show a general text. This happens in
practice: the browser rule for an email accepts `ada@example`, the backend does not, and the admin who hires reads
"Please check the details and try again." (#274).

## Decision drivers

- The form has to find the field without reading the message.
- Existing callers, and a browser tab that still runs the old SPA, must keep working.
- The domain must not know the names used on the wire.

## Considered options

- **A. An optional `field` in `ErrorResponse`**, set at the endpoint, where the names on the wire are known.
- **B. One code per field**, such as `employee.email_invalid`. Every value object would need its own code, and a
  client a list of all of them.
- **C. `ValidationProblemDetails`** with a list of errors per field. It would bring back a second error body, which
  ADR-0046 removed, and the endpoints stop at the first refused value anyway.
- **D. Only copy the backend rules into the form.** The rules drift apart, which is how the case above came about.

## Decision

We choose **option A**: `{ code, message, field? }`.

- `field` is the name of the property in the JSON body, for example `initialPassword`. It is left out when it is not
  known; it is never `null`.
- The endpoint reads a value with `RequestField.Parse(request.Email, WorkEmail.From)` from `web-http`. If the value is
  refused, the answer names the field. Status, code and message stay as they are.
- A specific code such as `employee.email_taken` does not get a `field`: it already says what is wrong, and the domain
  error behind it does not know the wire.
- An endpoint starts to name its fields when a form needs them. The first one is `POST /employees`.

## Consequences

**Positive**
- The change only adds something. Services and SPA can be deployed in any order: without `field` the form shows the
  general text as before.
- The three OpenAPI documents describe the property, so the generated clients know it.

**Negative / trade-offs**
- Only the first refused field is named.
- Until more endpoints use it, a missing `field` does not mean that the request as a whole was wrong.
- Renaming a property of a request now also changes the value of `field`. The form uses the same name to send it, so
  both change together.
