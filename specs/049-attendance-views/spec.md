# Feature Specification: Attendance Views That Tell the Truth

**Feature Branch:** `fix/attendance-views`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** `attendance` (frontend only)
**Realizes:** issues #237, #238, #261 and #272, and the parts of #256, #271 and #276 listed below. Refines specs 007,
008 (occupancy web) and 009.

## Problem

- The occupancy calendar reads the viewer's whole reservation history again on every click (#237).
- The calendar shows a failed or running load as an empty month: it looks as if nobody is in (#272).
- When a selection changes quickly, a slow earlier response can overwrite the newer one (#261).
- Reservations, the occupancy list and the success message show dates as `2026-06-10` in both languages. The month
  and weekday names of the calendar are wrong in browsers west of UTC (#238).

## Acceptance Scenarios

### One load at a time (#237, #261)

1. **Given** the occupancy list, the calendar, the room availability of the reserve page or the office catalogue,
   **When** a second load starts before the first has answered, **Then** the first one is cancelled and its response
   is never shown.
2. **Given** a load has failed, **When** the next one starts, **Then** it runs normally and the error is gone.
3. **Given** the calendar, **When** the viewer changes the month or the scope, **Then** the occupancy is requested
   and the reservation history is not. The history is read once, when the calendar opens.

### Failures and loading (#272)

4. **Given** a month or range is being loaded, **Then** a loading text is announced, and no figures of the previous
   selection are shown.
5. **Given** the occupancy of a month fails to load, **Then** the calendar shows the error banner and "Try again";
   pressing it repeats the load, and the focus moves to the month heading.
6. **Given** the viewer's reservations fail to load, **Then** the calendar shows an error for them and "Try again";
   the occupancy figures stay, and only the reservations are requested again.
7. **Given** the chosen office or room no longer exists, **Then** the calendar says so and reloads the catalogue, as the
   occupancy list does. Trying again would not help, so it is not offered.

### Localized dates (#238)

8. **Given** German or English, **Then** the reservation lists, the name of their cancel button, the days of the
   occupancy list and the success message show the date with its weekday in that language ("Mittwoch, 10. Juni 2026",
   "Wednesday, June 10, 2026").
9. **Given** such a date is on the page, **When** the user switches the language, **Then** it changes too.
10. **Given** a browser in any time zone, **Then** every date, weekday and month name is that of the calendar day.
11. The day numbers of the calendar have no leading zero.

### Accessibility (#271)

12. **Given** a full room, **Then** its tile can be focused and is announced as unavailable with the text "Full", and
    pressing it does nothing.
13. **Given** the on-behalf page with a chosen employee, **Then** the page has one `h1`. The embedded reserve flow
    starts at `h2`, its rooms at `h3`, and it has no page width of its own.

### A page left open (#276)

14. **Given** a page left open past midnight in Berlin, **Then** upcoming and past reservations, the bookable days
    and the default day or month follow the new day within a minute. A chosen day that is no longer bookable is
    dropped.
15. **Given** the user clears the date of the occupancy list, **Then** it goes back to today.

## Requirements

- **FR-001**: The calendar MUST build one view model per month, and its cells only bind the fields of that model.
- **FR-002**: Dates MUST be formatted by one helper, from the calendar day in UTC, in the active language.
- **FR-003**: The scope of an occupancy request MUST be a type that names either an office or a room, never both or
  neither (#276).
- **FR-004**: The identifiers of occupants and of the selected office MUST use their branded types (#256).

## Decisions

- **`switchMap`, not `rxResource`.** All loads named in #261 go through one helper of the feature library,
  `latestLoad`. `rxResource` was the alternative. Its `reload()` does nothing while a load is running, so the
  availability requested before a reservation could stay on the page after it, and its value throws after a failure.
- The history is read when the calendar opens, not when an office is chosen. Its error appears once an office is
  chosen, because only then is there a month to highlight.
- If both loads of the calendar fail, the occupancy error is shown; "Try again" repeats both.
- The availability of the reserve page stays silent when it fails: the rooms show their capacity, and the server
  decides on submit (spec 007).
- The date helper stays in the attendance feature library. No other context shows dates.

## Out of Scope

- A date range for `GET /reservations/mine`, so that the calendar need not read the whole history (#239).
- Reserving, cancelling and changing (#259, #260), including the duplicated cancel flow named in #276.
- `roomy-select` for the range of the occupancy list (#256): it always offers an empty choice, and a range cannot be
  empty. Spec 053 uses a tile group instead.
- The time zone of "today" (#256). It is fixed to Europe/Berlin in `todayInBerlin` and must be changed together with
  `Attendance:TimeZone` (ADR-0054) until the gateway tells the browser the company's day.
