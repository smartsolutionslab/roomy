# Feature Specification: The Domain and Application Coverage Floor Blocks in CI

**Feature Branch**: `test/enforce-coverage-floor`

**Created**: 2026-12-24

**Status**: Draft

**Target**: test infrastructure for all three contexts; new unit tests in `organization` only

## Problem Statement

ADR-0022 and `docs/testing-strategy.md` promise a merge gate: at least 85% line and branch coverage on
domain and application code. Nothing enforces it. No test project imports `CoverageGate.props`, although
comments in `ci.yml` say the gated projects do. Behind the missing gate, `Organization.Application` fell to
48.1% line and 26.5% branch, and `Organization.Domain` to 84.5% branch. Five of the nine organization
handlers have no unit test.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - The organization use cases are covered by unit tests (Priority: P1)

A developer who breaks an organization use case sees a unit test fail that names the broken behaviour.

**Why this priority**: The gate cannot go in while two assemblies are below the floor, and the tests are
worth more than the number.

**Independent Test**: Break each handler on purpose, one behaviour at a time. A unit test goes red each time.

**Acceptance Scenarios**:

1. **Given** an existing office, **When** it is renamed to a free name, relocated, or given a new room,
   **Then** the change is made and committed, and a new room's identifier is returned and announced
   (`002` FR-002, FR-003, FR-004).
2. **Given** a name already used by another office of the company, or by another room of the office,
   **When** an office or room is given that name, **Then** it is rejected as a conflict and nothing is
   committed (`002` FR-010).
3. **Given** an office that keeps its current name, **When** it is renamed to that name, **Then** it does not
   conflict with itself.
4. **Given** a room, **When** it is renamed, **Then** only that room changes (`002` FR-005).
5. **Given** an employee whose provisioning failed, **When** it is retried, **Then** provisioning is requested
   again for the same employee and user with the encrypted credential (`021` FR-002, FR-003).
6. **Given** an active employee, **When** provisioning is retried, **Then** nothing is requested
   (`021` FR-004).
7. **Given** an unknown office, room or employee, or no seeded company, **When** a use case needs it,
   **Then** the use case fails with that error and nothing is committed.
8. **Given** an employee who is already active or failed, **When** the opposite provisioning result arrives
   late, **Then** it is rejected and the employee keeps its state.

---

### User Story 2 - Coverage below the floor fails CI (Priority: P1)

A pull request that takes a domain or application assembly below the floor gets a red check that names the
assembly and the metric.

**Why this priority**: This is the gate the project documents and does not have.

**Independent Test**: Run the gate on the coverage collected before User Story 1. It fails and names the two
organization assemblies. Run it on the coverage collected after. It passes.

**Acceptance Scenarios**:

1. **Given** all six assemblies at or above 85% line and branch, **When** the gate runs, **Then** it passes.
2. **Given** one assembly below 85% on one metric and the others far above, **When** the gate runs,
   **Then** it fails and names that assembly and metric.
3. **Given** a handler that only integration tests run, **When** the gate runs, **Then** the handler counts as
   uncovered.

---

### User Story 3 - The gate cannot pass without checking anything (Priority: P2)

If a unit test project drops out of CI or an assembly is renamed, the gate fails instead of shrinking.

**Why this priority**: The defect being fixed is a gate that was silently off. `037` fixed the same kind of
defect in the architecture tests.

**Independent Test**: Remove an assembly from the coverage files, or give the gate an empty directory. It
fails.

**Acceptance Scenarios**:

1. **Given** a report without one of the six assemblies, **When** the gate runs, **Then** it fails and names it.
2. **Given** a listed assembly with no coverable lines, **When** the gate runs, **Then** it fails and names it.
3. **Given** no coverage files, **When** the gate runs, **Then** it fails.

---

### User Story 4 - Every test project runs in CI (Priority: P2, added 2026-12-26, issue #228)

A developer who adds a test project and forgets the shard list in `ci.yml` gets a red check that names it.

**Why this priority**: Three test projects were in the solution and never ran in CI. Nobody noticed.

**Acceptance Scenarios**:

1. **Given** every test project is listed in exactly one shard, **When** the check runs, **Then** it passes.
2. **Given** a test project in no shard, or in two, **When** the check runs, **Then** it fails and names it.
3. **Given** a shard that lists a project which is no test project, **When** the check runs, **Then** it fails
   and names it.
4. **Given** a workflow without a readable shard list, **When** the check runs, **Then** it fails.

## Requirements *(mandatory)*

### Functional Requirements

- **FR-001**: CI MUST fail when the domain or application assembly of identity, organization or attendance
  has less than 85% line or less than 85% branch coverage.
- **FR-002**: The gate MUST judge each assembly on its own, never a total over several.
- **FR-003**: Only coverage from the unit shard MUST count. Integration coverage stays in the report.
- **FR-004**: The gate MUST fail when an expected assembly is missing or has nothing to cover, and when there
  are no coverage files.
- **FR-005**: The floor MUST NOT be lowered, and no exclusion MUST be added to reach it.
- **FR-006**: Every organization command handler MUST have unit tests for its outcome and its error paths.
- **FR-007**: The documentation and the comments in `ci.yml` MUST describe the gate that really runs.
- **FR-008**: CI MUST fail when a test project runs in no shard or in more than one.

## Success Criteria *(mandatory)*

- **SC-001**: The gate is red on the unit coverage of `094c44c` and green on this branch.
- **SC-002**: For each organization handler, each deliberate break of its behaviour turns a unit test red.
- **SC-003**: No production code changes, no suppressions, no skipped tests.

## Assumptions

- The mechanism is decided in ADR-0075.
- `identity` and `attendance` are above the floor today and need no new tests.

## Out of Scope

- A coverage gate for TypeScript, and mutation testing in CI (`docs/testing-strategy.md`).
- Switching on branch protection for `main`.
