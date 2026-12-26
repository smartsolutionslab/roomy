# 0080. End the Keycloak session at sign-out by no longer requesting offline access

- **Status:** Proposed
- **Date:** 2026-12-26
- **Deciders:** Heiko Weiß

> **To decide:** stop requesting `offline_access`, and let a sign-in last one working day (10 hours)? **Yes** closes
> #350 with option B below. **No** means option A: keep today's long sessions and revoke the refresh token at sign-out.

## Context and problem statement

Signing out ends the gateway's session but not the one in Keycloak (#350). The gateway requests the scope
`offline_access`. Keycloak then keeps an *offline* session, which is made for programs that work without the user, and
its end-session page does not end it. The refresh token stays valid, and the sessions pile up.

Nothing in Roomy works without the user: the gateway uses the refresh token only while it handles a request
(`BffTokenRefresher`). The question is how a sign-out ends the Keycloak session, and how long a sign-in may last.

**How it works today** (code, Keycloak 26.8 documentation and source; sources at the end)

- The browser holds a cookie without an expiry date, so it normally goes when the browser is closed. The session
  behind it, tokens included, is only in the gateway's memory (`MemoryTicketStore`). It ends after 14 days without
  use, the ASP.NET Core default.
- An access token lasts 5 minutes. When it is about to expire, the next request fetches a new one.
- The committed realm file sets no session times, so Keycloak's defaults apply:

| Keycloak setting | Default | Applies to |
|---|---|---|
| SSO Session Idle | 30 minutes | normal sessions (option B) |
| SSO Session Max | 10 hours | normal sessions (option B) |
| Offline Session Idle | 30 days | offline sessions (today, option A) |
| Offline Session Max | 60 days, but switched off | offline sessions (today, option A) |

- With `offline_access`, Keycloak removes the browser's normal session right after the sign-in. So there is no single
  sign-on session today: whoever loses the gateway session has to type the password again.
- Closing the browser or restarting the gateway loses the refresh token without a sign-out. That offline session then
  stays in Keycloak for 30 days.

## Decision drivers

