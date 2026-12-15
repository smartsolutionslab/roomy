# 0067. Move to Aspire 17: Microsoft.NET.Sdk AppHosts, AddDotnetProject, and a pinned CLI bundle

- **Status:** Accepted
- **Date:** 2026-12-13
- **Deciders:** Heiko Weiß
- **Amends:** ADR-0043 (the Aspire AppHost version is no longer an `Sdk` attribute outside Central Package
  Management)

## Context and problem statement

Roomy runs on Aspire 13.6.5. The dev AppHost and the six test AppHosts use `Sdk="Aspire.AppHost.Sdk/13.6.5"`.
The services are registered with `AddProject<Projects.X>()` through `ProjectReference`s. The SDK restores DCP
(the orchestrator) and the Dashboard from NuGet. `Directory.Build.props` suppresses ASPIRE010, which flags
exactly that NuGet route.

Aspire 17 (17.0.1) changes this model:

- `Aspire.AppHost.Sdk` is obsolete (ASPIRE012). An AppHost is a plain `Microsoft.NET.Sdk` project that
  references the `Aspire.Hosting.AppHost` package.
- `AddProject<T>()` and `AddCSharpApp()` are obsolete (CS0618). Their replacement is
  `AddDotnetProject(name, path)` from `Aspire.Hosting.Dotnet`.
- A C# AppHost must take DCP and the Dashboard from the **Aspire CLI bundle**. `AspireUseCliBundle` is on by
  default, and turning it off is error ASPIRE013. At build time, the `ResolveAspireCliBundlePaths` target finds
  the bundle and writes its absolute DCP and Dashboard paths into the AppHost assembly. `Aspire.Hosting.Testing`
  reads those paths when a test starts an AppHost. If the path is missing at run time, there is no fallback.
- ASPIRE010 now fires only for AppHosts in languages other than C#, so the suppression has nothing left to do.

The bundle comes from the Aspire CLI. The `AspireCliInvocationMode` property controls where it is found. The
default, `Path`, uses whatever `aspire` is on `PATH`. On a machine with a global CLI of another version (for
example a Homebrew `aspire` 17.0.0), the build stamps that CLI's bundle, so the DCP version depends on the
machine.

## Decision drivers

- Golden rule 3: no suppression of CS0618, ASPIRE012 or ASPIRE013. The deprecated model has to go.
- The same DCP and Dashboard version on every developer machine and in CI, paired with the Aspire hosting
  packages.
- No new global toolchain. Today a developer needs the .NET SDK (pinned in `global.json`), Node and pnpm, and
  a container runtime.
- CI keeps its build-once, test-sharded shape (the test shards run `--no-build` against the build artifact).

## Considered options

- **A. Default `Path` mode.** A global `aspire` is used if present; otherwise the paired CLI runs through `dnx`.
  Rejected because the result depends on what is installed on the machine.
- **B. `DnxPinned` mode** (chosen). The build runs `dnx aspire.cli@<Aspire.Hosting.AppHost version>` from the
  .NET SDK, ignoring any global `aspire`.
- **C. A pinned `aspire` CLI on every machine** (a local tool manifest with `Dnx` mode, or the install script in
  CI and on each developer machine). Rejected because it adds a toolchain install step and a second version
  that must be kept in step with the packages.
- **D. DCP and the Dashboard from NuGet RID packages** (`Aspire.Hosting.Orchestration.<rid>` and
  `Aspire.Dashboard.Sdk.<rid>` with `DcpDir` and `AspireDashboardDir`). It works without the CLI. Rejected
  because it rebuilds the retired SDK mechanism by hand on internal package names, which a later Aspire
  release can drop.
- **E. Stay on 13.6.5.** Rejected because ADR-0066 planned this move, and staying keeps the deprecated SDK
  model.

## Decision

- **Packages.** `Aspire.Hosting.{AppHost, Dotnet, PostgreSQL, RabbitMQ, Testing}` 17.0.1 and
  `Aspire.Hosting.Keycloak` 17.0.1-preview.1.26602.2. Every Aspire version is now a central `PackageVersion`
  in `Directory.Packages.props`, so CPM covers the AppHost version too.
- **AppHosts.** All seven AppHosts use `Microsoft.NET.Sdk` with `Aspire.Hosting.AppHost`. The two that run
  .NET services (the dev AppHost and the saga e2e AppHost) also reference `Aspire.Hosting.Dotnet`. They
  register each service with `AddDotnetProject(name, relativePath)`, which builds the service itself, so their
  `ProjectReference`s to the services are removed. Resource names and launch profiles stay the same.
