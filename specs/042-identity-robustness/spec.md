# Feature Specification: Identity Robustness (three small fixes)

**Feature Branch:** `fix/identity-robustness`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** `identity`, and the shared authentication code used by the gateway and every context API
**Issues:** #232, #233, #236

## Problem

1. **A failed Keycloak cleanup leaves no trace (#232).** When assigning roles to a new Keycloak account fails,
   `KeycloakIdentityProvider` deletes the account again but ignores the answer. If the delete fails, an account
   with a working password stays behind and every retry for that email address ends in `email_taken`.
2. **`RegisterUserHandler` does not save (#233).** It adds the user and relies on the transaction that Wolverine
   puts around the consumer. Called any other way, it reports success and stores nothing.
3. **Realm roles are read by two implementations (#236).** The one in the context APIs throws when the
   `realm_access` claim is not valid JSON. Both throw when the claim is valid JSON but not an object, or when a
   role name contains an invalid Unicode escape.

## Acceptance Scenarios

### Failed cleanup (#232)

1. **Given** role assignment failed, **When** Keycloak answers the delete with an error status, **Then** a warning
   with the subject identifier and the status code is logged, and the caller still gets the role-assignment error.
2. **Given** role assignment failed, **When** the delete ends in an exception, **Then** a warning with the subject
   identifier is logged and the exception reaches the caller, as before.
3. **Given** role assignment failed, **When** the delete succeeds, **Then** no warning is logged.

### Explicit save (#233)

4. **Given** the handler is called without Wolverine around it, **When** provisioning succeeds, **Then** the active
   user is in the database.
5. **Given** the save fails, **When** the handler is called, **Then** `UserRegistered` is not published.
6. **Given** a terminal or a transient provisioning failure, **When** the handler is called, **Then** nothing is
   saved, and the outcome stays as it was.
7. **Given** the handler runs in a Wolverine consumer, **When** provisioning succeeds, **Then** one user is stored
   and `UserRegistered` is published once, in the consumer's transaction.

### Realm roles (#236)

8. **Given** a `realm_access` claim with a `roles` array, **When** a token is validated by the gateway or a context
   API, **Then** each role name becomes one role claim.
9. **Given** the claim is absent, empty, not valid JSON, not an object, or has no `roles` array, **When** the token is
   validated, **Then** no role is added and no exception is thrown.
10. **Given** a `roles` array with entries that are blank or not strings, **When** the token is validated, **Then**
    those entries are skipped and the others are kept.
11. **Given** a role name that cannot be decoded, **When** the token is validated, **Then** the claim yields no roles.

## Requirements

- **FR-001**: A failed cleanup MUST be logged as a warning with the subject identifier and, if there is an answer,
  its status code. It MUST NOT contain an email address, a name, a password, a token or the response body.
- **FR-002**: The result of `ProvisionUserAsync` MUST stay the same.
- **FR-003**: `RegisterUserHandler` MUST save through `IUnitOfWork` before it publishes `UserRegistered`.
- **FR-004**: The save MUST use the existing outbox adapter, which leaves the commit to an ambient transaction
  (ADR-0064). The outbox adapter and the generated Wolverine code MUST NOT change.
- **FR-005**: There MUST be one implementation that turns `realm_access` into role claims, in
  `infrastructure-authentication`, used by the gateway and by every context API.
- **FR-006**: A malformed claim MUST yield no roles, never an exception and never a role it does not name.
- **FR-007**: The tests of that implementation MUST be in one suite that runs without Docker.

## Decisions

- **Log the failed cleanup, do not return it.** The issue allows both. The saga treats a failed role assignment as
  temporary and retries; a second error in the result would not change what it does. An operator has to remove
  the account, and the log gives the identifier for that.
- **Save first, then publish.** In a consumer both are in one transaction, so the order does not matter. Without
  one, `IIntegrationEventPublisher` sends at once, so publishing first could announce a user that was never stored.
- **The gateway references `infrastructure-authentication`.** ADR-0045 limited that library to the API hosts; it gets
  an update for this. The library stays free of messaging and EF.

## Out of Scope

- Making save and publish atomic when the handler runs outside a consumer. Nothing does that today; it needs the
  domain-event path of ADR-0037.
- Cleaning up when role assignment ends in an exception instead of an error status (done in spec 050).
- Finding or removing accounts that were orphaned earlier.
