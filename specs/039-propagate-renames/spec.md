# Feature Specification: Office and Room Renames Reach Attendance

**Feature Branch**: `feat/propagate-renames`

**Created**: 2026-12-25

**Status**: Draft

**Target**: `organization` (publishes), `attendance` (consumes)

**Completes**: the follow-up of item 3 in `036-domain-and-infra-cleanups`, for names

## Problem Statement

Attendance keeps its own copy of office and room names. `OfficeOpened` and `RoomAdded` fill it, and nothing
updates it: renaming an office or a room raises no event. After a rename, the room catalogue, the occupancy
view and "my reservations" show the old name for good.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - A rename shows up in attendance (Priority: P1)

An administrator renames an office or a room. Shortly after, every employee sees the new name when reserving a
place, viewing occupancy and looking at their reservations.

**Why this priority**: This is the defect.

**Independent Test**: Rename in organization and check the published event. Feed that event to attendance and
read the three views.

**Acceptance Scenarios**:

1. **Given** an office known to attendance, **When** an administrator renames it and the event is processed,
   **Then** the room catalogue, the occupancy view and "my reservations" show the new office name.
2. **Given** a room known to attendance, **When** an administrator renames it and the event is processed,
   **Then** the same three views show the new room name, and its capacity does not change.
3. **Given** an office or a room, **When** it is given the name it already has, **Then** the request succeeds
   and no event is published.
4. **Given** a rename that is rejected (name taken, unknown office or room), **Then** no event is published.
5. **Given** an office or a room that was already in both databases before this change, **When** it is renamed
   for the first time afterwards, **Then** attendance shows the new name.

---

### User Story 2 - The latest name wins, in any order of arrival (Priority: P1)

The broker does not guarantee an order and may deliver a message twice. Attendance still ends up with the name
that organization stored last.

**Why this priority**: Without it, a rename can silently be undone and stay wrong.

**Independent Test**: Hand the events to the consumers in each order below and read the stored name.

**Acceptance Scenarios**:

1. **Given** two renames of one office or room, **When** the later one arrives first, **Then** the later name
   stays.
2. **Given** a rename of an office or room that attendance does not know yet, **When** it arrives before
   `OfficeOpened` or `RoomAdded`, **Then** the office or room is stored with the new name, and it keeps that
   name when `OfficeOpened` or `RoomAdded` arrives.
3. **Given** a renamed office or room, **When** `OfficeOpened` or `RoomAdded` is delivered again, **Then** the
   new name stays.
4. **Given** a processed rename, **When** the same event arrives again, **Then** nothing changes.
5. **Given** two renames processed at the same moment, **When** the older one would be stored last, **Then** it
   fails, is retried, and the later name stays.

---

### User Story 3 - Two administrators rename the same thing at once (Priority: P2)

Two renames of one office or one room that overlap cannot both claim to be the latest.

**Why this priority**: User Story 2 depends on it, but the case is rare.

**Independent Test**: Load one office twice, rename both copies, save both.

**Acceptance Scenarios**:

1. **Given** two overlapping renames of one office or room, **When** both are saved, **Then** the first is
   stored and published, and the second is rejected as a conflict (HTTP 409) and publishes nothing.
2. **Given** overlapping renames of two different rooms, **Then** both succeed.

### Edge Cases

- A room is renamed before attendance knows its office: the room is stored. Its office name is empty until
  `OfficeOpened` arrives, as today.
- An office is relocated while it is being renamed: the relocation can also be rejected as a conflict, because
  it was decided on outdated data. Repeating it succeeds.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: `Office.Rename` MUST raise `OfficeRenamed` when the name changes, and nothing otherwise.
- **FR-002**: `Office.RenameRoom` MUST raise `RoomRenamed` when the name changes. For an unchanged name it MUST
  succeed without raising an event.
- **FR-003**: Both events MUST be published through the transactional outbox as contracts in
  `backend/libs/organization/contracts`.
- **FR-004**: Every rename of an office or a room MUST carry a version that is higher than that of any earlier
  rename of the same office or room (ADR-0076). Overlapping renames MUST NOT produce the same version.
- **FR-005**: Attendance MUST store a name only if its version is not lower than the stored one. The name in
  `OfficeOpened` and `RoomAdded` counts as version 0.
- **FR-006**: The rename events MUST carry everything attendance needs to store an office or room it does not
  know yet.
- **FR-007**: Offices and rooms that exist before the migration MUST start at version 0 in both databases.
- **FR-008**: A rename rejected because of an overlapping change MUST return 409 with an error body, not 500.

### Key Entities

- **Name version**: counts the renames of one office or one room. 0 is the name it was created with.

## Success Criteria *(mandatory)*

- **SC-001**: Each acceptance scenario has a test that failed before the implementation.
- **SC-002**: Each of the five arrival orders of User Story 2 is tested for offices and for rooms against real
  PostgreSQL.

## Out of Scope

- An event for relocating an office. Attendance does not store the location.
- A backfill of names changed before this feature. See *Known limits*.
- Frontend changes.

## Known limits

- An office or room renamed before this feature is deployed keeps its old name in attendance until its next
  rename.
- After an overlapping change, the offices page showed its message for a taken name, because it showed that
  message for every 409. Closed by scenarios 11–13 of `006-organization-web`.

## Assumptions

- The capacity of a room never changes after it is created, as today. If that changes, capacity needs its own
  event and version.
