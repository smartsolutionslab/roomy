# Feature Specification: API Contracts That Match the Behaviour

**Feature Branch:** `fix/api-contracts`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** all three context APIs, `web-http` and `shared-kernel`
**Issues:** #239, #240, #251, #255. Amends specs 011 and 027, ADR-0044 and ADR-0046.

## Problem

1. **The day view advertises paging it does not have (#239).** `GET /reservations?date=` returns
   `{ items, nextCursor }`, but takes no `cursor` and always answers `nextCursor: null`.
2. **Declared errors arrive without a body (#240).** Routes promise an `ErrorResponse`, but an added room that
   cannot be read back is a bare 404, a caller without a subject claim gets a bare 401, and everything the
   framework answers itself has no body (no session, missing role) or a `ProblemDetails` (malformed JSON).
3. **Only two of four cursors reject tampering (#251).** The user and the reservation cursor accept unknown and
   missing members. A missing email becomes a null in the query. In every cursor with a text, a NUL character
   reaches PostgreSQL, which refuses it: a 500.
4. **A never-assigned `Result` fails with a `NullReferenceException` far from its cause (#255)**, and a number of
   small inconsistencies have gathered in the backend.

## Acceptance Scenarios

### Day view (#239)

1. **Given** reservations on a day, **When** `GET /reservations?date=` is called, **Then** the answer is a plain
   JSON array of them, like `/occupancy` and `/rooms`; for a day without reservations it is `[]`.
2. **Given** the OpenAPI document, **Then** the operation declares an array and no `ReservationPage` schema exists.

### Error bodies (#240)

3. **Given** a room was added but is gone when it is read back, **Then** the 404 carries an `ErrorResponse` with
   the code `office.room_not_found`.
4. **Given** a session without a subject claim, **When** `GET /account/me` is called, **Then** the 401 carries an
   `ErrorResponse` with the code `no_subject`.
5. **Given** the framework answers instead of an endpoint (no session, missing role, a body or parameter that
   cannot be read, an unexpected exception), **Then** the status stays as it is and the answer carries an
   `ErrorResponse` with a code named after the status, for example `unauthorized`, `forbidden` or `bad_request`.
   This is the same in every environment and shows no detail of an exception.
6. **Given** an answer that already has a body, **Then** it is not changed.

### Cursors (#251)

7. **Given** a cursor with an unknown, missing or duplicate member, a null where the key has none, or a text with
   a NUL character, **When** a list is paged with it, **Then** the answer is the standard 400 for a malformed
   cursor.
8. **Given** a cursor key that declares a nullable member, **Then** null is a valid value for it.
9. **Given** a cursor a server handed out before this change, **Then** it still works.

### Uninitialized result (#255)

10. **Given** `default(Result)` or `default(Result<T>)`, **When** its error is read or it is matched, **Then** an
    `InvalidOperationException` says that the result was never initialized.

## Requirements

- **FR-001**: Cursor rules MUST live in `CursorCodec` alone, so that every cursor follows them without attributes of
  its own.
- **FR-002**: The body for framework errors MUST be written in one place in the shared API pipeline.
- **FR-003**: Every status with an `ErrorResponse` MUST be declared through `ProducesError`.
- **FR-004**: The OpenAPI documents and the Angular client MUST be regenerated (ADR-0036).
- **FR-005**: Apart from scenario 10, the cleanups of #255 MUST NOT change behaviour.

## Decisions

- **Plain array instead of real paging.** A day is bounded by the capacity of the rooms and is replayed from one
  aggregate, so there is nothing to page. No date range either: the calendar reads the user's own history.
- **A missing office in the room scope of the occupancy keeps its empty name** (#255 asked for an error). Rooms and
  offices arrive as separate events, so a room can be known first; an error would hide its occupancy meanwhile. The
  other read models do the same.
- **The ranked search SQL stays written out twice** (#255). Composing it needs raw SQL with hand-numbered
  parameters; two interpolated statements are longer, but visibly parameterised.
- **The converter of `KeycloakSubjectIdentifier` stays explicit** (#255). The property is nullable; as a pair of
  lambdas it would have to handle a null that EF Core never passes.

## Out of Scope

- Declaring statuses that routes can answer but do not declare yet.
- The gateway's own answers under `/bff`.
