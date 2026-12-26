# Feature Specification: Reserving, Cancelling and Changing Once, on Purpose

**Feature Branch:** `fix/attendance-submits`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** `attendance` (frontend only)
**Issues:** #260, the attendance part of #246 and #259, and the duplicated cancel flow of #276. Amends specs 007
(scenarios 3, 7 and 9) and 009 (scenario 3).
**Decisions recorded in:** ADR-0077 (mutation state)

## Problem

- Reserve, cancel and change can be sent twice while the first request is running (#259), and each page keeps its own
  signals for the outcome (#246).
- One click on "Cancel" cancels, without a question. One click on "Change" also cancels first; an employee who then
  leaves the reserve page has lost the place without being told (#260).
- After a rejection because the room is full, the full room stays selected and "Reserve" stays enabled.
- When the row of a cancelled reservation disappears, the keyboard focus disappears with it.
- "You have no reservations yet" is shown when all loaded reservations are cancelled, although more pages exist.
- An employee picked right after typing in the on-behalf search is dropped again a moment later.
- Two pages contain the same cancel flow line for line (#276).

## Acceptance Scenarios

### One request at a time (#259, #246)

1. **Given** a reservation that has not been answered, **When** the user activates "Reserve" again, **Then** no second
   request is sent, and the button is disabled.
2. **Given** a cancellation that has not been answered, **Then** the cancel and change actions of every row and the
   buttons of the open question are disabled.
3. **Given** the request fails, **Then** the buttons are enabled again and one error is shown.

### A room that cannot be reserved

4. **Given** reserving is rejected because the room is full or unknown, **Then** the room is no longer selected and
   "Reserve" is disabled until another room is chosen.
5. **Given** a room was chosen before its availability was known, **When** it turns out to be full, **Then** it is no
   longer selected.

### Asking first (#260)

6. **Given** an upcoming reservation on either page, **When** the user activates "Cancel", **Then** the row asks for a
   confirmation and nothing is sent. Confirming cancels the reservation; keeping it sends nothing.
7. **Given** an upcoming reservation of their own, **When** the employee activates "Change", **Then** the row warns
   that the reservation is cancelled now, before a new place is reserved. Confirming cancels it and opens the reserve
   page; keeping it changes nothing.
8. **Given** a cancellation is rejected, **Then** the reservation and the question stay, so that it can be tried again.

### Focus

9. **Given** a question opens, **Then** it takes the focus. **Given** the user keeps the reservation, **Then** the
   focus returns to the button that opened the question.
10. **Given** a cancellation is answered, **Then** the focus moves to the message about it. It stays where it is when
    the reservation is no longer on the page, for example because another employee was picked meanwhile.

### Lists and search

11. **Given** all loaded reservations are cancelled and more pages exist, **Then** either page offers to load more
    instead of saying that there are no reservations.
12. **Given** an employee is picked before the typed search has been sent, **Then** the search is not sent and the pick
    stays.

## Requirements

- **FR-001**: The three pages MUST use `mutation()` and `errorKeyFor` instead of their own signals.
- **FR-002**: Both pages that cancel MUST share one cancel flow.
- **FR-003**: New texts MUST exist in German and English.

## Decisions

- **Warn before "Change", do not hold both reservations.** #260 allows either. An employee can hold one reservation per
  day (ADR-0026), so moving to another room on the same day must release the first one before the second is made. Keeping
  the old one would only work for another day, and would need a second flow. The warning is the same for both, and
  "change is cancel plus reserve" (spec 003, FR-010) stays true.
- **The question replaces the buttons in the row**, like the confirmation of a grant. It is not a dialog.
- **The question stays open after a failure**, unlike after a grant: a failed cancellation is mostly worth a retry.
- **The day of the success message is formatted by the page.** The message has to follow a language switch (spec 049),
  so the page keeps the reserved room and day, and `mutation()` only says whether to show them.

## Out of Scope

- Changing a reservation in one step in the backend.
- Focus after a successful reservation: no control disappears, "Reserve" is only disabled (ADR-0077).
