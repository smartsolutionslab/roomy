# Feature Specification: Error Codes Defined in One Place per Context

**Feature Branch:** `refactor/error-codes-per-context`
**Status:** Implemented
**Created:** 2026-06-27, reduced on 2026-12-26 to option B of ADR-0078
**Issue:** #209
**Bounded context:** `attendance`, `organization` and `identity`; no behaviour changes

## Problem

Every error answer carries a `code` that clients match (ADR-0046). In the three contexts, 11 codes are spelled out
where the error arises instead of being defined in an error class. Three strings are written twice in production
code: `not_authorized`, `concurrency_conflict` and `user.not_found`. A typo in one of them breaks a client or the
retry without a compile error.

The first version of this spec renamed every code to `context.reason`. ADR-0078 rejects that: the mixed form causes no
fault, and a rename would break the contract. The ADR lists every code.

## Acceptance Scenarios

1. **Given** the production code of the backend, **When** it is searched for the string of an error code, **Then** the
   string is written once.
2. **Given** a call site in an aggregate, handler, repository or read model, **When** it fails, **Then** it takes the
   error from an error class and does not spell out a code.
3. **Given** any failure, **When** its answer is compared with the one before this change, **Then** code, message and
   HTTP status are the same.

## Requirements

- **FR-001**: The errors of an aggregate MUST be defined in a class next to it: `AttendanceDayErrors`, `OfficeErrors`
  (with `NotFound`), `CompanyErrors` and `UserErrors`.
- **FR-002**: `AttendanceReadModelErrors` MUST define `unknown_employee`, next to `unknown_office` and `unknown_room`.
- **FR-003**: `concurrency_conflict` MUST stay an internal signal of attendance's infrastructure, defined once.
- **FR-004**: No code, message, error kind, OpenAPI document or generated file changes.

## Verification

There are no new tests. The existing ones assert the moved codes with literal strings and pass unchanged. Messages are
moved verbatim, which the diff shows. No test stops someone from writing a literal code again; ADR-0078 leaves that to
review.

## Out of scope

- Renaming a code. A new code follows the form its context already uses.
- `EmployeeErrors`, `IdentityProviderErrorCodes`, `ConcurrentChangeExceptionHandler` and `web-http`: each code there is
  already defined once.
