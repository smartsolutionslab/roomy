# Feature Specification: Nightly mutation tests with a reported score

**Feature Branch:** `test/mutation-nightly`
**Status:** Implemented; the first run in GitHub Actions is still to come
**Created:** 2026-12-26
**Bounded context:** none; test tooling and CI
**Issue:** #24 (the Playwright half is `058`)

## Summary

ADR-0022 calls the mutation score the real quality signal of the tests, and `docs/testing-strategy.md` promises a
nightly run. Neither tool is set up. This slice runs Stryker.NET on the domain and application libraries of the three
contexts and StrykerJS on the shared frontend logic, every night and on demand. No production code changes.

## Requirements

- **FR-001:** A workflow SHALL run every night and on `workflow_dispatch`, never for a pull request.
- **FR-002:** It SHALL mutate the domain and the application library of identity, organization and attendance.
- **FR-003:** It SHALL mutate `@roomy/shared-data-access`.
- **FR-004:** The score of each library SHALL appear in the job summary, and the full reports SHALL be an artifact.
- **FR-005:** No score SHALL fail the run.
- **FR-006:** IF a library has no report, or not one of its mutants is detected, THEN the run SHALL fail and name the
  library.
- **FR-007:** IF Stryker fails for one library, THEN the other libraries SHALL still run.
- **FR-008:** The tool versions SHALL be pinned in the repo. The workflow SHALL only read the repo contents.
- **FR-009:** The pull request gates SHALL keep running the tests under VSTest with `xunit.v3.mtp-off` (ADR-0074).

## Decisions

- **Stryker.NET uses its Microsoft.Testing.Platform (MTP) runner.** Under VSTest, xunit.v3 runs the tests in a
  process of their own, and Stryker cannot switch a mutant on there
  ([stryker-net#3117](https://github.com/stryker-mutator/stryker-net/issues/3117)). On `Roomy.Identity.Domain` that
  runner reported 0 of 23 mutants killed, also with the coverage analysis off; the MTP runner reported 18 of 23.
- **Only the mutation run brings MTP in.** `backend/tests/Directory.Build.targets` replaces `xunit.v3.mtp-off` by
  `xunit.v3.mtp-v2` of the same version when `MutationTesting=true`. The test projects do not change. The item goes
  away when `dotnet test` moves to MTP, the follow-up of ADR-0074.
- **FR-006 is not a gate on the score.** A run that detects nothing looks like bad tests but is a broken harness, as
  the VSTest run shows.
- **StrykerJS covers only `@roomy/shared-data-access`.** It works with Angular 22, Analog and Vitest 5. This library
  (session, theme, paging) is the frontend logic closest to a domain or application layer. The API libraries mostly
  map generated clients, and the feature and UI libraries are components.

## Acceptance

- `run-mutation-tests.sh <directory> Roomy.Identity.Domain` prints a score with killed mutants (FR-002, FR-004).
- `report-mutation-scores.sh` fails on the report of the VSTest run, on a library without a report and on an empty
  directory, and passes on the MTP report with five survivors (FR-005, FR-006).
- `stryker run frontend/libs/shared/data-access/stryker.config.json` prints a score (FR-003).
- A surviving mutant, applied by hand, leaves the tests green.
- `Roomy.Identity.Tests` still passes under VSTest and collects coverage (FR-009).
- The workflow runs once by `workflow_dispatch` after the merge (FR-001). This cannot be shown before it.

## Out of scope

- New tests for the survivors, a minimum score, and a trend over time.
- Mutating infrastructure, API hosts or components.
