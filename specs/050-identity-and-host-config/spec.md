# Feature Specification: Identity Adapter and Host Configuration Cleanup

**Feature Branch:** `fix/identity-and-host-config`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** `identity`, the configuration of all API hosts, `apphost` and `dev-seeder`
**Issues:** #241, #242, #252, #254

## Problem

1. **Keycloak adapter (#242).** Every call requests a new admin token, although a token is valid for a minute. Role
   names and error codes are repeated as strings in several places; a renamed error code would turn a final failure
   into endless retries. An unexpected answer from Keycloak ends in an exception instead of a `provider_error`. If
   the role assignment ends in an exception, the new account is not removed, so every retry reports `email_taken`.
2. **Credentials in code (#241).** The BFF client secret is a literal in `AppHost.cs`, next to two other credential
   defaults. The dev seeder uses a password from its source code when none is configured.
3. **Host drift (#252).** Only `attendance-api` can start without a broker. Its time zone is read past the options
   type, and the Keycloak address and realm are read by two implementations.
4. **A state nobody reaches (#254).** `UserStatus.Provisioning` exists only between two adjacent statements. No such
   user was ever saved, but the API, the client and the UI all handle it.

## Acceptance Scenarios

### Keycloak adapter (#242)

1. **Given** a valid admin token, **When** several accounts are provisioned, also at the same time, **Then** Keycloak
   gets one token request.
2. **Given** a token that expires within ten seconds, **When** the adapter needs one, **Then** it requests a new one.
3. **Given** Keycloak answers 401 to a request, **When** the adapter sees it, **Then** it requests one new token and
   repeats the request once. **Given** the second answer is also 401, **Then** the result is `provider_error`.
4. **Given** a token request that fails, a body that is not the expected JSON, or a missing or unusable `Location`
   header, **When** the adapter reads the answer, **Then** the result is `provider_error`, not an exception.
5. **Given** the account was created, **When** the role assignment ends in an exception or the caller cancels,
   **Then** the adapter tries to remove the account and the caller gets the original exception.
6. **Given** blank admin credentials, **When** the adapter is registered, **Then** the registration fails.

### Credentials (#241)

7. **Given** a local start without any setup, **When** the AppHost runs in Development, **Then** gateway and Keycloak
   use the same client secret, with the same value as before.
8. **Given** the parameter `bff-client-secret` is set, **When** Keycloak imports the realm, **Then** both use that value.
9. **Given** `Seed:EmployeePassword` is missing, **When** the seeder starts, **Then** it stops and names the setting.

### Hosts (#252)

10. **Given** `Messaging:Enabled` is `false`, **When** any of the three API hosts starts in Development, **Then** it
    starts without a broker. **Given** the setting is absent, **Then** messaging is on.
11. **Given** messaging is off, **When** something is to be published or saved with its events, **Then** it fails
    with a message that names the setting. Nothing is dropped silently.
12. **Given** an unknown `Attendance:TimeZone`, **When** `attendance-api` starts, **Then** it fails at startup (spec 015).

### User lifecycle (#254)

13. **Given** a Keycloak account with its roles, **When** the user is registered, **Then** the user is active and
    linked to it. A user without a Keycloak subject cannot be created or stored.

## Requirements

- **FR-001**: The token cache MUST outlive the adapter, which is created per use, and MUST be safe for parallel use.
- **FR-002**: Tokens and credentials MUST NOT be logged and MUST NOT be part of an error.
- **FR-003**: A 401 for an old token MUST NOT discard a newer one that another request already fetched.
- **FR-004**: Role names and provider error codes MUST each be defined once.
- **FR-005**: `AppHost.cs` and `dev-seeder` MUST NOT contain a credential literal. The local defaults are in the
  AppHost's `appsettings.Development.json`.
- **FR-006**: The three API hosts MUST use one rule for whether messaging is on.
- **FR-007**: The Keycloak address and realm MUST be read by `ReadKeycloak` only.

## Decisions

- **Cache the token, not the roles.** The acceptance criteria name only the token. A cached role identifier would go
  stale when the realm is imported again.
- **Cleanup ignores the caller's cancellation.** Otherwise a cancelled call would always leave the account behind. The
  timeout of the `HttpClient` limits it.
- **An account without a usable `Location` cannot be removed.** Its identifier is unknown, so a warning with the Roomy
  user identifier is logged.
- **The realm import reads the secret from `ROOMY_BFF_CLIENT_SECRET`.** Keycloak replaces the placeholder when it
  imports. An existing realm is not imported again, so a changed secret needs a new Keycloak volume or the same
  change in Keycloak.
- **Messaging off means refused, not ignored.** identity and organization need the publishing ports to start. They get
  an implementation that throws. The seeding at organization's startup publishes, so it is off as well.
- **`RoomyRoles` moves to `infrastructure-authentication`.** The adapter needs it and must not depend on `web-http`.
- **Collapse the lifecycle, keep the status.** `Register` takes the Keycloak subject. `Active` stays the only status,
  because spec 005 shows it in the account list and a later deactivation would extend it. The wire format stays the
  same, except that granting administrator no longer documents a 422 (`user.not_active`).

## Out of Scope

- Using a service account instead of the admin password.
- Finding accounts that were orphaned earlier.
- Removing the status from the API and the account list, which now always shows the same value.
