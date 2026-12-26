# Feature Specification: Frontend Leftovers

**Feature Branch:** `refactor/frontend-leftovers`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; the web app shell, the frontend libraries and their tests
**Issues:** #247, the frontend part of #243, and what specs 046, 047, 048 and 049 left open in #256, #271 and #276.
Refines specs 005 (sign-in) and 008 (occupancy web).

## Problem

- The tests of five libraries use hand-written copies of the German and English texts. Nothing checks them against
  the texts of the app, and they have already drifted (#247).
- Six exports of `@roomy/attendance-api` and seven texts per language are used by nobody (#243).
- The sign-in links always return to the start page, whatever page the visitor was on. The address is written down
  three times (#276).
- `OfficeId` and `RoomId` of organization and attendance are the same type for the compiler, as is `UserId` of
  identity and organization. An id can be passed to the wrong context (#256).
- The range of the occupancy list is a hand-made dropdown, while the office and the room above it are tiles. The
  template assembles the keys of its texts (#256).

## Acceptance Scenarios

### Texts in tests (#247)

1. **Given** a text changes in `frontend/apps/web/public/i18n`, **Then** the tests of every library use the new text,
   without a second edit.
2. **Given** only such a file changes, **Then** `nx affected` selects the libraries whose tests read it, and their
   cached results are not reused.
3. **Given** a key exists in only one of the two languages, **Then** a test fails.

### Dead code (#243)

4. **Given** the named exports and texts, **Then** they are gone. `isBookable` had no caller but its own test, so the
   function is gone too; the others are still used inside the library.

### Sign-in (#276)

5. **Given** a visitor who is not signed in, **When** they use a sign-in link, **Then** the return URL is the page they
   are on, with its query.
6. **Given** the visitor moves to another page, **Then** the link in the top bar follows.

### Types (#256)

7. **Given** an identifier of one context, **When** it is passed where the identifier of the same name from another
   context is expected, **Then** the code does not compile.

### Range of the occupancy list (#256)

8. **Given** the occupancy list with a chosen office, **Then** day, week and month are a tile group named "Range" /
   "Zeitraum", with exactly one chosen, and choosing one loads that range as before.

### Text on accent surfaces (follow-up to spec 047)

9. **Given** the dark theme, **Then** the sign-in button of the start page and the skip link are as readable as in the
   light theme; both take `on-accent` instead of a fixed white. The full-height areas of the app use `100dvh`.

## Requirements

- **FR-001**: The test setup of a library MUST read the files of the app and pass on only the scopes the library uses,
  so that a component using a text of another context shows a raw key in its test.
- **FR-002**: Each library whose tests read these files MUST declare them as an Nx input.
- **FR-003**: The address of the BFF sign-in MUST be built in one place, next to the route guard.
- **FR-004**: The name of an identifier brand MUST start with its context when another context has an identifier of the
  same name.

## Decisions

- **Generation, not a parity test (#247).** The files are read when a test starts. A parity test would keep the copies
  and only say that they are wrong.
- The files stay in the app and are read as data. Moving them to a library of their own would let the tests import them,
  but it changes the project structure and needs an ADR.
- **Tiles, not `roomy-select`, for the range.** `roomy-select` always offers an empty entry, and a range cannot be empty.
  On small screens the tile group is a dropdown, as before.
- **The role names stay as the APIs send them.** Organization says `Employee` and `Administrator`, identity and the
  session say `employee` and `administrator`. The frontend does not pass a role from one to the other, so there is
  nothing to map. `docs/coding-standards/typescript.md` says so. One spelling needs a change of the wire contract (#209).
- The `EmployeeId` and `UserId` brands in the hire response of organization keep their names; spec 048 removes them. They
  already differ from the renamed ones.

## Out of Scope

- The forms and submits of the offices, hire and accounts pages, the single `errorCode` helper and the accounts-page
  parts of #271: spec 048.
- The cancel flow that the reservations and on-behalf pages repeat (#276): it changes with #259 and #260.
- A company day from the gateway instead of the fixed time zone (#256): spec 049 records the coupling.
