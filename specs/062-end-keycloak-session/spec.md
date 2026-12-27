# Feature Specification: Signing Out Ends the Session in Keycloak

**Feature Branch:** `fix/end-keycloak-session`; `fix/sign-out-without-session` for #373
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; the gateway (BFF) and the committed realm file
**Issues:** #350, #373. Implements ADR-0080 (option B). Closes the known gap of spec 056.

## Problem

After a sign-out the refresh token of that sign-in still works. The gateway asks for `offline_access`, and Keycloak's
end-session page does not end the offline session that this creates. Roomy never works without the user, so it does not
need such a session.

## Acceptance Scenarios

1. **Given** a signed-in user, **When** they sign out, **Then** Keycloak refuses the refresh token that it accepted
   before.
2. **Given** a user who has signed out, **When** they sign in again, **Then** Keycloak asks for the password.
3. **Given** a signed-in user whose session is lost only in the gateway, for example by a restart, **When** they sign in
   again within the 10 hours, **Then** they get back in without a password.
4. **Given** the same user, **When** they sign out instead, **Then** Keycloak asks them to confirm. Once they have, they
   are led to the return URL, and the next sign-in asks for the password.
5. **Given** no session in the gateway and none in Keycloak, **When** the user signs out, **Then** they are led to the
   return URL without a question.

## Requirements

- **FR-001**: The gateway MUST NOT request `offline_access`, and the realm file MUST NOT allow it to the client
  `roomy-bff`.
- **FR-002**: The realm file MUST limit a sign-in to 10 hours, with and without activity (`ssoSessionIdleTimeout` and
  `ssoSessionMaxLifespan`, both 36000 seconds).
- **FR-003**: A sign-out MUST always lead through Keycloak's end-session page, with the client identifier, also when the
  gateway has no session.

## What users notice

- **10 hours after signing in, the session ends, even while they work.** The next request fails, and the banner of
  spec 059 offers the sign-in, which asks for the password. Input that was not saved is lost.
- **Within the 10 hours, "Sign in" needs no password** as long as the browser stays open and the user has not signed out.
- **Signing out after the gateway has lost the session, for example by a restart, needs one more click.** The ID token
  is lost too, and without it Keycloak asks for a confirmation. Whoever leaves that page without confirming stays
  signed in at Keycloak. A normal sign-out has no extra step.
- **If a sign-out does not reach Keycloak, "Sign in" still needs no password** in that browser until it is closed or the
  10 hours are over. This happens when Keycloak is down. It matters on a shared computer.

## Existing installations

Keycloak imports the realm file only once. In an existing installation an administrator does this by hand in the
realm `roomy`, **in this order**:

1. Before the new gateway is deployed: *Realm settings → Sessions*, set *SSO Session Idle* and *SSO Session Max* to
   10 hours. Otherwise users are signed out after 30 minutes without a request.
2. Deploy the gateway.
3. *Sessions → Action → Sign out all active sessions*, once. This also ends the old offline sessions, which would
   otherwise stay valid for up to 30 days. Everybody has to sign in again.
4. *Clients → roomy-bff → Client scopes*, remove `offline_access`. Not before step 2: Keycloak refuses every sign-in of
   the old gateway without it.

## Out of Scope

- A warning before the 10 hours are over.
