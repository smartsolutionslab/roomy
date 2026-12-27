# Feature Specification: Admin Forms That Answer

**Feature Branch:** `fix/admin-forms`; `fix/link-field-errors` for the rest of #249;
`feat/name-rejected-field` for the rest of #274
**Status:** Implemented for the organization and identity pages; spec 054 covers the attendance pages
**Created:** 2026-12-26
**Bounded context:** `organization` and `identity` (frontend), with helpers in the `shared` frontend library
**Issues:** #248, #249, #273, #274, #275, parts of #246, #259 and #271. Amends specs 018 and 020.
**Decisions recorded in:** ADR-0077 (mutation state), amendment to ADR-0060 (form ownership), ADR-0081 (`field`)

## Problem

- A slow request can be sent twice. A double click hires the same person twice (#259).
- Every page keeps its own set of booleans for a failed action (#246), and some branch on the HTTP status, which
  mixes up different failures (#275).
- Saving an empty office name does nothing and says nothing (#249). The forms of the offices page are created by
  the page and passed down through two components (#273).
- The admin types the initial password blind, although it has to be passed on. A password that Keycloak refuses is
  accepted here and fails later, out of sight (#274).
- Success messages on two pages are often not announced by screen readers, because the live region is added
  together with its text (#248).
- After a grant, focus is lost, and administrators have an empty actions cell (#271).

## Acceptance Scenarios

### One request at a time (#259, #246)

1. **Given** a hire, a new office, an office or room change, or a grant that has not been answered, **When** the
   user activates it again, **Then** no second request is sent, and the button that sends it is disabled.
2. **Given** a change to an office or room has not been answered, **Then** no inline editor can be opened or
   cancelled, so that the answer always belongs to the editor on the screen.
3. **Given** the request fails, **Then** the button is enabled again, the entered values are kept, and one error is
   shown.
4. **Given** an earlier result or error, **When** the next action starts, **Then** it is removed first.

### Errors by code (#275)

5. **Given** a rejected request, **Then** the message follows the error code of the response. The HTTP status is
   used only when the response carries no known code; otherwise the general error of the action is shown.
6. **Given** a grant is rejected with `user.not_found`, **Then** the page says that the account no longer exists.

### Offices page (#249, #273)

7. **Given** the form for a new office, **When** it is submitted without a name or location, **Then** each missing
   field shows an error and no request is sent.
8. **Given** the editor for an office name, an office location or a room name, **When** it is saved empty, **Then**
   it shows an error and no request is sent.
9. A value of only spaces counts as empty, as it does in the backend. This also holds for the hire form.
10. **Given** an editor is opened, **Then** it starts with the current value and without old errors.

### Hire page (#274)

11. **Given** the password field, **Then** a button shows and hides the password and announces its state. The
    password is hidden again when the form is sent.
12. **Given** an initial password with fewer than 8 characters, **When** the form is submitted, **Then** the field
    says so and no request is sent.

### Announcements and focus (#248, #271)

13. **Given** the hire page or the accounts page, **Then** the live region for results is in the page before any
    result is.
14. **Given** a grant succeeds or fails, **Then** focus moves to the message about it.
15. **Given** an account without actions, **Then** its actions cell says so to screen readers.

### Fields and their errors (#249)

16. **Given** a field with an error in the hire form or in a form of the offices page, **Then** it is marked as invalid and
    described by its own message, so that a screen reader reads the message when the user returns to the field.
17. **Given** the error is gone, **Then** the mark and the description are gone too.

### A refused value at its field (#274)

18. **Given** a hire with a value that the backend refuses, **Then** the answer names the field: `displayName`, `email`,
    `role` or `initialPassword`. Status and code stay `400` and `bad_request`.
19. **Given** an answer that names a field of the hire form, **Then** the error is shown at that field and nowhere else,
    and the entered values are kept.
20. **Given** the work email is taken, **Then** this is shown at the email field.
21. **Given** an error at a field that came from the backend, **When** the user changes the field, **Then** the error is
    gone and the form can be sent again.
22. **Given** a rejected request whose answer names no field, or one the form does not have, **Then** the general
    message is shown as before.

## Requirements

- **FR-001**: `@roomy/shared-data-access` MUST offer the only `errorCode` helper. `errorKeyFor` maps an error to a
  text key: by code, then by status, then to the general error.
- **FR-002**: `@roomy/shared-data-access` MUST offer `mutation()`, which owns `pending`, `errorKey` and `result` and
  ignores a second run while one is pending. The three admin pages MUST use it instead of their own signals.
- **FR-003**: No component MUST take a form as an input. Each form is owned by the component that shows it, which
  emits the committed value.
- **FR-004**: The password MUST NOT be logged or stored, and the browser MUST NOT be asked to spell-check it.
- **FR-005**: New texts MUST exist in German and English.
- **FR-006**: `@roomy/shared-ui` MUST offer the link between a field and its `roomy-field-error`. Every field with such an
  error MUST use it, also the dropdown inside `roomy-select`.
- **FR-007**: An `ErrorResponse` MUST carry `field` only when the field is known. `errorField` in
  `@roomy/shared-data-access` MUST be the only place that reads it.

## Decisions

- **Password rules.** The realm import (`roomy-realm.json`) sets `length(8)`; the organization API refuses a blank
  password. These two rules are mirrored. If the policy of the realm changes, the constant on the hire page has to
  follow.
- **Show, not generate.** #274 offers either. Showing the password is enough to pass it on, and needs no second rule
  about how to generate one.
- **`hire()` returns nothing.** The page already says that provisioning has started, which is all the response
  says. `HiredEmployee` is removed.
- **A refused field reuses the text of the client rule.** The backend refuses the same causes: a blank name or
  password, an unknown role, a malformed email. Its email rule is stricter: it wants a domain with a dot.
- **The password policy of Keycloak is not covered.** The account is created after the answer (ADR-0025), so a password
  that Keycloak refuses still shows up only as a failed provisioning. The minimum length above covers the known rule.
- **The status message after a grant takes the focus**, not the row: the row has nothing left to do.

## Out of Scope

- The mutations of the attendance pages (reserve, cancel, change): spec 054. Here they only take over the moved
  `errorCode`.
- Unifying the error codes of the backend (#209).
- Fields named by the endpoints for offices and rooms: their forms already check the same rules.
