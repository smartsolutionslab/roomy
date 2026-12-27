# Feature Specification: Reliable Employee Provisioning

**Feature Branch:** `fix/employee-provisioning`; `feat/one-employee-per-work-email` for #230;
`fix/employee-hired-version` for #375
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** `organization`, the `Email` rule of `identity`, and the shared messaging setup
**Realizes:** issues #230, #231, #234, #235 and #375. Refines specs 008, 018 and 021; updates ADR-0025 and ADR-0073.

## Problem

1. **A retry can run beside the first attempt (#231).** `RetryProvisioning` raises `EmployeeHired` again while the
   first attempt is still running. The second attempt then reports the email as taken, for an employee whose
   account was created.
2. **Two email rules (#234).** organization accepts whitespace inside an address; identity rejects it with an
   exception. Such a hire is retried, dead-lettered, and the employee stays in *provisioning* for good.
3. **Pointless retries (#235).** A saga reply for an unknown or already finished employee can never succeed, but
   it is retried five times over about two minutes before it is dead-lettered.
4. **One work email can be hired twice (#230).** Nothing checks the email, and the database has no unique index on it.
   The second hire fails later in Keycloak, and every lookup by that email then throws, because it expects one
   employee. An administrator also has no other way to repair a failed hire than to hire the person again.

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

### Hiring with a known email (#230)

7. **Given** an *active* or *provisioning* employee, **When** somebody is hired with the same email in any casing,
   **Then** the API answers 409 `employee.email_taken`, the employee is unchanged, and no `EmployeeHired` is published.
8. **Given** a *failed* employee, **When** somebody is hired with that email, **Then** the API answers like for any
   other hire (202, *Provisioning*) with the identifiers of that employee, who is *provisioning* again with the new
   name and role. One `EmployeeHired` with these values and the new initial password is published.
9. **Given** a hire failed because Keycloak rejected the password, **When** the person is hired again with a valid
   one, **Then** they become *active*, can sign in, and are listed with the new name in attendance.
10. **Given** two hires with one new email that both passed the check, **When** both are saved, **Then** one is
    accepted and the other gets the 409 of scenario 7.
11. **Given** two hires with the email of one *failed* employee at the same time, **Then** one is accepted, the other
    gets 409 `concurrent_change`, and only one `EmployeeHired` is published.
12. **Given** a violation of any other unique constraint, **Then** it is not reported as a taken email.
13. **Given** the API answers `employee.email_taken`, **Then** the hire page says that an employee with this email
    exists, in German or English, and keeps the entered details.

### The name in attendance (#375)

14. **Given** a failed employee who was hired again with a corrected name, **When** attendance receives the first
    `EmployeeHired` after the second, **Then** it keeps the corrected name.
15. **Given** both messages are processed at the same moment, **Then** the later write fails, is retried, and the
    corrected name stays.
16. **Given** an `EmployeeHired` sent before the event had a version, **When** attendance receives it, **Then** it is
    accepted and counts as version 0.

## Requirements

- **FR-001**: `RetryProvisioning` MUST only work from *failed*.
- **FR-002**: The startup recovery of spec 021 MUST use an operation of its own that only works from *provisioning*.
- **FR-003**: Both contexts MUST use the same email rule: exactly one `@`, something before it, no whitespace, and a
  domain of at least two non-empty parts separated by single dots. The value is trimmed and lower-cased.
- **FR-004**: A consumer MUST report a failure that no retry can fix as `TerminalConsumerFailureException`, chosen by
  error code. An unknown code MUST count as temporary.
- **FR-005**: A work email MUST belong to at most one employee, enforced by a unique index. A violation of that index
  MUST be recognized by the name of the index and answered like scenario 7.
- **FR-006**: Hiring MUST use a *failed* employee with the same email again. The employee decides whether that is
  possible, takes over the new name and role, and requests provisioning through `RetryProvisioning`.
- **FR-007**: The provisioning state MUST be a concurrency token, so that two overlapping changes of it cannot both
  succeed.
- **FR-008**: The hire endpoint MUST document the 409 in the OpenAPI document.
- **FR-009**: `EmployeeHired` MUST carry the version of the name (ADR-0076). It starts at 0, and every hire of the same
  employee again MUST raise it. Attendance MUST ignore a lower version.

## Decisions

- **Recovery at startup stays possible while an attempt may still run.** After a lost message, a stuck administrator
  looks the same as one whose attempt is still running. Refusing would lock the only administrator out, so this one path keeps
  asking again. If the first attempt did succeed, the late "email taken" reply is refused by the *active* employee
  and dead-lettered. If the replies arrive in the other order, the administrator can sign in but is shown as *failed*;
  this existed before and needs identity to recognize a repeated request (out of scope in spec 021).
- **Aligned rules, no shared type.** Each context keeps its own value object (ADR-0031). One list of examples, compiled
  into both unit test projects, pins that they agree. Two dots in a row, which both accepted, are now rejected too;
  Keycloak refuses such an address anyway.
- **Hiring again repairs a failed hire** (decided by the maintainer). It needs no new endpoint or button. The new
  values replace the old ones, because something in the form was usually wrong. They are safe to replace: a failed
  employee normally has no account yet.
- **An employee who is still *provisioning* stays a conflict.** A running attempt cannot be told from a lost one, and a
  second attempt beside it causes problem 1.
- **The seeded administrator is an employee like any other.** If its provisioning failed, hiring with its email uses it
  again with the submitted values, including the role. If the service restarts before that attempt has finished, the
  seeder requests provisioning again with the configured password, as before.
- **Case.** `WorkEmail` lower-cases every address, so a plain unique index is enough.

## The second attempt in the other services

- **identity** sees a new message, so its inbox does not drop it. The first attempt stored no `User`, so the same
  `UserId` can be registered. After a rejected password Keycloak has no account either.
- **An account that is left over in Keycloak keeps failing.** If identity stops after Keycloak created the account and
  before it committed, the repeated message reports the email as taken. Hiring again gives the same result until
  somebody removes that account in Keycloak. The same holds for an account that was created by hand.
- **attendance** updates the name in its copy; the identifiers stay the same. The event carries a version of the name, so
  the first event cannot bring the old name back when it arrives late.

## Deployment

The migration fails with the error of the database if the `employees` table holds an email twice. It deletes and
changes nothing. This lists the affected rows in the organization database:

```sql
SELECT email, identifier, user_identifier, name, state, failure_reason
FROM employees
WHERE email IN (SELECT email FROM employees GROUP BY email HAVING count(*) > 1)
ORDER BY email, state;
```

At most one of the rows with one email has a usable account. Clean them up before deploying:

1. Wait until no row of that email is *Provisioning*. If one stays so because identity's message is in the error
   queue, treat it like a *Failed* one and do not replay that message.
2. Look up the account in the identity database: `SELECT identifier FROM users WHERE email = '…';`
3. **Keep the row whose `user_identifier` is that value**, whatever its state. This is normally the *Active* one. It
   can be a *Failed* one, if the replies arrived in the wrong order. Never remove an *Active* row.
4. A *Failed* row whose `user_identifier` is not in `users` has no usable account and is safe to remove. If no row has an
   account, keep one *Failed* row; the person can then be hired again.
5. Attendance has a copy of every hired employee. Remove the row with the same `employee_id` from its `employees`
   table too, or the person stays in the list there twice. If an administrator reserved a place for the removed
   employee, cancel that reservation in the application first (`reservations.employee_id`).

## Out of Scope

- Repairing an employee who stays *provisioning* because identity's message is in the error queue. Hiring again is
  refused for them; see the follow-up in ADR-0073.
- Finding out in identity that a provisioning request was already carried out.
- Failures in identity's `EmployeeHiredConsumer`: what cannot succeed there is already answered with
  `UserProvisioningFailed` (ADR-0073).
