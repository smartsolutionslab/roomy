# Feature Specification: One Company Identifier for All Services

**Feature Branch:** `fix/company-identifier`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** `organization`, with the composition in `apphost`

## Problem

Organization creates its company on the first start and generates the identifier. Attendance only shows rooms of the
company in its setting `Attendance:CompanyId`. The two never match, so on a system without demo data no office that
an administrator creates can be booked. The dev seeder hides this: it replaces the company with one that has the
configured identifier.

## Acceptance Scenarios

1. **Given** an empty system without demo data, **When** an administrator creates an office with a room, **Then**
   attendance offers the room for booking.
2. **Given** an empty database, **When** organization starts, **Then** the company gets the identifier in `Company:Id`.
3. **Given** a company exists, **When** organization starts, **Then** it is not changed. **Given** its identifier is
   not the configured one, **Then** a warning names both.
4. **Given** the AppHost, **Then** organization, attendance and the dev seeder get the same identifier.

## Requirements

- **FR-001**: `Company:Id` MUST be configured. Organization MUST NOT start without it while messaging is on.

## Decisions

- **A setting instead of an event.** Attendance could learn the company from organization's events. Roomy has exactly
  one company (spec 002), and attendance already takes it from its settings, so one more setting is enough.
- **A warning instead of a refused start.** A different identifier breaks booking, but not the rest of organization.
  Changing it automatically would also have to change all offices, employees and past events.

## Existing installations

A system that was first started without the dev seeder keeps its generated identifier and logs the warning. To repair
it, set both `Company:Id` and `Attendance:CompanyId` to the identifier in the log. This works as long as attendance holds
no reservations under the old value.
