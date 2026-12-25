# Feature Specification: Paginated Lists That Keep Going

**Feature Branch:** `fix/paginated-lists`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; the shared frontend libraries, used by `attendance` and `identity`
**Realizes:** issues #257, #258 and #267. Refines specs 011, 012 and 013; extends ADR-0071.

## Problem

- When a further page fails to load, the page replaces the whole loaded list with an error. The control that
  could load it again is gone too, so the user is stuck (#257).
- On the on-behalf page every debounced search empties the employee list. The search field is removed while the
  request runs, and the user loses focus in the middle of typing (#258).
- The list loads the next page only when its end scrolls into view. If the end is still in view after a page has
  loaded, nothing happens until the user presses "Load more" (#267).

## Acceptance Scenarios

### A further page fails (#257)

1. **Given** a loaded list with more pages, **When** the next page fails, **Then** the loaded items stay, an
   inline error is announced, and the "Load more" button becomes "Try again".
2. **Given** that state, **When** the user presses "Try again", **Then** the failed page is requested again with
   the same cursor, the error disappears, and the items are appended.
3. **Given** the first page fails, **Then** the page shows its full error, not an empty state or a loading text.
4. **Given** the on-behalf page, **When** the first page of the chosen employee's reservations fails, **Then** an
   error is shown there, not "no reservations".

### Automatic loading (#267)

5. **Given** the end of the list stays in view, **When** a page has loaded, **Then** the next one is requested
   without a click, until there are no more pages.
6. **Given** a page is loading, **Then** no second request is made.
7. **Given** a page has failed, **Then** nothing is requested automatically until the user tries again.
8. **Given** the new items push the end of the list out of view, **Then** no further page is requested.
9. The button of the list uses the button style of the design system.

### Search while typing (#258)

10. **Given** the user types in the employee search, **When** a new query is sent, **Then** the search field stays
    the same element, keeps focus and text, and is in its loading state; the results are swapped when they arrive.
11. **Given** two queries in a row, **When** the response to the first arrives late, **Then** it is ignored.
12. **Given** a search fails, **Then** the search field stays and an error with "Try again" is shown; trying again
    repeats the current query and puts focus back in the search field.
13. **Given** a search is running, **When** the user picks an employee from the results still shown, **Then** the
    pick is kept when the new results arrive.

## Requirements

- **FR-001**: `cursorList` MUST leave `items` at null when the first page fails, so that a page can tell a failed
  start from a failed further page. A page shows its full error only when there are no items.
- **FR-002**: `roomy-infinite-scroll` MUST take a `failed` input, show the inline error and the retry label, and
  not load automatically while it is set.
- **FR-003**: `roomy-infinite-scroll` MUST look at the visibility of the list's end again after every load.
- **FR-004**: `cursorList` MUST offer `reload()`: cancel the request in flight, keep the items, and replace them
  with the first page when it arrives. `reset()` keeps its behaviour for the lists that use it.
- **FR-005**: New texts MUST exist in German and English.

## Decisions

- After a failed search the previous results stay in the picker. They are real employees, and the error says that
  the search failed.
- The occupancy pages named in #257 are not paginated: they load the office catalogue once. Their full error is
  the right one and is not changed.

## Out of Scope

- A visible and announced loading text in the combobox (#269).
- A retry on the full error of a first page.
