# Feature Specification: Backend namespace convention and unused code

**Feature Branch:** `refactor/backend-conventions`
**Status:** Implemented
**Created:** 2026-12-26
**Bounded context:** none; shared libraries, plus unused members in identity and attendance
**Issues:** #253, backend half of #243

## Summary

Two shared libraries declare types in `Microsoft.*` namespaces, although every Roomy type belongs under
`SmartSolutionsLab.Roomy`. A reader cannot tell from the `using` directives where `AddServiceDefaults` or
`GetRequiredConnectionString` come from. Separately, several backend members have no production caller.
Neither change alters behaviour.

## Requirements

- **FR-001:** No `SmartSolutionsLab.Roomy.*` library SHALL declare a type in a `Microsoft` namespace. An
  architecture test enforces this for every inspected library.
- **FR-002:** The service defaults library SHALL be inspected by the architecture tests. It therefore takes the
  assembly name `SmartSolutionsLab.Roomy.ServiceDefaults`; discovery goes by that prefix.
- **FR-003:** These members SHALL be removed: `ICommandDispatcher`, `IQueryDispatcher`, the `Filter` base record,
  `IAttendanceDayRepository.SaveAsync`, `MessagingOptions.SectionName`, `IUserRepository.ExistsByEmailAsync`, the
  `_ = gateway;` statement in the AppHost and the unused `offices` parameter of the dev seeder.

## Decisions

- **Rename instead of justify.** The types move to `SmartSolutionsLab.Roomy.ServiceDefaults.ServiceDefaultsExtensions`
  and `SmartSolutionsLab.Roomy.Infrastructure.Persistence.ConnectionStringConfigurationExtensions`; callers add a
  `using`.
- **`ExistsByEmailAsync` is removed, not adopted as a pre-check.** Keycloak already decides whether an address is
  taken and reports it as `email_taken`. A second check in the handler would be a second source for the same answer
  and would still race with it.
- **`AttendanceDayRepository.SaveAsync` stays public on the class.** `MutateAsync` is built on it and the integration
  tests arrange data with it. Application code only sees the interface, so it can no longer write its own retry loop
  (ADR-0055).
- `CurrentUser.TryGetUserId`, also named in #243, was already gone.

## Acceptance

- The namespace rule fails for both libraries before the rename and passes afterwards (FR-001, FR-002).
- The solution builds without warnings and the existing tests pass (FR-003). Removing unused code adds no test: the
  compiler proves that nothing refers to it.

## Out of scope

- The frontend half of #243.
