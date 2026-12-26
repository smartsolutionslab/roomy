# 0078. Keep the error codes as they are and define them in one place per context

- **Status:** Proposed
- **Date:** 2026-12-26
- **Deciders:** Heiko Weiß

> **To decide:** keep every code string and only move the scattered ones into error classes? **Yes** closes #209 with
> option B below. **No** means option A: one `context.reason` scheme and a rename of every code.

## Context and problem statement

Every error answer carries `{ code, message }` (ADR-0046). The codes follow no common form: attendance sends
`room_full`, organization `office.name_taken`, identity both `user.not_found` and `provider_error`. Issue #209 and
spec 034 ask for one scheme, `context.reason`, for all of them.

Checked in the code today (tables at the end):

- The backend defines **27 codes**, plus the codes that `web-http` derives from an HTTP status (`unauthorized`,
  `forbidden`, …). In the three contexts, 11 codes are spelled out where the error arises instead of being defined in
  an error class.
- Three strings are written twice in production code: `not_authorized`, `concurrency_conflict` and `user.not_found`.
- The Angular app matches **10 codes in 4 files**. No page looks at a prefix: each one calls a single context and
  compares whole codes.
- No code has two meanings. OpenAPI describes `code` as a plain string, without a list of values or examples.
- Codes do not travel in integration events. `UserProvisioningFailed` carries an enum.

Spec 034 is out of date. Its table lists `not_owner` and `user.not_active`, which no longer exist, and misses
`employee.not_failed`, `provider_error`, `concurrent_change`, `bad_request` and the status-derived codes.

## Decision drivers

- The code is a contract: a changed string breaks a client without a compile error.
- API hosts and the SPA are deployed separately (ADR-0014), and an open browser tab keeps the old SPA.
- Simplicity first: a change has to remove a problem somebody has.

## Considered options

- **A. One scheme, `context.reason`.** Rename every code, one catalog per context, and a test that enforces the form.
- **B. Keep the strings, centralize per context.** No call site spells out a code; nothing changes on the wire.
- **C. Do nothing.**

| | A. One scheme | B. Centralize only | C. Nothing |
|---|---|---|---|
| Codes that change on the wire | all 27, plus the status-derived ones | none | none |
| Production files | about 20 backend, 4 Angular | 14 backend | none |
| Tests to change | about 90 lines in 31 backend files, 23 lines in 7 Angular specs | none expected | none |
| During a rollout | an old tab shows the generic error text until it is reloaded | no effect | no effect |
| A typo in a repeated code | cannot happen | cannot happen | can happen in three places |
| The codes look alike | yes | no | no |

## Decision

We propose **option B**. The mixed form is untidy, but it causes no fault: nothing routes by prefix, and there is no
collision a prefix would prevent. The real weakness is the scattered string, and B removes it without touching the
contract.

- An error lives in a class next to its aggregate, as `OfficeErrors` and `EmployeeErrors` already do. Attendance gets
  `AttendanceDayErrors`; `AttendanceReadModelErrors` takes over `unknown_employee`; organization gets
  `OfficeErrors.NotFound` and `CompanyErrors`; identity gets `UserErrors`.
- `concurrency_conflict` stays an internal signal of attendance's infrastructure, defined once.
- `web-http`, `IdentityProviderErrorCodes` and `ConcurrentChangeExceptionHandler` stay as they are: each code there is
  already defined once.
- A new code follows the form its context already uses. An existing code is not renamed.

## Consequences

**Positive**
- Each context's codes can be read in a few small classes, and no repeated string can drift.
- No contract change, no coordinated release. The existing tests prove that the strings stayed the same.

**Negative / trade-offs**
- **Two forms remain for good.** This is the strongest argument against B: today the SPA is the only client, so a
  rename will never be cheaper. If other programs are to consume the errors, for example through the MCP server
  (ADR-0023), choose A now rather than later.
- No test stops someone from writing a literal code again; that stays a matter for review.

**Follow-ups**
- On **yes**: reduce spec 034 to option B, then implement it (one small pull request).
- On **no**: bring the table of spec 034 up to date with the one below, then rename backend, SPA and tests in one
  pull request.

## Every code the backend sends today

The last column is the code under option A. "Not over HTTP" means that no endpoint returns it today.
Paths are relative to `backend/libs/<context>` unless they start with `apps/`.

