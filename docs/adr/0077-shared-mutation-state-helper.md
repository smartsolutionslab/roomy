# 0077. Shared mutation() helper for actions that change something

- **Status:** Accepted
- **Date:** 2026-12-26
- **Deciders:** Heiko Weiß

## Context and problem statement

Every page that changes something needs the same three facts about its request: is it running, did it fail and why,
and what to announce when it worked. Today each page keeps them by hand, in two styles. The attendance pages have an
`errorKey` and a `result` signal; the organization and identity pages have up to four booleans per action. None knows
that a request is running, so a second click sends a second request (#246, #259).

ADR-0071 solved the same problem for reading lists. Where should the state of a change live?

## Considered options

- **A: Keep it on each page** and add a `pending` signal to each. Every page grows, and the guard can be forgotten.
- **B: Two helpers,** one for the request and one for the messages. Every page needs both, and has to keep them in
  step.
- **C: One factory in `@roomy/shared-data-access` (chosen),** built like `cursorList`.
- **D: An HTTP interceptor** that drops equal requests. It cannot drive a button or a message, and it cannot know
  which repeated requests are intended.

## Decision

**Option C.** `mutation()` is called in an injection context and returns:

- **Signals:** `pending`, `errorKey` (a text key or null) and `result` (a `ResultMessage` or null).
- **`run(request, outcome)`** clears the old feedback, sends the request and calls one of two functions:
  `succeeded(value)` updates the page and returns the message to announce, or null when there is nothing to say;
  `failed(error)` returns the text key of the error. **While a run is pending, a further run does nothing.**
- **`clear()`** removes the feedback, for example when another editor is opened. It does not stop a request.

`request` is a function, so an ignored run does not even build the request. A request ends with its page.

A page has one `mutation()` for each group of actions that must not run at the same time and share one place for
their errors. The offices page has two: one for the new office, one for all changes to existing ones.

`errorKeyFor(error, keys, fallback)` sits next to it. It looks up the error code of the response, then the HTTP
status, then takes the fallback. Pages pass a table and never look at a status themselves.

Buttons that send a request bind `[disabled]="….pending()"`. The guard in `run` stays the safety net, because the
Enter key and a click before the next rendering do not ask the button.

## Consequences

**Positive**

- A double submit is impossible for every action that uses the helper, not only where someone thought of it.
- One pattern in templates: a live region with `result()`, an error with `errorKey()`.
- It covers the attendance pages too: "change" navigates and returns null, and a full room reloads the availability
  in `failed`.

**Negative / trade-offs**

- `failed` may also act, for example reload a list, so it is not a pure mapping.
- A disabled button loses the focus. The browser continues from the same place on the next Tab, and the error is
  announced.

## Follow-ups

- Move the reserve, my-reservations and on-behalf pages to `mutation()`; #246 and #259 stay open until then.
