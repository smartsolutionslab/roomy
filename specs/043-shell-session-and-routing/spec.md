# Feature Specification: Shell Session States and Routing Basics

**Feature Branch:** `fix/shell-session-and-routing`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; the web app shell, `shared` frontend libraries and the route files of the feature libraries
**Issues:** #262, #263

## Problem

**Session.** The shell knows only "signed in" and "not signed in". Until `GET /bff/user` answers, a signed-in
user sees the public page with its sign-in button; then the page is torn down and built again. Every failed
request, for example a gateway error, also counts as "not signed in" and is remembered, so a user with a live
session is sent to the sign-in and only a full reload helps.

**Routing.** An unknown URL shows an empty page. The document title is always "Roomy" (WCAG 2.4.2). The scroll
position carries over from one page to the next, and page bundles load only on the first visit. Identity and
organization pages are mounted at the root, attendance pages under `/attendance`. The root paths `/account`,
`/admin/users`, `/offices` and `/employees/hire` are also API paths of the gateway, so reloading such a page,
or returning to it after the sign-in, reaches the API and not the app.

## Acceptance Scenarios

### Session

1. **Given** the session request is pending, **When** the shell renders, **Then** it shows only a loading
   screen: no sign-in link, no navigation, no routed page.
2. **Given** the session is pending, **When** it resolves, **Then** the shell for that user appears and the
   routed page is created exactly once.
3. **Given** the session request fails with anything other than 401 (server error, no network, unreadable
   answer), **When** the shell renders, **Then** it says that the session could not be checked and offers a
   retry. It shows no sign-in link, no navigation and no routed page, and it does not redirect.
4. **Given** that error, **When** the user retries and the request succeeds, **Then** the page of the URL they
   opened appears without a reload.
5. **Given** that error, **When** the retry fails too, **Then** the error is announced again and the retry
   button keeps the focus.
6. **Given** the session request answers 401, **Then** the user is signed out: the public page appears, and a
   guarded route goes to the BFF sign-in with its return URL.

### Routing

7. **Given** a URL that no route matches, **When** it opens, **Then** a localized "page not found" page with a
   link to the start page appears.
8. **Given** any routed page, **When** it opens, **Then** the document title is `<page> - Roomy` in the active
   language, and no two pages share a title.
9. **Given** an open page, **When** the language is switched, **Then** the document title changes with it.
10. **Given** a scrolled page, **When** the user opens another page, **Then** it starts at the top; **When** they
    go back, **Then** the earlier position is restored.
11. **Given** the first page has opened, **Then** the lazy pages are loaded in the background.
12. **Given** the page of a context, **Then** its URL starts with that context: `/identity/…`,
    `/organization/…`, `/attendance/…`.

## Requirements

- **FR-001**: `SessionService` MUST tell three states apart: undecided, decided (signed in or signed out) and
  failed. Only a 401 means signed out.
- **FR-002**: `ensureLoaded()` MUST resolve only once the session is decided. A guard therefore waits through a
  failure, and the pending navigation continues after a successful retry.
- **FR-003**: The shell MUST NOT render the router outlet or any chrome before the session is decided.
- **FR-004**: Every routed page MUST declare a `title` that is a Transloco key present in German and English.
- **FR-005**: Each context MUST be mounted under one parent path in `app.routes.ts`, and that parent path alone
  MUST redirect to the first page of the context.

## Decisions

- The shell renders no outlet while the session is undecided, instead of keeping a hidden one. The start page
  decides between hero and dashboard by the session, so a hidden outlet would still build the sign-in hero.
- The guards wait instead of cancelling the navigation. Cancelling would lose the URL the user opened.
- Mounting identity and organization under a parent path, rather than moving attendance to the root, also ends
  the overlap with the API paths. The old root paths get no redirect: a bookmark to them already reached the
  API, and nothing in the app links to them.
- All lazy pages are preloaded, including the administrator pages. The bundles hold no data, and the guards
  still decide who can open a page.

## Out of Scope

- A link to the account page. Nothing in the app leads there today.
- Moving the focus to the new page after a navigation.
- Restoring a position inside a list whose rows load after the page opens.
