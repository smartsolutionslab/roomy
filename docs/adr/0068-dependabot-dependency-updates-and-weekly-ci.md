# 0068. Automated dependency updates with Dependabot, and a weekly CI run on main

- **Status:** Accepted
- **Date:** 2026-12-13
- **Deciders:** Heiko Weiß

## Context and problem statement

On 2026-12-10 `main` turned red without a commit. New NuGet advisories hit pinned packages, and NuGet audit
fails the restore because every project builds with `TreatWarningsAsErrors`. Nobody noticed. CI runs only on
pull requests and on pushes to `main`, and nothing proposes dependency updates.

Roomy pins versions in five places: `Directory.Packages.props` (Central Package Management, ADR-0043),
`.config/dotnet-tools.json`, `global.json`, `package.json` with `pnpm-lock.yaml`, and the action tags in
`.github/workflows/ci.yml`. Some upgrades are blocked on purpose. EF Core and Npgsql wait for Wolverine 7
(ADR-0066). Angular and Nx majors need `ng update` / `nx migrate`, and Angular's compiler caps TypeScript at
`<6.1` (ADR-0065).

How do updates reach us as pull requests we can review, and how do we notice when `main` breaks without a
commit?

## Decision drivers

- An outside change (an advisory, a new release) shows up within a week, as a pull request that passes the
  same gates as any other change.
- Packages that must move together land in one pull request. Blocked upgrades are not proposed.
- Commit messages pass commitlint, because we rebase-and-merge without squashing (ADR-0010).
- No new GitHub App, token, secret or write permission.

## Considered options

- **Dependabot version updates** (chosen). Built into GitHub and configured by `.github/dependabot.yml`, with
  no app to install. Its `nuget` ecosystem handles Central Package Management with transitive pinning and
  `dotnet-tools.json`. `dotnet-sdk` updates the SDK in `global.json` (version updates only; it respects
  `allowPrerelease`). `npm` covers pnpm v7 to v10 workspaces, and `github-actions` covers the workflows.
  Groups and ignore rules cover lockstep sets and blocked majors. Its grouping and commit-message options are
  less flexible than Renovate's, and its NuGet updater writes its own commit header (see *Decision*).
- **Renovate, Mend-hosted app.** Richer grouping presets, a dependency dashboard, and lower-case semantic
  commits. Rejected because an organization owner must install the Mend Renovate GitHub App, which then runs
  on Mend's infrastructure with write access to the repository.
- **Renovate, self-hosted** as a scheduled GitHub Actions job. No third party, but it needs a credential with
  write access (a personal access token or our own GitHub App) stored as a secret, and we would own its
  upgrades and its runtime. Rejected for that cost.
- **A scheduled CI run only.** It catches a red `main` but proposes nothing. Not enough on its own, so it is
  part of the chosen option.

## Decision

- **Dependabot version updates, weekly** (Monday 06:00 Europe/Berlin), configured in `.github/dependabot.yml`:
  - `nuget` at `/`: `Directory.Packages.props` and `.config/dotnet-tools.json`;
  - `dotnet-sdk` at `/`: the SDK version in `global.json`;
  - `npm` at `/`: the pnpm workspace (`package.json` and `pnpm-lock.yaml`);
  - `github-actions`: the action tags in the workflows.

  There is no `docker` entry: the repository has no Dockerfile or compose file, and Aspire chooses the
  container images.
