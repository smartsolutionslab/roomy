# Contributing to Roomy

Roomy is built primarily by AI agents under human direction. This guide covers the
contribution mechanics. The deeper rules live elsewhere and are authoritative:

- `CLAUDE.md` — the operating contract, golden rules, and work loop.
- `docs/coding-standards/` — C# and TypeScript rules.
- `docs/adr/` — architecture and process decisions (this workflow is ADR-0010).

## Prerequisites

- .NET 11 SDK — 11.0.101, pinned in `global.json` (`rollForward: latestFeature`)
- Node.js — **24 LTS** — and **pnpm**, the only supported package manager
  (do not use npm or yarn)
- Nx (run via `pnpm`)
- No Aspire CLI or workload: AppHost builds fetch the pinned Aspire CLI through `dnx` and unpack
  DCP and the Dashboard into `~/.aspire` (ADR-0067). Back up `~/.aspire/dashboard` before the first
  AppHost build: Aspire 17.0.x deletes it whenever it unpacks the bundle (fixed in Aspire 17.1)

Setup:

```
pnpm install
dotnet restore   # FILL IN: solution path / Nx target
```

## The work loop (summary)

Every change is one story, started in a **fresh agent context**, driven **test-first**:
Specify → Plan → (Tasks) → **Red → Green → Refactor** → Verify → Review & merge. See
`CLAUDE.md` for the full loop and golden rules.

## Branching

- Branch off `main`. Keep branches short-lived — hours to a day or two.
- One story per branch. If it cannot land that fast the story is too big — slice it
  smaller, or hide unfinished behaviour behind a feature flag rather than letting the
  branch live for a week.
- Name the branch for its Conventional Commit type and the issue:
  `feat/123-desk-booking`, `fix/130-overlapping-bookings`, `refactor/...`, `chore/...`.
- `main` is protected; you cannot push to it directly.

## Commits

We do **not** squash. Every commit on a branch lands on `main` as-is and feeds the
changelog, so each commit must stand on its own.

- **Conventional Commits, per commit:** `type(scope): summary` — e.g.
  `feat(attendance): add desk booking`. Types: `feat`, `fix`, `refactor`, `test`,
  `docs`, `chore`, `build`, `ci`.
- **Atomic and clean.** No `wip`, no `fix lint`, no "address review" dumps. Commit in
  meaningful units as you go, or tidy the branch with `git rebase -i` (rebasing onto
  `main`) before opening the PR. GitHub's *Rebase and merge* replays commits as-is — it
  will not clean them for you.
- Enforced per commit by a `commit-msg` hook (commitlint) and a CI check across the PR's
  commit range.

## Pull requests

- One story per PR; small enough to review in one sitting.
- The PR is the human review gate over the agent's work — review intent and domain
  correctness; the gates own formatting and conventions.
- Required to merge: a PR and **green CI** (build, tests, lint + boundaries, formatting).
- Merge with **Rebase and merge** — linear history, no merge commits, no squash. Delete
  the branch afterwards.

## Dependency updates

Dependabot opens dependency update PRs every Monday morning (`.github/dependabot.yml`,
[ADR-0068](docs/adr/0068-dependabot-dependency-updates-and-weekly-ci.md)). It covers the NuGet
versions in `Directory.Packages.props` and `.config/dotnet-tools.json`, the .NET SDK in
`global.json`, the pnpm workspace and the GitHub Actions.

- **Review and merge them like any PR:** green CI, then **Rebase and merge**. Their headers read
  `build(deps): …`, `build(deps-dev): …` or `ci(deps): …`.
- **Grouped updates.** Packages that must move together arrive as one PR: Aspire; ASP.NET Core
  with Microsoft.Extensions; EF Core with Npgsql; Wolverine with JasperFx; OpenTelemetry; the .NET
  test tooling; Angular; Nx; Vitest with Analog; typescript-eslint; the remaining dev dependencies
  (minor and patch); all actions. Everything else gets a PR of its own.
- **Ignored updates.** Some updates are blocked on purpose: EF Core and Npgsql majors until
  Wolverine 7 is GA (ADR-0066); Angular and Nx majors, which go through `ng update` /
  `nx migrate`; TypeScript minors and majors, ESLint majors and `@types/node` majors (ADR-0065);
  xunit majors, until the xunit.v3 4.x migration (ADR-0068).
  `dependabot.yml` gives the reason next to each rule. Add or remove an ignore there, with its
  reason, rather than with an `@dependabot ignore` comment.
- **When a bump fails a gate** (Wolverine codegen, OpenAPI spec or generated-client drift, or a
  needed code change), push the fix to the Dependabot branch as its own Conventional Commit.
  Dependabot stops rebasing a PR once someone else has pushed to it.
- CI also runs on `main` every Monday and on demand (**Run workflow**), so an outside change such
  as a new NuGet advisory turns it red without waiting for a commit.

## Quality gates

Run before marking a story done; also enforced in CI:

```
pnpm nx affected -t lint test build      # TS/Angular + Nx module-boundary lint
dotnet build -warnaserror                # nullable on, analyzers on
dotnet test                              # unit + integration + architecture tests
dotnet format --verify-no-changes        # formatting
```

**FILL IN** the exact Nx target names once the workspace exists. A gate failure is never
resolved by suppressing an analyzer or skipping a test — fix the cause.

## Releases

`main` is always releasable. Releases are tagged on `main`; Nx release derives the
version and changelog from the Conventional Commits. No release branches unless a past
production version ever needs a parallel patch.

## Definition of Done

Per `CLAUDE.md`: every acceptance criterion has a test written *before* its
implementation that now passes; all gates green; ADRs and docs updated if conventions
changed; no unjustified suppressions or skipped tests.
