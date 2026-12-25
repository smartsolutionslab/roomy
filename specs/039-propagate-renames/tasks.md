# Tasks: Office and Room Renames Reach Attendance

**Input**: `spec.md`, `plan.md` and ADR-0076

- [x] T001 Record the ordering mechanism in `docs/adr/0076-version-renames-to-order-integration-events.md`.
- [x] T002 [US1] [US2] organization: `NameVersion`, `OfficeRenamed` and `RoomRenamed` in the domain, tests first
  (`backend/tests/organization`).
- [x] T003 [US1] organization: the two contracts and their mapping, tests first
  (`backend/tests/organization-integration`).
- [x] T004 [US3] organization: concurrency tokens, migration and the 409, tests first
  (`backend/tests/organization-integration`).
- [x] T005 [US1] [US2] attendance: consumers, version rule, migration and generated handlers, tests first
  (`backend/tests/attendance-integration`).
- [x] T006 Update `docs/architecture.md`, `README.md`, the event-storming diagram and the follow-up in spec 036.
- [x] T007 Run all gates.
