# Testing Strategy

Authoritative for how Roomy is tested. TDD is the discipline (ADR-0009); this document is
the full pyramid, the tooling, the coverage policy, and the quality signals. Language-
specific conventions (test naming, AAA, builders, runners) live in
`docs/coding-standards/`.

## Principles

- **Test-first.** Tests precede implementation — red, green, refactor (ADR-0009).
- **Pyramid shape.** Most value at the bottom (fast, pure unit tests), very little at the
  top (slow e2e). Push everything provable down the pyramid.
- **Coverage is a diagnostic, not a target.** The real quality signal is the mutation
  score, not a coverage percentage.
- **Agent discipline.** Never write tests that execute code without asserting behaviour to
  hit a number; never skip or suppress to go green; don't accumulate e2e.

## The pyramid

| Layer | What | Tooling | CI |
|---|---|---|---|
| **Unit** | Domain + application logic; pure and fast; the bulk of tests | xUnit (.NET), Vitest (TS) | gated (affected) |
| **Integration** | Per service: real persistence, event store, messaging | xUnit + Testcontainers | gated (affected) |
| **Architecture** | Dependency rule, no framework in the core, cross-context-by-ID, value-object conventions | NetArchTest | gated |
| **Component** | Angular components — behaviour via the DOM, not implementation details | Vitest + Angular Testing Library | gated (affected) |
| **Contract** | BFF/service seams: provider verifies it serves its OpenAPI spec; consumer uses the typed generated client; async event schemas verified between publisher and consumer | OpenAPI verification (+ Pact if consumer-driven contracts are wanted) | gated (fast) |
| **E2e** | A few critical full-stack user journeys | Playwright | smoke per PR, full suite nightly |

Contract tests are what let the e2e layer stay thin: they catch integration breakage
cheaply at the seams, so e2e is reserved for genuine end-to-end journeys.

**Test framework and runner.** .NET test projects reference **xunit.v3 4** in its `xunit.v3.mtp-off` package,
with `xunit.runner.visualstudio` and `Microsoft.NET.Test.Sdk`, and run under VSTest with `dotnet test`
(ADR-0074). Do not reference `xunit.v3` itself. It brings Microsoft.Testing.Platform v2, and `dotnet test` in
VSTest mode then fails on the .NET 10+ SDK.

**Assertions.** .NET tests assert with **Shouldly** (free, MIT) — `actual.ShouldBe(expected)`,
`Should.Throw<T>(...)` — for readable failures, not raw xUnit `Assert.*`. FluentAssertions v8
is a paid commercial license and is **not** used. TS/Angular tests use Vitest's built-in `expect`.

**Test doubles.** .NET **unit** tests stub and verify ports with **NSubstitute** (free, MIT;
ADR-0052) — `Substitute.For<IPort>()`, `port.Method(Arg.Any<…>()).Returns(Result.Success(value))`,
`await port.Received(1).Method(expected, …)` / `DidNotReceive()`, and `Arg.Do<T>(list.Add)` to
capture arguments. Assertions stay in the Assert (Shouldly), never inside a double. Integration/e2e
tests run against the real Aspire-composed stack and do **not** mock.

## E2e (Playwright)

- **Thin and critical-path only** — e.g. log in → book a desk → see attendance. Not
  feature coverage.
- **Against the real stack composed by .NET Aspire** — the app host stands up the
  services, Keycloak, Postgres, and RabbitMQ; Playwright drives the real SPA + BFF, not
  mocks. Same in CI.
- **Auth:** a dedicated Keycloak test realm with seeded users and a programmatic login
  helper through the BFF — don't hand-drive the login UI in every test.
- **Eventual consistency:** this is the only layer that validates cross-service journeys
  over async integration events. Assert with polling/explicit waits, **never** `sleep`,
  and keep these tests few.
- **Cadence:** a small smoke subset per PR; the fuller suite nightly.
- **Today:** one smoke test in `frontend/apps/web-e2e`, run by the CI job *Playwright smoke test*. It signs in on
  Keycloak's own page. `backend/tests/smoke-e2e-apphost` composes the stack, and the dev seeder provides the office,
  the room and the employee. There is no nightly suite yet.
