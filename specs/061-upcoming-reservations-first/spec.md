# Feature Specification: Upcoming Reservations on the First Page

**Feature Branch:** `fix/upcoming-reservations-first`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** `attendance`

## Problem

The reservation history of an employee comes in pages of 50, the oldest day first. Whoever has more than 50
reservations sees "Upcoming" empty when they open "My reservations", and cannot cancel or change a reservation before
they have loaded every older page. The same holds for an administrator who books on behalf of that employee. The
Playwright smoke test (spec 058) found it with the demo data.

## Acceptance Scenarios

1. **Given** an employee with more reservations than fit on a page, **When** the first page is read, **Then** it holds
   the latest days, and with them every upcoming reservation.
2. **Given** the cursor of a page, **When** the next page is read, **Then** it continues with the next older days,
   without a gap or a repetition.

## Requirements

- **FR-001**: `GET /reservations/mine` and `GET /reservations/by-employee` MUST return the latest day first.

## Decisions

- **Reverse the order instead of adding a filter for upcoming days.** A place can be booked at most 14 days ahead, so all
  upcoming reservations fit on the first page. The index on employee and date serves both directions.
- **The app needs no change.** It sorts "Upcoming" and "Past" itself, and the calendar reads every page.
- **Cursors from before the change are not told apart.** A page that is open during the deployment can repeat rows on
  "Load more" until it is reloaded.
