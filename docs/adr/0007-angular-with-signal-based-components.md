# 0007. Angular with signal-based components

- **Status:** Accepted
- **Date:** 2026-12-26 (records a decision in force since June 2026)
- **Deciders:** Heiko Weiß

## Context and problem statement

The web app needs a framework and one consistent way to hold state in components. Angular supports two styles: the older
one with `NgModule`, decorators and Zone.js, and the newer one with standalone components and signals. Mixing them makes
code harder to review, also for agents.

This ADR was written afterwards. It records what the repository does and what other ADRs already rely on; the
options show the alternatives, not a comparison made at the time.

## Decision drivers

- One style in the whole code base.
- Explicit, typed state instead of change detection by patching browser APIs.
- Follow the direction Angular itself is taking.

## Considered options

- **Angular with standalone, signal-based components**, zoneless
- Angular with `NgModule`, decorators and Zone.js
- Another framework such as React

## Decision

We use **Angular** with standalone components, signals for state, `input()`/`output()`, `inject()` and `OnPush`. The app
runs without Zone.js. There are no `NgModule`s. RxJS stays where streams are the natural fit, mainly HTTP calls and
debounced input. The rules in detail are in `docs/coding-standards/typescript.md`.

## Consequences

**Positive**
- State changes are visible in the code, and components are easy to test.
- No migration debt from the older style.

**Negative / trade-offs**
- State changed outside a signal does not update the view; the compiler does not catch this.
- Libraries that need Zone.js cannot be used.

**Related**
- ADR-0016, ADR-0024, ADR-0035, ADR-0065
