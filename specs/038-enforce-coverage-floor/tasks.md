# Tasks: The Domain and Application Coverage Floor Blocks in CI

**Input**: `spec.md` and ADR-0075

- [x] T001 Record the mechanism in `docs/adr/0075-coverage-floor-checked-per-assembly-in-ci.md`.
- [x] T002 [US1] Add unit tests for the organization handlers under `backend/tests/organization/Features/`,
  and for the untested value object rules under `backend/tests/organization/Domain/`.
- [x] T003 [US1] Break each handler one behaviour at a time, see a test go red, restore the code (SC-002).
- [x] T004 [US2] [US3] Add `backend/tests/coverage/check-coverage-floor.sh`, run it in the `coverage` job of
  `ci.yml`, and delete `CoverageGate.props`.
- [x] T005 [US2] [US3] Prove the gate: red on the coverage of `094c44c`, with a raised floor, with an assembly
  missing or empty, and with no files; green on the final state (SC-001).
- [x] T006 Correct the comments in `ci.yml` and `coverlet.runsettings`, and `docs/testing-strategy.md`.
