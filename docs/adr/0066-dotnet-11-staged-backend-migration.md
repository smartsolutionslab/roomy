# 0066. Move the backend to .NET 11 in stages, with OpenAPI documents pinned to 3.1

- **Status:** Accepted
- **Date:** 2026-12-10
- **Deciders:** Heiko Weiß
- **Amends:** ADR-0036 (the OpenAPI version of the emitted documents; the codegen pipeline is unchanged)

## Context and problem statement

The backend targets `net10.0` on SDK 10.0.300. .NET 11 went GA on 2026-11-10 (SDK 11.0.100).
.NET 10 is an LTS release and .NET 11 an STS release, but STS releases now get 24 months of support,
so both reach end of support around November 2028. The next LTS, .NET 12, ships in November 2027.
Moving to .NET 11 therefore buys runtime and ASP.NET Core features, performance, and currency. It
does not buy a longer support window.

The data and messaging stack cannot follow in the same step:

- `Npgsql.EntityFrameworkCore.PostgreSQL` 11.0.0 targets `net11.0` only and requires EF Core 11 and
  Npgsql 11.
- WolverineFx 6.x builds on Weasel 9, which is built against the Npgsql 9/10 line. Npgsql 11 needs
  Wolverine 7 with Weasel 10, and Wolverine 7 is only at `7.0.0-rc.10`.
- EF Core 10 and its Npgsql 10 provider run unchanged on `net11.0`.

ASP.NET Core 11 also brings Microsoft.OpenApi 3.x, which makes OpenAPI **3.2** the default document
version, both at runtime and in the build-time `GetDocument` emit. The typed Angular client is
generated from the committed 3.1 specs (ADR-0036).

## Decision drivers

- Golden rule 5: the smallest safe step. No prerelease dependency, and no major upgrade on the
  persistence or messaging path inside a runtime upgrade.
- An unchanged wire contract. The committed specs stay on OpenAPI 3.1, and the generated client
  stays byte-identical.
- Golden rule 3: every new diagnostic is fixed at its cause, with no suppressions.

## Considered options

- **Stay on .NET 10 LTS until .NET 12.** Viable, because support ends at the same time. Rejected
  because it gives up a year of runtime and ASP.NET Core improvements for no support benefit.
- **Move everything at once** (`net11.0`, EF Core 11, Npgsql 11, Wolverine 7). Rejected because it
  depends on a Wolverine release candidate and upgrades three majors on the persistence and
  messaging path in one change.
- **Move in stages** (chosen). The TFM and ASP.NET Core move now. EF Core, Npgsql and Wolverine
  follow together once Wolverine 7 is GA.

## Decision

- **SDK and TFM.** `global.json` pins SDK `11.0.101` (`rollForward: latestFeature`), the 11.0.1 servicing
  release that fixes CVE-2026-128145 in the 11.0.0 runtime, and
  `Directory.Build.props` sets `net11.0` for every project.
- **ASP.NET Core and Microsoft.Extensions move to 11.x**: `Microsoft.AspNetCore.*` and
  `Microsoft.Extensions.{ApiDescription.Server, Hosting, Http, Options.ConfigurationExtensions}` to
  11.0.1, and `Microsoft.Extensions.{Http.Resilience, ServiceDiscovery, ServiceDiscovery.Yarp}` to 11.1.0.
- **These stay on their current lines until Wolverine 7 is GA:** EF Core 10.0.x, Npgsql EF 10.0.x,
  WolverineFx 6.14.0 and JasperFx 2.13.1. Aspire stays on 13.6.5, because Aspire 17 is its own step.
- **OpenAPI documents are pinned to 3.1** in both places that produce them:
  - `OpenApiOptions.OpenApiVersion = OpenApi3_1` in the shared `AddRoomyApiDefaults`, which sets the
    runtime `/openapi/v1.json`;
  - `OpenApiGenerateDocumentsOptions` = `--openapi-version OpenApi3_1` in each API host, which sets the
    committed spec. The build-time `GetDocument` tool ignores `OpenApiOptions.OpenApiVersion` and
    defaults to 3.2, so it needs the pin passed explicitly.
- **The `Microsoft.OpenApi` 2.7.5 transitive security pin is removed.** `Microsoft.AspNetCore.OpenApi`
  11 requires `Microsoft.OpenApi` >= 3.11.0, which is outside the advisory's range, and the 2.x pin
  would conflict with it.
- **A transitive security pin is added for `Microsoft.Bcl.Cryptography` 11.0.1.** On `net11.0`,
  JwtBearer 11 pulls it in at 10.0.2 through `Microsoft.IdentityModel.Tokens` 8.19.x, and
  GHSA-jhxf-6qff-p2jg (CVE-2026-128145) affects that version. On `net10.0` the older IdentityModel
  chain did not bring it in.
- **The explicit `Microsoft.Extensions.Configuration.Abstractions` reference is removed** from
  `infrastructure-persistence`. On `net11.0` the platform provides it, and restore reports NU1510.

## Consequences

**Positive**
- The services run on the .NET 11 runtime and ASP.NET Core 11, with no prerelease dependency.
- The persistence and messaging stack is unchanged, and the Wolverine codegen stays semantically
  identical (ADR-0056).
- The specs stay on OpenAPI 3.1, and the generated Angular client is byte-identical.

**Negative / trade-offs**
- Mixed major versions until the next stage: ASP.NET Core 11 runs beside EF Core 10, Npgsql 10 and
  Wolverine 6.
- The Microsoft.OpenApi 3.x serializer still changed the spec bytes once. `"openapi"` is now `3.1.2`
  instead of `3.1.1`, and the document-level `tags` array is sorted alphabetically. The specs were
  regenerated with these changes, and the client is unchanged.
- The 3.1 pin lives in two places (the runtime option and the build-time option), and both must
  change together when the project adopts 3.2.
- Choosing STS means another TFM move within a year, when .NET 12 LTS ships.

**Follow-ups**
- ~~Once Wolverine 7 is GA, move EF Core 11, Npgsql EF 11, Wolverine 7, Weasel 10 and JasperFx
  together, and regenerate the Wolverine code.~~ Done in ADR-0069: WolverineFx 7.1.1, JasperFx 3.24.2,
  EF Core 11.0.1, Npgsql EF 11.0.0 with Npgsql 11.0.0, and Weasel 10.0.3.
- Aspire 17, together with the ASPIRE010 suppression it replaces.
- Adopting OpenAPI 3.2 is a separate decision, since it changes the input of the client generator.
