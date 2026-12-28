# Architecture Decision Records

This directory captures the significant architectural decisions for Roomy, in
[MADR](https://adr.github.io/madr/) format.

## Why

Agents (and humans) need the *why* behind the structure, not just the code. An ADR is
the durable record of a decision, its context, and its consequences, so future changes
are made with the original reasoning in view.

## When to write one

Write an ADR for any decision that changes structure, introduces or removes a
dependency, sets a cross-cutting pattern, or would be expensive to reverse. Routine,
local choices do not need one.

ADRs are written **before** the implementing code, not after.

## How

1. Copy `0000-template.md` to `NNNN-short-title.md` (next free number, kebab-case).
2. Fill it in. Keep it concise — a screen, not an essay.
3. Set status to `Proposed`, open the PR, and move to `Accepted` on merge.
4. Decisions are immutable once accepted. To change one, write a new ADR that
   `Supersedes` it and mark the old one `Superseded by NNNN`.

## Index

| ADR | Title | Status |
|---|---|---|
| [0001](0001-record-architecture-decisions.md) | Record architecture decisions | Accepted |
| [0002](0002-nx-monorepo-with-enforced-module-boundaries.md) | Nx monorepo with enforced module boundaries | Accepted |
| [0003](0003-clean-architecture-and-ddd-bounded-contexts.md) | Clean Architecture and DDD bounded contexts | Accepted |
| [0004](0004-dotnet-aspire-for-orchestration.md) | .NET Aspire for orchestration and composition | Accepted |
| [0005](0005-own-dispatch-and-messaging-abstractions.md) | Own the dispatch and messaging abstractions; defer Wolverine to the edge | Accepted |
| [0006](0006-yarp-as-api-gateway-and-bff.md) | YARP as API gateway and BFF | Accepted |
| [0007](0007-angular-with-signal-based-components.md) | Angular with signal-based components | Accepted |
| [0008](0008-pnpm-as-javascript-package-manager.md) | pnpm as the JavaScript package manager | Accepted |
| [0009](0009-test-driven-development-as-default-discipline.md) | Test-driven development as the default implementation discipline | Accepted |
| [0010](0010-trunk-based-development-with-rebase-and-merge.md) | Trunk-based development with rebase-and-merge and per-commit Conventional Commits | Accepted |
| [0011](0011-single-tenant-first-release-database-per-tenant-target.md) | Single-tenant first release, database-per-tenant as the target | Accepted |
| [0012](0012-ef-core-persistence-hand-rolled-event-store.md) | EF Core for persistence; hand-rolled event store on PostgreSQL for event-sourced contexts | Accepted |
| [0013](0013-keycloak-oidc-bff-security-pattern.md) | Authentication via self-hosted Keycloak (OIDC) with the BFF security pattern | Accepted |
| [0014](0014-microservices-one-service-per-context.md) | Microservices — one service per bounded context | Accepted |
| [0015](0015-rabbitmq-message-broker.md) | Transport-agnostic messaging: RabbitMQ default, Azure Service Bus and AWS selectable | Accepted |
| [0016](0016-single-angular-app-feature-libraries.md) | Single Angular app with feature libraries per context | Accepted |
| [0017](0017-host-on-azure-container-apps.md) | Host on Azure, with Azure Container Apps as the compute target | Accepted |
| [0018](0018-rest-openapi-grpc-later.md) | REST/JSON with OpenAPI now; gRPC reserved for hot internal paths | Accepted |
| [0019](0019-frontend-tooling.md) | Frontend tooling: NgRx SignalStore, vanilla CSS (deferring preprocessors), Vitest | Accepted |
| [0020](0020-frontend-validation-policy.md) | Frontend validation: trust the OpenAPI-generated client, validate only untrusted input | Accepted |
| [0021](0021-angular-cdk-headless-components.md) | UI on Angular CDK + headless components, styled with own CSS | Accepted |
| [0022](0022-testing-strategy.md) | Testing strategy: TDD pyramid, coverage as a diagnostic, mutation testing, Playwright e2e, contract tests | Accepted |
| [0023](0023-ai-posture-and-mcp-server.md) | AI posture: product features deferred, architecture AI-ready, MCP server for agent access | Accepted |
| [0024](0024-frontend-localization-accessibility.md) | Frontend baselines: localization (Transloco, DE + EN) and WCAG 2.2 AA accessibility | Accepted |
| [0025](0025-user-employee-provisioning-saga.md) | User/Employee provisioning across Identity and Organization | Proposed |
| [0026](0026-attendanceday-aggregate-granularity.md) | AttendanceDay aggregate granularity (CompanyId + Date) | Proposed |
| [0027](0027-upgrade-to-angular-22.md) | Upgrade the frontend to Angular 22 (ahead of Nx support) | Accepted; peer override superseded by 0065 |
| [0028](0028-nx-cloud-remote-caching-deferred.md) | Defer Nx Cloud remote caching | Accepted |
| [0029](0029-migrate-tests-to-xunit-v3.md) | Migrate the .NET test suite from xUnit v2 to xUnit v3 | Accepted |
| [0030](0030-frontend-served-through-the-gateway-single-origin.md) | Serve the Angular SPA through the gateway as a single origin | Accepted |
| [0031](0031-integration-event-contract-strategy.md) | Integration-event contract strategy: per-context published language | Proposed |
| [0032](0032-domain-events-on-aggregates.md) | Domain events raised by aggregates, collected and dispatch-deferred | Proposed |
| [0033](0033-dedicated-database-migration-runner.md) | A dedicated migration runner creates databases and applies EF migrations | Proposed |
| [0034](0034-wolverine-static-code-generation.md) | Wolverine runs from pre-generated (static) code, not a runtime compiler | Proposed |
| [0035](0035-frontend-feature-library-structure.md) | Frontend feature-library structure and Nx tags | Accepted |
| [0036](0036-openapi-client-codegen.md) | OpenAPI client codegen: build-time spec emit, ng-openapi-gen, drift-gated in CI | Proposed |
| [0037](0037-integration-events-via-domain-event-outbox-drain.md) | Integration events published by draining domain events into the outbox at commit | Proposed |
| [0038](0038-occupancy-read-side-inline-projection.md) | Occupancy read side: inline synchronous projection into materialized read models | Proposed |
| [0039](0039-event-sourced-write-model.md) | Event-sourced write model: aggregate base, repository, and optimistic-retry | Proposed |
| [0040](0040-shared-frontend-route-guards.md) | Shared frontend route guards and not-authorized view | Accepted |
| [0041](0041-rabbitmq-conventional-routing-and-no-retry-strategy.md) | Route integration events by convention; no EF retry strategy with the Wolverine outbox | Proposed |
| [0042](0042-scalar-api-docs-keycloak-oauth.md) | Interactive API docs with Scalar and a dev-only Keycloak OAuth try-it-out | Accepted |
| [0043](0043-central-package-management.md) | Central Package Management for NuGet versions | Accepted |
| [0044](0044-cursor-keyset-pagination.md) | Cursor/keyset pagination for endless lists | Accepted |
| [0045](0045-shared-keycloak-auth-and-unit-of-work-contract.md) | Share the Keycloak JWT bearer composition and the IUnitOfWork port | Accepted |
| [0046](0046-shared-error-to-http-mapping.md) | One shared domain-Error → HTTP mapping at the API edge | Accepted |
| [0047](0047-brand-identity-orange-tokens-dark-theme.md) | Brand identity: vivid-orange two-accent tokens, sunset gradients, dark theme, sidebar shell, and monogram logo | Accepted |
| [0048](0048-frontend-design-system-shared-ui.md) | Frontend design system in shared-ui: global tokens/base + primitive directives and components | Accepted |
| [0049](0049-endpoint-dto-request-response-subfolders.md) | API-host endpoint DTOs live in Request/ and Response/ subfolders | Accepted |
| [0050](0050-endpoint-dto-short-names-reconstructed-schema-ids.md) | Endpoint DTOs drop the folder-redundant suffix; the OpenAPI schema id is reconstructed | Accepted |
| [0051](0051-application-commands-queries-handlers-folders.md) | Application use cases split into Commands/ and Queries/ with a Handlers/ subfolder | Accepted |
| [0052](0052-nsubstitute-for-test-doubles.md) | NSubstitute for test doubles in unit tests | Accepted |
| [0053](0053-current-user-edge-and-administrator-role-constant.md) | Read the current user once at the API edge; one administrator-role constant | Accepted |
| [0054](0054-configured-business-clock-for-company-today.md) | A configured business clock for the company-local "today" | Accepted |
| [0055](0055-optimistic-concurrency-retry-in-the-attendanceday-repository.md) | Optimistic-concurrency retry lives in the AttendanceDay repository, not the handlers | Accepted |
| [0056](0056-order-insensitive-wolverine-codegen-verification.md) | Verify committed Wolverine codegen order-insensitively | Accepted |
| [0057](0057-backend-folder-layout.md) | Nest all backend (.NET) projects under backend/ | Accepted |
| [0058](0058-roomy-user-id-token-claim.md) | Carry the Roomy UserIdentifier as a token claim; resolve the current user from it | Accepted |
| [0059](0059-defaultadmin-bootstrap-organization-led.md) | DefaultAdmin bootstrap is organization-led | Accepted |
| [0060](0060-feature-local-presentational-components.md) | Feature-local presentational components; the page stays the single smart orchestrator | Accepted |
| [0061](0061-per-service-listener-queues.md) | Per-service listener queues for fan-out integration events | Accepted |
| [0062](0062-malformed-request-validation-throws.md) | Malformed-request input throws an Argument exception mapped to 400 | Accepted |
| [0063](0063-employee-credential-provisioning-without-plaintext-on-the-bus.md) | Provision employee credentials without a plaintext password on the bus | Accepted |
| [0064](0064-outbox-adapter-defers-to-ambient-handler-transaction.md) | The Wolverine outbox adapter defers commit to an ambient message-handler transaction | Accepted |
| [0065](0065-frontend-toolchain-node-24-and-nx-24.md) | Frontend toolchain on Node 24 LTS and Nx 24, without the Angular peer override | Accepted |
| [0066](0066-dotnet-11-staged-backend-migration.md) | Move the backend to .NET 11 in stages, with OpenAPI documents pinned to 3.1 | Accepted |
| [0067](0067-aspire-17-dotnet-sdk-apphosts-pinned-cli-bundle.md) | Move to Aspire 17: Microsoft.NET.Sdk AppHosts, AddDotnetProject, and a pinned CLI bundle | Accepted |
| [0068](0068-dependabot-dependency-updates-and-weekly-ci.md) | Automated dependency updates with Dependabot, and a weekly CI run on main | Accepted |
| [0069](0069-wolverine-7-ef-core-11-npgsql-11-in-lockstep.md) | Move Wolverine 7, EF Core 11 and Npgsql 11 together, in one lockstep set | Accepted |
| [0070](0070-fuzzy-employee-search-trigram.md) | Typo-tolerant employee name search via Postgres trigrams (pg_trgm) | Accepted |
| [0071](0071-shared-cursor-list-paging-helper.md) | Shared cursorList paging helper for keyset lists | Accepted |
| [0072](0072-router-config-driven-navigation.md) | Navigation derived from the router config, with role inferred from the route guard | Accepted |
| [0073](0073-provisioning-failure-retry-policy.md) | Retry transient provisioning failures instead of swallowing them | Accepted |
| [0074](0074-xunit-v3-4-on-vstest.md) | Move to xunit.v3 4 as one set, and keep running it under VSTest | Accepted |
| [0075](0075-coverage-floor-checked-per-assembly-in-ci.md) | Check the coverage floor per assembly in CI, on the unit shard | Accepted |
| [0076](0076-version-renames-to-order-integration-events.md) | Order events about changing state by a version from the publishing aggregate | Accepted |
| [0077](0077-shared-mutation-state-helper.md) | Shared mutation() helper for actions that change something | Accepted |
| [0078](0078-error-codes-centralized-per-context.md) | Keep the error codes as they are and define them in one place per context | Accepted |
| [0079](0079-identifiers-and-text-value-objects-stay-hand-written.md) | Identifiers and text value objects stay hand-written | Accepted |
| [0080](0080-end-the-keycloak-session-at-sign-out.md) | End the Keycloak session at sign-out by no longer requesting offline access | Accepted |
| [0081](0081-error-response-names-the-rejected-field.md) | An error response may name the rejected field | Accepted |
