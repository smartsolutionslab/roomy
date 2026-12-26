# 0074. Move to xunit.v3 4 as one set, and keep running it under VSTest

- **Status:** Accepted
- **Date:** 2026-12-22
- **Deciders:** Heiko Weiß

## Context and problem statement

The .NET tests run on xunit.v3 3.2.2 (ADR-0029). The packages are `xunit.v3`, `xunit.v3.extensibility.core`
(for the fixtures in `Roomy.TestSupport`) and `xunit.runner.visualstudio` 3.1.5. CI runs them with
`dotnet test` in VSTest mode: coverage comes from `coverlet.collector` through `--collect "XPlat Code
Coverage"` and `coverlet.runsettings`, and `CoverageGate.props` uses `coverlet.msbuild`. Both work only
under VSTest.

xunit.v3 4.0 is out (4.0.4 today), with xunit.runner.visualstudio 4.0.2 and xunit.analyzers 2.4.0.
Dependabot proposed only part of this set (#303). The extensibility package and the runner went to 4.x
while `xunit.v3` stayed on 3.2.2, and restore failed with NU1608. Since then `dependabot.yml` has ignored
xunit majors (ADR-0068).

The 4.0 release changes these things that matter here:

- `xunit.v3` 4.x depends on `xunit.v3.mtp-v2`, which brings Microsoft.Testing.Platform (MTP) v2. MTP v1
  support is gone. On the .NET 10 SDK and later, MTP v2's MSBuild targets stop `dotnet test` in VSTest mode
  with *"Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and
  later"*. The bump alone builds clean but runs no test.
- Removed or obsoleted APIs: `[assembly: CollectionBehavior]` parallelization options, the
  `ITestCaseOrderer` contract, `TestClassRunner.OrderTestCases`, runner and context constructors, and the
  `Xunit.Runners` namespace. The suite uses none of them. It uses `[Fact]`/`[Theory]`, `IClassFixture`,
  `IAsyncLifetime` and `TestContext.Current.CancellationToken`, which are unchanged.
- xunit.analyzers 2.4.0 raises no new diagnostic under `-warnaserror`.

## Decision drivers

- The three xunit packages move as one set, never apart.
- Every test that ran before still runs and passes, and coverage is still collected (golden rule 3).
- One concern per change: a test-runner migration is not part of a version bump.

## Considered options

- **xunit.v3 4 in its `mtp-off` flavour, still under VSTest** (chosen). xunit publishes `xunit.v3.mtp-off`
  for every 4.x release: the same framework, assertions and analyzers, without the MTP host. With
  `xunit.runner.visualstudio` 4 and `Microsoft.NET.Test.Sdk` the suite runs exactly as before, and the CI
  commands, `coverlet.runsettings` and the coverage gate stay as they are.
- **xunit.v3 4 under MTP v2.** Opt `dotnet test` into MTP in `global.json`
  (`"test": { "runner": "Microsoft.Testing.Platform" }`). Coverage then needs `coverlet.MTP` or
  Microsoft.Testing.Extensions.CodeCoverage instead of `coverlet.collector` and `coverlet.msbuild`. The CI
  test step and its flags also change, and `xunit.runner.visualstudio` goes. That is a runner migration of
  its own. Rejected for this change and kept as a follow-up.
- **`xunit.v3` 4 with `IsTestingPlatformApplication=false`.** Turns off the MTP check through an
  undocumented property and still ships MTP v2 into every test project. Rejected.
- **Stay on 3.2.2.** It stops getting fixes, and the Dependabot ignore stays forever. Rejected.

## Decision

- Use **`xunit.v3.mtp-off` 4.0.4** in place of `xunit.v3`, and move **`xunit.v3.extensibility.core` to 4.0.4**
  and **`xunit.runner.visualstudio` to 4.0.2** in the same change. `Microsoft.NET.Test.Sdk` stays. The tests
  still run with `dotnet test` in VSTest mode, and CI does not change.
- No test source changes. The suite does not use any API that 4.0 removed or changed.
- **Dependabot:** remove the xunit major-version ignore. The `test-tooling` group's `xunit*` pattern covers
  `xunit.v3.mtp-off`, `xunit.v3.extensibility.core` and `xunit.runner.visualstudio`, and no other NuGet group
  matches them, so their majors arrive together in one pull request (ADR-0068).

## Consequences

**Positive**
- The test stack is on the supported xunit line, and Dependabot proposes its majors again.
- Runner, coverage and CI behave exactly as before.

**Negative / trade-offs**
- The package name `xunit.v3.mtp-off` differs from the one in xunit's getting-started guides. A new test
  project must reference it, not `xunit.v3`. With `xunit.v3` the build passes but `dotnet test` fails.
- xunit says `xunit.runner.visualstudio` will probably be deprecated at some point, so VSTest is a holding
  position.

**Follow-ups**
- Move `dotnet test` to Microsoft.Testing.Platform v2 in its own change. That means `global.json`, a coverage
  extension instead of coverlet's VSTest collector and `coverlet.msbuild`, and the CI test step. Go back to
  `xunit.v3` then.
- If Dependabot splits the xunit set again, the restore fails with NU1608 on its pull request. Close it and
  move the set by hand.

## Update (057, mutation tests run on Microsoft.Testing.Platform)

Stryker.NET cannot activate its mutants in xunit.v3 tests that run under VSTest, so the nightly mutation run needs
MTP. `backend/tests/Directory.Build.targets` replaces `xunit.v3.mtp-off` by `xunit.v3.mtp-v2` 4.0.4 when
`MutationTesting=true`, which only `backend/tests/mutation/run-mutation-tests.sh` sets. Everything else still runs
under VSTest as decided above. The follow-up move to MTP makes this swap unnecessary.
