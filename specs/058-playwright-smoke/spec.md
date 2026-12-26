# Feature Specification: One Playwright smoke test against the real stack

**Feature Branch:** `test/playwright-smoke`
**Status:** Implemented; the stack has not run yet, its first run is in CI
**Created:** 2026-12-26
**Bounded context:** none; test tooling and CI
**Issue:** #24 (the mutation half is `057`)

## Summary

No test drives the SPA, the gateway, Keycloak and the APIs together, although ADR-0022 asks for a smoke test per pull
request. This slice adds one test of the most important journey. No production code changes.

## Requirements

- **FR-001:** The test SHALL sign in an employee through the gateway and Keycloak's sign-in page, book a place, and
  find that place under "My reservations" with its office, room and date.
- **FR-002:** The test SHALL run against the production build of the SPA, the real gateway, the three APIs, Keycloak,
  Postgres and RabbitMQ. Nothing SHALL be mocked.
- **FR-003:** Every wait SHALL be bounded. The test SHALL contain no fixed delay.
- **FR-004:** WHEN the job fails, THEN the Playwright trace and the logs of all services SHALL be an artifact, and the
  end of the service log SHALL be in the job log.
- **FR-005:** The test SHALL run in a CI job of its own, on the output of the `dotnet-build` job.
- **FR-006:** The test code SHALL be type-checked and linted.

## Decisions

- **An app host of its own, `backend/tests/smoke-e2e-apphost`**, like the other test suites have. The development app
  host keeps its data in named volumes and leaves the SPA and the seeder to be started by hand. This one has no
  volumes and starts everything in order: migrations, seeder, APIs and SPA, then the gateway. When the gateway answers,
  the stack is up.
- **The dev seeder provides the office, the room and the employee.** Creating an office through the API does not work
  on a fresh stack: organization gives the company it creates a new identifier, attendance only shows the rooms of
  the configured `Attendance:CompanyId`, and nothing makes the two equal. The seeder writes the same identifier to
  both, and the organization API starts after it, so it does not create a second company.
- **`vite preview` serves the built SPA** on port 4200, where the gateway's Development route already points
  (ADR-0030). The gateway cannot serve the files itself yet (#90). When it can, the `web` resource goes away and the
  test covers the production path.
- **Playwright starts the app host** and waits up to ten minutes for `/bff/user`. The program is the compiled one from
  the build job, so no Aspire CLI is involved. The app host still builds the service projects when it starts (ADR-0067).
- **The job builds the SPA itself.** That takes seconds; waiting for an artifact of the Nx job would take longer.
- **No retry.** The booking is made once per stack, so a retry would fail on "already reserved" and hide the cause.

## Acceptance

- Against a stand-in for the gateway, with the real SPA, the test passes, and it fails when the stand-in forgets the
  booking (FR-001). This checks the test, not the stack.
- Keycloak 26.8 with the committed realm serves a sign-in page with the fields that the test fills in.
- The job *Playwright smoke test* passes in CI (FR-001 to FR-005). Its first run found
  that the reservation history hid upcoming reservations (spec 061); with that fix it passes.

## Out of scope

- More journeys, the nightly full suite, other browsers, and a programmatic sign-in helper; one test needs none.
- Making the company identifiers of organization and attendance agree on a fresh stack.
