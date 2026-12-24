# 0075. Check the coverage floor per assembly in CI, on the unit shard

- **Status:** Accepted
- **Date:** 2026-12-24
- **Deciders:** Heiko Weiß

## Context and problem statement

ADR-0022 sets a line and branch coverage floor on domain and application code as a merge gate.
`docs/testing-strategy.md` named the mechanism: a test project imports
`backend/tests/coverage/CoverageGate.props`, and `coverlet.msbuild` fails its `dotnet test` below 85%. No
project ever imported the file, so nothing enforced the floor. `Organization.Application` stood at 48.1%
line and 26.5% branch.

Trying the file on `Roomy.Organization.Tests` showed that it does not work as documented:

- Restore fails with NU1008: the file sets a package version, and the repo uses Central Package Management.
- With the version moved to `Directory.Packages.props`, the gate runs, also with `--no-build` and next to
  `--collect "XPlat Code Coverage"`. But `CoverageInclude` has no effect when it is set after the import, as
  the file's own example does. The gate then measures all four Roomy assemblies in the test output.
- `ThresholdStat=total` adds those assemblies up, so a strong one hides a weak one.

How should CI enforce the floor?

## Decision drivers

- Each assembly is judged on its own.
- A missing assembly or an empty report fails the gate. It must not pass because there was nothing to check.
- The gate and the published report show the same numbers.
- One small mechanism, in one place.

## Considered options

- **Check the collected coverage in the CI `coverage` job** (chosen). ReportGenerator, already pinned in the
  tool manifest, merges the files into a JSON summary. A short script compares each expected assembly.
- **Repair `CoverageGate.props`.** With a central version, the import order fixed and
  `ThresholdStat=minimum`, it can judge each assembly it finds. But it still passes when one of two expected
  assemblies is missing. It instruments the same assemblies a second time next to the collector, and it
  keeps a second copy of the exclusions. ADR-0074 also plans to leave VSTest, and `coverlet.msbuild` goes
  with it. Rejected.
- **ReportGenerator's own minimum thresholds.** They apply to the whole report, not to each assembly.
  Rejected.

## Decision

- `backend/tests/coverage/check-coverage-floor.sh` holds the floor (85%) and the names of the six gated
  assemblies: domain and application of identity, organization and attendance. It fails if one of them is
  below 85% line or branch, is missing, or has no coverable lines or branches. It compares raw counts, not
  rounded percentages.
- The `coverage` job runs it after the report. The job is renamed to *Coverage report & floor*.
- **Only the unit shard counts.** The floor is there to make sure domain and application logic has unit
  tests (ADR-0022, test pyramid). Integration tests run most handlers through an endpoint, so counting them
  would let a handler without any unit test pass. They stay in the report.
- `CoverageGate.props` is deleted. The floor and the exclusions do not change.

This replaces the mechanism, not the policy: ADR-0022 stays in force. The mentions of `CoverageGate.props`
and `coverlet.msbuild` in ADR-0057 and ADR-0074 are history.

## Consequences

**Positive**
- The floor is enforced, per assembly, on the numbers the report shows.
- If the unit tests of a context are dropped from the unit shard, the gate fails.
- A later move to Microsoft.Testing.Platform only has to keep producing Cobertura files.

**Negative / trade-offs**
- A local `dotnet test` does not fail below the floor. The script has to be run on its own.
- The assembly list is kept by hand. A new context is not gated until its names are added.
- The script needs `bash` and `jq`. Both are on the GitHub runners.

**Follow-ups**
- `main` has no active branch protection, so a red check does not technically stop a merge. When it is
  switched on (ADR-0010), *Coverage report & floor* belongs in the required checks.
