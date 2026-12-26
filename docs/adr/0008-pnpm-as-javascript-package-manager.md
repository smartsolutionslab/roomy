# 0008. pnpm as the JavaScript package manager

- **Status:** Accepted
- **Date:** 2026-12-26 (records a decision in force since June 2026)
- **Deciders:** Heiko Weiß

## Context and problem statement

The Nx monorepo (ADR-0002) needs one package manager for all JavaScript projects. Two lockfiles or two install layouts
in one repository lead to builds that differ between machines.

This ADR was written afterwards. It records what the repository does and what other ADRs already rely on; the
options show the alternatives, not a comparison made at the time.

## Decision drivers

- Reproducible installs from one lockfile.
- A package can only import what it declares.
- Low disk use with several checkouts.

## Considered options

- **pnpm**
- npm
- Yarn

## Decision

We use **pnpm**, and only pnpm. The version is pinned in `packageManager` in `package.json`, the projects are listed in
`pnpm-workspace.yaml`, and CI installs with a frozen lockfile. npm and Yarn must not be used in this repository.

## Consequences

**Positive**
- Packages are stored once per machine and linked into each checkout.
- Undeclared dependencies fail instead of working by accident.

**Negative / trade-offs**
- Contributors have to install pnpm, for example through Corepack.
- Some tools expect npm's flat `node_modules` and need configuration.

**Related**
- ADR-0002, ADR-0065