- **Bundle acquisition.** `Directory.Build.props` sets `AspireCliInvocationMode` to `DnxPinned` for every
  project. It is set unconditionally because `IsAspireHost` is defined in package props, which are imported
  after `Directory.Build.props`. Only the Aspire AppHost targets read it. The first AppHost build on a machine
  runs `dnx aspire.cli@17.0.1 -- setup` and extracts the bundle into `~/.aspire` (or `$ASPIRE_HOME`).
- **`dotnet run` of an AppHost** hands off to the same pinned CLI
  (`dnx aspire.cli@17.0.1 -- run --project …`). The documented command
  `dotnet run --project backend/apps/apphost` stays as it is.
- **The ASPIRE010 suppression is removed.**
- **CI.** Each `dotnet-test` shard runs a new step, *Prepare the Aspire CLI bundle*:
  `dotnet msbuild backend/apps/apphost/Roomy.AppHost.csproj -t:ResolveAspireCliBundlePaths`. It recreates the
  bundle at the path stamped by the build job, without compiling. The workflow also sets
  `ASPIRE_CLI_TELEMETRY_OPTOUT` next to the existing .NET telemetry opt-out.
- **Forced by restore.** `OpenTelemetry.Exporter.OpenTelemetryProtocol` and `OpenTelemetry.Extensions.Hosting`
  move from 1.17.0 to 1.18.0. Aspire 17.0.1 requires at least 1.18.0, and transitive pinning turns the older
  central version into NU1109. The instrumentation packages stay on 1.16.0.
- **Scalar.Aspire stays on 0.11.6.** Its declared range admits Aspire 17, and every Aspire member it references
  still resolves in 17.0.1.
  - **Note (2026-12-15):** PR #304 has since moved Scalar.Aspire to 1.6.0; see the follow-ups.

## Consequences

**Positive**
- No obsolete Aspire API and no suppression. The AppHost version moves in one place with the other packages.
- DCP and the Dashboard are paired with the hosting packages on every machine and in CI. A global `aspire` of
  another version cannot leak in.
- Nobody installs an Aspire CLI or workload. `dnx` ships with the .NET SDK.

**Negative / trade-offs**
- The first AppHost build needs nuget.org and writes about 370 MB into `~/.aspire`. Build output carries
  absolute, machine-local bundle paths, so CI prepares the bundle again in each test shard.
- Each time the CLI extracts the bundle, it deletes `~/.aspire/dashboard` as a "legacy" folder. The Dashboard
  keeps its persisted runs there, so their history is lost. This happens on the first build and after any
  reset, and the folder may also hold runs from other projects. This is an Aspire 17.0.x bug, fixed upstream
  by microsoft/aspire#21459 (*Preserve dashboard data during bundle legacy layout cleanup*). The fix is on
  Aspire's `main` for 17.1 and is not backported to 17.0.x. Roomy accepts the risk until 17.1 rather than
  redirect the bundle with a build target of its own. The READMEs and `CONTRIBUTING.md` tell developers to
  back up `~/.aspire/dashboard` before the first AppHost build, before a reset, and before an Aspire version
  bump.
- `~/.aspire/bundle` is shared by everything that runs as the same user. The build does not refresh a bundle
  that is already there, and other Aspire tools can re-point it to another version. To reset it, delete
  `~/.aspire/bundle` and `~/.aspire/.aspire-bundle-version`, then rebuild an AppHost.
- `AddDotnetProject` builds its projects (one coordinated build) when the AppHost starts, and it offers no
  option to skip that. The saga e2e shard therefore compiles the four services again at test time, so CI's
  "compile once" no longer holds for that shard.
- Aspire 17 moves the default container images: Postgres 18.3 → 18.6, RabbitMQ 4.3 → 4.4, Keycloak 26.6 → 26.8.
  The persistent dev volumes are upgraded in place on first start. Keycloak migrates its schema and cannot go
  back, so a branch still on Aspire 13.6 should not reuse a volume that Keycloak 26.8 has migrated.
- The Keycloak integration is still a preview package.

**Follow-ups**
- ~~Scalar.Aspire 1.x, which targets Aspire 17, as a separate bump.~~ Done on 2026-12-15 in PR #304:
  Scalar.Aspire 0.11.6 → 1.6.0. In the dev AppHost the `scalarapi/aspire-api-reference:1.6.0` container
  served the reference, and all three APIs' OpenAPI documents loaded through its `/scalar-proxy`.
- Aspire 17.1 (or a 17.0.x release that carries microsoft/aspire#21459). Then remove the
  `~/.aspire/dashboard` backup warning from the READMEs and `CONTRIBUTING.md`.
