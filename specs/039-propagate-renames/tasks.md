# Tasks: Office and Room Renames Reach Attendance

**Input**: `spec.md`, `plan.md` and ADR-0076

- [ ] T001 Record the ordering mechanism in `docs/adr/0076-version-renames-to-order-integration-events.md`.
- [ ] T002 [US1] [US2] organization: `NameVersion`, `OfficeRenamed` and `RoomRenamed` in the domain, tests first
  (`backend/tests/organization`).
- [ ] T003 [US1] organization: the two contracts and their mapping, tests first
  (`backend/tests/organization-integration`).
- [ ] T004 [US3] organization: concurrency tokens, migration and the 409, tests first
  (`backend/tests/organization-integration`).
- [ ] T005 [US1] [US2] attendance: consumers, version rule, migration and generated handlers, tests first
  (`backend/tests/attendance-integration`).
- [ ] T006 Update `docs/architecture.md`, `README.md`, the event-storming diagram and the follow-up in spec 036.
- [ ] T007 Run all gates.