- **Run it locally** with Docker running and the development app host stopped (both use the ports 7443 and 4200):
  `dotnet build backend/tests/smoke-e2e-apphost -c Release`, `pnpm exec playwright install chromium`, then
  `pnpm nx run web-e2e:e2e`. Traces and service logs are in `tmp/e2e`.

## Coverage policy

- A **diagnostic, not a target.** Gate only the layer where it's meaningful.
- **Floor of ~85–90% (line *and* branch) on domain + application**, as a merge gate —
  expected to be exceeded naturally by TDD, not padded toward.
- **Reported but not gated** on infrastructure (integration-test-driven, partly glue) and
  UI (cover logic, not template rendering).
- **Exclude** the OpenAPI-generated client, EF migrations, the composition root / Aspire
  app host, and DTOs/records without behaviour.
- Measured **per assembly**, so a strong assembly cannot hide a weak one. Tools: Coverlet (.NET),
  Vitest coverage (TS).

### Enforcement (issue #14, ADR-0075)

- **.NET** — every test project collects coverage with `coverlet.collector` and
  `coverlet.runsettings` (the policy exclusions). The CI job *Coverage report & floor* reports it
  for all shards, then runs `backend/tests/coverage/check-coverage-floor.sh` on the **unit** shard's
  files. The script fails when one of the six domain and application assemblies is below
  85% line or 85% branch, is missing from the report, or has nothing to cover.
  - **Integration tests do not count.** The floor asks for unit tests of domain and application
    logic; an endpoint test that passes through a handler must not stand in for them.
  - **A new context** adds its domain and application assembly names to the list in the script, and
    its unit test project to the unit shard in `ci.yml`.
  - **No test project is left out.** `backend/tests/check-test-shards.sh` fails CI when a project that
    references `Microsoft.NET.Test.Sdk` runs in no shard of `ci.yml`, or in more than one.
  - **Run it locally** after `dotnet tool restore`: run the unit shard's `dotnet test` command from
    `ci.yml` for each of its projects into an empty results directory, then pass that directory to
    the script. It needs `jq`.
- **TS/Vitest** — deferred until the first JS runtime logic and tests exist (frontend
  app shell, feature libs). The only JS library today (`@roomy/util`) is type-only and
  erased at runtime, so it has no executable lines to cover; a Vitest coverage gate
  lands with the first testable TS, reusing the runner mandated by ADR-0019.

## Mutation testing (the real quality signal)

- **Stryker.NET** (C#) on the **domain + application** libraries, **StrykerJS** (TS) on the shared frontend logic
  (`@roomy/shared-data-access`).
- Run **nightly**, not per-PR (it's slow): `.github/workflows/mutation.yml`, also startable by hand.
- The mutation score — do the tests actually fail when the code is broken? — is the true
  measure of test quality and the antidote to coverage-gaming in agent-written tests.
- **The score is reported, not gated.** Each library's score is in the job summary, and the HTML and JSON reports
  are artifacts. The run fails only when a report is missing or no mutant at all is detected: then the harness is
  broken, not the tests.
- **Run it locally** after `dotnet tool restore`. Results go to the directory you name:
  - `backend/tests/mutation/run-mutation-tests.sh <directory> Roomy.Identity.Domain` for one library, without the
    name for all;
  - `pnpm exec stryker run frontend/libs/shared/data-access/stryker.config.json` (results in `tmp/mutation`).
- **Stryker.NET runs the tests on Microsoft.Testing.Platform.** With xunit.v3 under VSTest it cannot activate its
  mutants. `backend/tests/Directory.Build.targets` swaps the xunit package for this run only (ADR-0074).
- **A new context** adds its two libraries to `run-mutation-tests.sh`.

## What CI gates vs. reports

- **Gated per PR (affected):** build (warnings-as-errors), unit + integration +
  architecture + component + contract tests, lint + Nx boundaries, formatting, the
  domain/application coverage floor, and the e2e smoke subset.
- **Nightly:** full e2e suite, mutation testing.
- **Reported, not gated:** infrastructure/UI coverage, the mutation-score trend.

A gate failure is never resolved by suppressing an analyzer or skipping/deleting a test —
fix the cause.