- After a sign-out, the refresh token of that sign-in must be refused (#350).
- Users should not have to sign in several times a day.
- Little code of our own in the security path (ADR-0013).

## Considered options

- **A. Revoke the refresh token at sign-out.** The gateway calls Keycloak's revocation endpoint before it redirects.
- **B. Stop requesting `offline_access`**, and set both session times to 10 hours in the realm file. The end-session
  page, which the gateway already uses, then ends the session.
- **C. Do nothing.** The token never reaches the browser, but it stays valid if it leaks from the gateway.

**What each option means for a user**

| | Today | A. Revoke | B. No offline access, 10 hours |
|---|---|---|---|
| Stays signed in | while the browser is open, up to 14 days without use | as today | while the browser is open, at most 10 hours after signing in |
| After closing the browser | signs in with password | as today | as today; Keycloak's cookie goes with the browser too |
| After a gateway restart | signs in with password | as today | sent through Keycloak and back **without** a password, within the 10 hours |
| Sessions left behind without a sign-out | 30 days | 30 days | 10 hours |
| Keycloak down, user working | works until the access token expires (5 minutes at most); then each request waits up to 30 seconds and fails; works again when Keycloak is back | as today | as today, unless the 10 hours pass meanwhile |
| Keycloak down, user signs out | cookie and gateway session are gone, the browser shows a connection error; the Keycloak session stays | the same, and the revocation fails too: the offline session stays up to 30 days | the same: the Keycloak session stays up to 10 hours, **and with it the single sign-on** (see below) |

In every option a sign-out can fail completely while Keycloak is down: if the access token has just expired, the
gateway tries to refresh it first, the request ends in an error and the user stays signed in. This gap exists today and
needs its own issue.

Without our own values, option B would use Keycloak's 30 minutes. A user would then have to sign in again after every
longer meeting. That is why the 10 hours belong to the option.

## Decision

We propose **option B**. It removes the cause: Roomy asks for a kind of session it does not need.

- `offline_access` goes from the gateway's scopes and from the client in the realm file.
- The realm file sets `ssoSessionIdleTimeout` and `ssoSessionMaxLifespan` to 36000 seconds (10 hours). The number is
  a product choice. A longer working day or a whole week only changes these two values.

Option A keeps the long sessions but needs new code in the gateway and a rule for a failed call. It also ends only the
sessions of people who sign out; closing the browser still leaves one behind for 30 days.

## Consequences

**Positive**
- Sign-out ends the session with the standard mechanism, without a call of our own.
- Forgotten sessions disappear after hours instead of a month. A leaked refresh token is useless after 10 hours at most.
- A gateway restart no longer costs everybody a password.

**Negative / trade-offs**
- **Everybody signs in at least once per working day**, also in a browser that stays open. This is the strongest
  argument against B. The app does not handle the end of a session in an open page: requests fail with the page's
  error message until the user reloads, and only then comes the sign-in. That can happen today after a gateway
  restart; with B it becomes a daily event for people who leave the tab open.
- If a sign-out does not reach Keycloak, its single sign-on cookie survives in that browser. Until the browser is
  closed or the 10 hours are over, "Sign in" then works **without a password**. On a shared computer that matters.
  Today and with option A it cannot happen.

**Follow-ups**
- On **yes**: write the spec with the session length and an integration test next to `SignInTests` ("after signing out
  Keycloak refuses the refresh token"), then change the scope and the realm file; correct "Known gap" in spec 056. This
  is about five lines of production code and configuration.
- Keycloak imports the realm only once. An existing installation needs both times set by hand, before the scope is
  removed, and its old offline sessions revoked once.
- Recommended with it, as its own issue: lead the user to the sign-in when a request answers 401 in an open page.
- On **no**: option A needs about 40 lines in the gateway plus tests, and this rule: if the revocation fails, log it
  and complete the sign-out anyway.

## Sources

Checked on 2026-12-26. Statements marked "source" come from reading the code of Keycloak 26.8.0 or ASP.NET Core 11,
not from the documentation. Nothing was measured for this ADR; the measurements (refresh after sign-out: 200 with
`offline_access`, 400 without) are those of #350.

- Offline tokens survive a sign-out, are not subject to the SSO times, and need a use every 30 days:
  [Keycloak, Offline access](https://www.keycloak.org/docs/latest/server_admin/index.html#_offline-access) and
  [Session and token timeouts](https://www.keycloak.org/docs/latest/server_admin/index.html#_timeouts). The default
  values for an imported realm: source, `DefaultExportImportManager` and `Constants`.
- No single sign-on session after a first sign-in with `offline_access`:
  [Keycloak upgrading guide, 26.1](https://www.keycloak.org/docs/latest/upgrading/index.html), "Offline access removes
  the associated online session".
- The revocation endpoint accepts refresh tokens:
  [Keycloak, OpenID Connect endpoints](https://www.keycloak.org/securing-apps/oidc-layers). In 26.8.0 it ends the
  session of that token only, not the user's other sessions (source, `DefaultRefreshTokenProvider`).
- Normal sessions are kept in the database and survive a Keycloak restart:
  [Keycloak, caching](https://www.keycloak.org/server/caching).
- Keycloak's sign-on cookie has no expiry date without "Remember me", which the realm file does not switch on: source,
  `AuthenticationManager`.
- Cookies without an expiry date, sliding expiry:
  [ASP.NET Core, cookie authentication](https://learn.microsoft.com/en-us/aspnet/core/security/authentication/cookie).
  14 days: source, `CookieAuthenticationOptions`.
- The 30 seconds are the total timeout of the standard resilience handler that `service-defaults` adds to every HTTP
  client: [.NET, HTTP resilience](https://learn.microsoft.com/en-us/dotnet/core/resilience/http-resilience).
