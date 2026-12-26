# Feature Specification: An Open Page Notices That the Session Has Ended

**Feature Branch:** `fix/session-ended`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; the gateway, the web app shell and the `shared` data-access library
**Issues:** #353. Refines specs 005 (401 during a session) and 043 (session states).

## Problem

The app asks for the session once, at the start. When it ends later, for example because the gateway restarted or
Keycloak no longer renews the token, every request fails with the general error text of the page. Nothing says why, and
only a reload helps.

The app could not have known either. The gateway answered an API request without a session with a redirect to Keycloak,
which the browser blocks as a cross-origin request. The app then saw a request without a status, the same as with no
network. The issue assumed a 401.

## Acceptance Scenarios

1. **Given** a signed-in user, **When** an API request answers 401, **Then** a banner in the shell says that the session
   has ended and that unsaved input is lost by signing in, and offers a sign-in link. The page stays as it is, with the
   text typed into it.
2. **Given** the banner, **Then** the return URL of its link is the page the user is on, with its query, also after they
   move to another page.
3. **Given** several requests that answer 401, **Then** there is one banner, announced once.
4. **Given** a request that answers 401, **Then** the page still receives the error and shows its own message.
5. **Given** a 403 or any other failure, **Then** there is no banner.
6. **Given** the 401 of `/bff/user` at the start, **Then** the user is signed out as before, without a banner.
7. **Given** a translation file that answers 401, **Then** there is no banner.
8. **Given** the banner appears, **Then** a screen reader announces it and the focus stays where it was.
9. **Given** no session, **When** an API route of the gateway is requested, **Then** the answer is 401 without a redirect.
10. **Given** no session, **When** the user signs out, for example on a page whose session has ended, **Then** the browser
    goes to the return URL, or to `/` if that is not within the own origin.

## Requirements

- **FR-001**: One HTTP interceptor MUST report a 401 to `SessionService` and MUST pass the error on unchanged.
- **FR-002**: `SessionService` MUST count a 401 as an ended session only while a user is signed in.
- **FR-003**: `currentUser` MUST keep its value when the session ends. Clearing it would replace the shell, and with it
  the page and the typed text.
- **FR-004**: The banner MUST have German and English texts and use existing colour tokens in both themes.
- **FR-005**: Only `/bff/login` MUST lead to the sign-in of Keycloak. Every other request without a session that needs
  one MUST be answered with 401.

## Decisions

- **No automatic redirect.** It would discard typed text without a warning. The user chooses when to sign in.
- **The page keeps its own error message.** The banner explains the cause; the page says what did not work. Hiding the
  page's message would need a change in every page.
- **The banner stays until the user signs in**, which loads the app anew. It has no close button, because nothing works
  without a session. After a sign-in in another tab it stays too; its link then leads straight back to the page.
- **A polite status, not an alert.** The page's error is often an alert already, and the banner should not interrupt it.
  The status region exists from the start, because screen readers do not reliably announce a region that is added
  together with its text.
- **In the sticky top bar of the signed-in shell**, on a row of its own. It is visible at any scroll position and covers
  nothing.
- The interceptor lives in `shared/data-access` next to the session service; the app wires it.
- **Signing out without a session is a redirect, not a 401.** The sign-out is a form post, so a 401 would be an empty
  error page.

## Out of Scope

- Keeping typed text across the sign-in.
- Noticing the end of the session before the next request.
- Ending the session at Keycloak when the gateway no longer has one. It has lost the token that this needs.
  Since spec 062 the next sign-in in that browser can then work without a password.
