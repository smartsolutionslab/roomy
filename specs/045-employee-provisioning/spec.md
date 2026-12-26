# Feature Specification: Reliable Employee Provisioning

**Feature Branch:** `fix/employee-provisioning`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** `organization`, the `Email` rule of `identity`, and the shared messaging setup
**Realizes:** issues #231, #234 and #235. Refines spec 021; updates ADR-0073.

## Problem

1. **A retry can run beside the first attempt (#231).** `RetryProvisioning` raises `EmployeeHired` again while the
   first attempt is still running. The second attempt then reports the email as taken, for an employee whose
   account was created.
2. **Two email rules (#234).** organization accepts whitespace inside an address; identity rejects it with an
   exception. Such a hire is retried, dead-lettered, and the employee stays in *provisioning* for good.
3. **Pointless retries (#235).** A saga reply for an unknown or already finished employee can never succeed, but
   it is retried five times over about two minutes before it is dead-lettered.

## Acceptance Scenarios

### Retry (#231)

1. **Given** a *failed* employee, **When** provisioning is retried, **Then** the employee is *provisioning* again and
   one `EmployeeHired` is raised.
2. **Given** a *provisioning* or an *active* employee, **When** provisioning is retried, **Then** the result is the
   conflict `employee.not_failed`, and nothing is raised or saved.
3. **Given** the seeded administrator is still *provisioning* when the service starts, **Then** provisioning is
   requested again (spec 021, FR-002). **Given** *failed*, it is retried. **Given** *active*, nothing happens.

### Email rule (#234)

4. **Given** the shared list of addresses, **When** organization and identity read them, **Then** both accept the
   same ones with the same normalized value, and both reject the others.

### Consumer failures (#235)

5. **Given** `UserRegistered` or `UserProvisioningFailed` for an unknown employee, or one whose state is final,
   **When** it is consumed, **Then** it is in the error queue after one attempt.
6. **Given** any other failure, **When** a message is consumed, **Then** it is retried with the cooldown of ADR-0073.

## Requirements

- **FR-001**: `RetryProvisioning` MUST only work from *failed*.
- **FR-002**: The startup recovery of spec 021 MUST use an operation of its own that only works from *provisioning*.
- **FR-003**: Both contexts MUST use the same email rule: exactly one `@`, something before it, no whitespace, and a
  domain of at least two non-empty parts separated by single dots. The value is trimmed and lower-cased.
- **FR-004**: A consumer MUST report a failure that no retry can fix as `TerminalConsumerFailureException`, chosen by
  error code. An unknown code MUST count as temporary.

## Decisions

- **Recovery at startup stays possible while an attempt may still run.** After a lost message, a stuck administrator
  looks the same as one whose attempt is still running. Refusing would lock the only administrator out, so this one path keeps
  asking again. If the first attempt did succeed, the late "email taken" reply is refused by the *active* employee
  and dead-lettered. If the replies arrive in the other order, the administrator can sign in but is shown as *failed*;
  this existed before and needs identity to recognize a repeated request (out of scope in spec 021).
- **Aligned rules, no shared type.** Each context keeps its own value object (ADR-0031). One list of examples, compiled
  into both unit test projects, pins that they agree. Two dots in a row, which both accepted, are now rejected too;
  Keycloak refuses such an address anyway.

## Out of Scope

- Allowing a work email only once (#230). Two hires with one email are still both stored.
- Finding out in identity that a provisioning request was already carried out.
- Failures in identity's `EmployeeHiredConsumer`: what cannot succeed there is already answered with
  `UserProvisioningFailed` (ADR-0073).