- **Groups**, so each lockstep set lands as one pull request:
  - NuGet: Aspire (`Aspire.*`, including the Keycloak preview); ASP.NET Core with `Microsoft.Extensions.*` and
    `Microsoft.Bcl.*`, which ship in the same .NET servicing release; EF Core, Npgsql, Wolverine and JasperFx,
    whose majors are coupled from Wolverine 7 on (ADR-0069); OpenTelemetry; the .NET test tooling, including
    ReportGenerator.
  - npm: Angular (`@angular/*`, `@angular-devkit/*`, `@schematics/angular`, `angular-eslint`); Nx (`nx`,
    `@nx/*`); Vitest with Analog; typescript-eslint; and the remaining development dependencies, minor and
    patch only.
  - All GitHub Actions in one group.

  Every other update, and every major update outside a group, gets a pull request of its own. Open pull
  requests are capped per ecosystem.

  Dependabot assigns a dependency to its *most specific* matching group, not the first one listed, and it
  ranks a group without patterns above a wildcard pattern. The catch-all development group therefore
  excludes every package of the npm lockstep groups. Without that, it took their minors and split their majors
  into single pull requests: Analog 3 arrived apart from Vitest 5 (#293, #297, #299) and failed on its own.
- **Ignored updates.** `dependabot.yml` states the reason next to each rule:
  - ~~EF Core and Npgsql majors, until Wolverine 7 is GA (ADR-0066).~~ Lifted by ADR-0069, which moved them
    together with Wolverine 7. Their majors now arrive in the shared group.
  - Angular and Nx majors. They move with `ng update` / `nx migrate` and their migrations (ADR-0065).
  - TypeScript minors and majors. Angular 22's compiler accepts only `>=6.0 <6.1`, and TypeScript 7 is the npm
    `latest` tag (ADR-0065).
  - ESLint majors. ESLint 10 needs a replacement for `eslint-plugin-import`, a tracked follow-up (ADR-0065).
  - `@types/node` majors. The types follow Node 24 LTS (ADR-0065).
  - ~~xunit majors. xunit.v3 4.x is a migration of its own; Dependabot proposed only part of the xunit set (#303),
    which fails restore with NU1608.~~ Lifted by ADR-0074, which moved the set to xunit.v3 4. Its majors now
    arrive in the test-tooling group.
  - JasperFx, since 2026-12-28: Wolverine decides its version, and Dependabot raised it past that (PRs #368 and
    #387). A Wolverine update that needs a newer JasperFx raises it by hand in the same PR.
- **Commit messages.** Headers read `build(deps): …`, `build(deps-dev): …` for npm development dependencies,
  and `ci(deps): …` for actions. The NuGet updater builds its header from the prefix alone and ignores
  `include: scope`, so its prefix is the literal `build(deps)`. It also always capitalises the verb
  (`build(deps): Bump …`), which commitlint's `subject-case` rule rejects, and no option changes that.
  The npm and Actions updaters copy the capitalisation they find in recent history, so once the NuGet
  commits landed they wrote `Bump …` too (update below).
  `commitlint.config.mjs` therefore ignores exactly the commits that carry Dependabot's `Signed-off-by` trailer
  *and* a `build(deps): Bump …`, `build(deps-dev): Bump …` or `ci(deps): Bump …` header of at most 100
  characters. This is a gate exception under golden rule 3. Every other commit, human or bot, is linted in
  full. Long body lines pass, because commitlint already exempts long lines that contain a URL.
- **A weekly CI run on `main`.** `ci.yml` also runs on a schedule (Mondays at 03:23 UTC, before the Dependabot
  run) and on `workflow_dispatch`, for an on-demand check. On those runs:
  - the .NET jobs restore (with NuGet audit), build and test in full;
  - the Nx job skips `nx-set-shas` and runs `nx run-many -t lint test build --skip-nx-cache`, because
    `affected` would find nothing new and the cache would replay the last push;
  - the commitlint job is skipped, as it runs on pull requests only.

  Scheduled and manual runs have their own concurrency group, so a push to `main` cannot cancel a queued one.
- **The NuGet cache key** hashes `Directory.Packages.props` and `.config/dotnet-tools.json` as well, so a
  version bump saves a fresh cache instead of restoring the stale one forever.

## Consequences

**Positive**
- A `main` turned red by an outside change shows up within a week.
- Dependency updates arrive as pull requests that pass the full gate suite.
- Lockstep sets cannot drift apart across separate pull requests, and blocked upgrades create no noise.
- Nothing new to install or store. Dependabot's pull request runs get a read-only `GITHUB_TOKEN` and no Actions
  secrets, and CI needs neither.

**Negative / trade-offs**
- Pull requests to review and merge every week.
- A bump that changes generated output (the Wolverine codegen, the OpenAPI specs or the generated client) fails
  its drift gate until someone pushes the regenerated files to the Dependabot branch. Once someone else has
  pushed to it, Dependabot stops rebasing that branch.
- The commitlint exception trusts a trailer that anyone could write. It is limited to a header shape that the
  other rules would accept anyway.
- Each ignore rule stays until someone removes it by hand.
- In a public repository, GitHub disables scheduled workflows after 60 days without activity. It notifies only
  the person who last edited the cron line when a scheduled run fails.

**Follow-ups**
- Dependabot alerts are on for the repository, but Dependabot security updates are off. An admin decides
  whether to turn them on.
- Remove each ignore rule when its block lifts: ~~Wolverine 7 GA (EF Core, Npgsql)~~ (done, ADR-0069), the
  ESLint 10 slice, and an Angular release that admits a newer TypeScript. ~~The xunit.v3 4 migration~~ (done,
  ADR-0074).
- Remove the commitlint exception if Dependabot's updaters start writing a lower-case verb.

## Update (2026-12-21): the exception covers every Dependabot header

The exception first covered only `build(deps): Bump …`, because the npm and Actions updaters had written
`bump …` in lower case (#292, #296, #306). Dependabot's npm and Actions updaters copy the capitalisation of
recent commits, and once the NuGet `Bump …` commits were on `main`, the 2026-12-21 run wrote
`build(deps-dev): Bump …` (#319, #320, #322). Those commits failed `subject-case`. The exception now accepts
the same trailer with any of the three Dependabot headers, `build(deps)`, `build(deps-dev)` and `ci(deps)`,
still within the 100-character header limit.