| Code today | Context | File | HTTP | Under option A |
|---|---|---|---|---|
| `not_bookable` | attendance | `domain/AttendanceDays/AttendanceDay.cs` | 422 | `attendance.not_bookable` |
| `already_reserved_today` | attendance | `domain/AttendanceDays/AttendanceDay.cs` | 409 | `attendance.already_reserved_today` |
| `room_full` | attendance | `domain/AttendanceDays/AttendanceDay.cs` | 409 | `attendance.room_full` |
| `reservation_not_found` | attendance | `domain/AttendanceDays/AttendanceDay.cs` | 404 | `attendance.reservation_not_found` |
| `past_immutable` | attendance | `domain/AttendanceDays/AttendanceDay.cs` | 422 | `attendance.past_immutable` |
| `not_authorized` | attendance | `application/Commands/Handlers/ReservePlaceHandler.cs`, `…/CancelReservationHandler.cs` | 403 | `attendance.not_authorized` |
| `unknown_office` | attendance | `infrastructure/ReadModels/AttendanceReadModelErrors.cs` | 404 | `attendance.unknown_office` |
| `unknown_room` | attendance | `infrastructure/ReadModels/AttendanceReadModelErrors.cs` | 404 | `attendance.unknown_room` |
| `unknown_employee` | attendance | `infrastructure/ReadModels/Employees/EmployeeDirectory.cs` | 404 | `attendance.unknown_employee` |
| `concurrency_conflict` | attendance | `infrastructure/Persistence/AttendanceDayRepository.cs`, `…/OptimisticWrite.cs` | not over HTTP (starts a retry) | `attendance.concurrency_conflict` |
| `concurrency_retry_exhausted` | attendance | `infrastructure/Persistence/OptimisticWrite.cs` | 409 | `attendance.concurrency_retry_exhausted` |
| `office.name_taken` | organization | `domain/Offices/OfficeErrors.cs` | 409 | `organization.office_name_taken` |
| `office.room_name_taken` | organization | `domain/Offices/OfficeErrors.cs` | 409 | `organization.room_name_taken` |
| `office.room_not_found` | organization | `domain/Offices/OfficeErrors.cs` | 404 | `organization.room_not_found` |
| `office.not_found` | organization | `infrastructure/Persistence/OfficeRepository.cs` | 404 | `organization.office_not_found` |
| `employee.not_found` | organization | `domain/Employees/EmployeeErrors.cs` | not over HTTP (messages, seeding) | `organization.employee_not_found` |
| `employee.terminal` | organization | `domain/Employees/EmployeeErrors.cs` | not over HTTP (messages, seeding) | `organization.employee_terminal` |
| `employee.not_failed` | organization | `domain/Employees/EmployeeErrors.cs` | not over HTTP (seeding) | `organization.employee_not_failed` |
| `company.not_seeded` | organization | `infrastructure/Persistence/CompanyRepository.cs` | 404 | `organization.company_not_seeded` |
| `concurrent_change` | organization | `apps/organization-api/ConcurrentChangeExceptionHandler.cs` | 409 | `organization.concurrent_change` |
| `user.not_found` | identity | `infrastructure/Persistence/UserRepository.cs` (twice) | 404 | `identity.user_not_found` |
| `email_taken` | identity | `application/Ports/IdentityProviderErrorCodes.cs` | not over HTTP (becomes an enum value) | `identity.email_taken` |
| `password_rejected` | identity | `application/Ports/IdentityProviderErrorCodes.cs` | not over HTTP (becomes an enum value) | `identity.password_rejected` |
| `provider_error` | identity | `application/Ports/IdentityProviderErrorCodes.cs` | 500 (grant administrator) | `identity.provider_error` |
| `no_subject` | shared edge | `web-http/src/CurrentUser.cs` | 401 | `auth.no_subject` |
| `no_user_id` | shared edge | `web-http/src/CurrentUser.cs` | 401 | `auth.no_user_id` |
| `bad_request` | shared edge | `web-http/src/ArgumentExceptionHandler.cs`, also derived from the status | 400 | `http.bad_request` |
| `unauthorized`, `forbidden`, `internal_server_error` and any other error status without a body | shared edge | `web-http/src/ErrorResponseWriter.cs` | the status itself | `http.<status>` |

The branch `feat/unique-work-email`, not merged yet, adds `employee.email_taken` to `EmployeeErrors`. Spec 034 has no
prefix for the status-derived codes; `http.` is a suggestion.

## Every place in the Angular app that matches a code

Paths are relative to `frontend/libs`. Both `errorCode` helpers (`attendance/api`, `organization/api`) only read the
field.

| File | Codes |
|---|---|
| `attendance/feature/src/lib/reserve/reserve-page.ts` | `room_full`, `already_reserved_today`, `not_bookable`, `unknown_room`, `concurrency_retry_exhausted` |
| `attendance/feature/src/lib/cancel-error-key.ts` | `past_immutable` |
| `attendance/feature/src/lib/occupancy/occupancy-load.ts` | `unknown_office`, `unknown_room` |
| `organization/feature/src/lib/offices/offices-page.ts` | `office.name_taken`, `office.room_name_taken`, `concurrent_change` |

The office, hire and session code also looks at the HTTP status (404, 400 and 401), which no option changes.
