# 0065. Frontend toolchain on Node 24 LTS and Nx 24, without the Angular peer override

- **Status:** Accepted
- **Date:** 2026-12-10
- **Deciders:** Heiko Weiß
- **Supersedes (in part):** ADR-0027 (its "ahead of Nx support" stance and the pnpm peer-dependency
  override; the Angular 22 upgrade itself stands)

## Context and problem statement

ADR-0027 moved the frontend to Angular 22 before any `@nx/angular` release accepted Angular 22's build
tooling, and declared that unsupported combination in a pnpm `peerDependencyRules.allowedVersions`
override, to be unwound under #81. By December 2026 the frontend toolchain had drifted out of support:

- **Node.** CI ran Node 20, end-of-life since April 2026 and outside Angular 22's
  `engines.node` (`^22.22.3 || ^24.15.0 || >=26.0.0`). `package.json` still said `>=20`.
- **Nx.** The workspace sat on 22.7.5; Nx 24.1.1 is current. `@nx/angular` has peer-accepted
  `@angular/build >= 20 < 23` since the 23.x line, so the override no longer covers anything.
- **Angular.** Pinned at `~22.0.0`; the current line is 22.3.
- **Hidden peer conflicts.** The override covered only `@nx/angular`. `pnpm install` still reported
  unmet peers from `@analogjs/*` 2.1.x, which caps `@angular/build` at `^21`, and from the
  `@module-federation/*` tree that `@nx/angular` 22 pulled in, which requires TypeScript `^5`.
- **TypeScript.** `^6.0.3` admits any 6.x minor, but Angular 22.3's compiler-cli peers
  `typescript >=6.0 <6.1`, and TypeScript 7 is already the npm `latest` tag.

## Decision drivers

- Runtimes and tools inside their support windows; Nx and Angular in a combination Nx supports.
- A warning-free `pnpm install`, so the next real peer conflict is visible.
- Golden rule 5: a toolchain bump, not a feature-adoption project. No new Angular APIs, and the generated
  API clients stay byte-identical.

## Considered options

- **Step through Nx 23 and then Nx 24 with `nx migrate`**, running each step's migrations, then lift the
  Angular package groups to 22.3 with `nx migrate @angular/{core,cli,cdk}@<version>`.
- **One `nx migrate latest` jump.** Rejected: Nx migrates one major at a time, so each major's migrations
  run against the workspace shape they were written for.
- **Stay on Nx 22.7.5 with the override.** Rejected: it keeps the unsupported combination, the hidden peer
  warnings and Node 20.
- **Node 22 instead of 24.** Rejected: Node 22 is in maintenance until April 2027; Node 24 is the active
  LTS.

## Decision

- **Node 24 LTS.** Both Node jobs in CI run Node 24. `engines.node` is `^24.15.0 || >=26.0.0`: Angular's
  floor for Node 24, plus the current Node 26 that Angular also supports. Odd-numbered Node 25 and
  end-of-life lines are excluded. `@types/node` follows Node 24.
- **Nx 24.1.1**, reached through 23.3.3. `nx` and every `@nx/*` package are pinned exactly and in lockstep.
  Nx 24 removed the `@nx/vitest:test` and `@nx/eslint:lint` executors, so `test` and `lint` are now
  inferred by the `@nx/vitest` and `@nx/eslint/plugin` plugins registered in `nx.json`. Their target
  names, cache inputs and coverage output stay as they were. Path aliases in the lib Vite configs come
  from Vite's native `resolve.tsconfigPaths` (`nxViteTsPaths` is gone). `affected.legacy: true` keeps
  `nx affected` selecting whole projects, as CI does today.
- **Angular 22.3** (`~22.3.0`) for the framework, `@angular/cdk` and the build tooling;
  `angular-eslint` `^22.8.0`; `@analogjs/*` `~2.7.5`, which Nx's migrations chose and whose peer ranges
  admit Angular 22.
- **The `peerDependencyRules` override is deleted.** `pnpm install` reports no peer issues. One upstream
  conflict remained: oxc-parser's `wasm32-wasi` binding, which `@angular/build` 22.3 pins, depends on
  an `@emnapi` version its own `@napi-rs/wasm-runtime` rejects. We list that binding in
  `pnpm.ignoredOptionalDependencies`. It only serves WebAssembly-only hosts; macOS, Windows and Linux
  use native bindings.
- **TypeScript `~6.0.3`**, so the range can never float onto 6.1 or 7.
- **Vitest and ESLint keep their majors.** Nx marks Vitest 5 incompatible with
  `@analogjs/vitest-angular` and `@angular/build`. We decline Nx 24's optional ESLint 10 update because
  `eslint-plugin-import` has no ESLint 10 release.
- **Migration output that fixes a real problem is kept; behaviour-preservation shims for the TypeScript
  5→6 move are dropped**, since the workspace already runs TypeScript 6 and is green without them. Kept:
  explicit `rootDir` pins (without them TypeScript 6 reports `TS6059` in the editor and `tsc`),
  `import.meta.dirname` in the ESM Vite configs, and the root `vitest.config.ts` (Vitest 4 no longer reads
  `vitest.workspace.ts`). Dropped: `"ignoreDeprecations": "6.0"` everywhere, which would only mute future
  deprecations, and the `types: ["*"]` / `noUncheckedSideEffectImports: false` pins, which would restore
  TypeScript 5 defaults.

## Consequences

**Positive**
- Every frontend tool except ESLint runs inside its supported range, in a combination Nx tests, on a
  supported Node.
- `pnpm install` is warning-free; a new peer conflict shows up immediately.
- The TypeScript range matches the compiler's peer range exactly.

**Negative / trade-offs**
- `nx migrate` moves Angular only as far as its own package updates know (22.1 for Nx 24.1.1); Angular
  minors move with an explicit `nx migrate @angular/<group>@<version>`.
- The `ignoredOptionalDependencies` entry works around an upstream metadata bug. It must go once
  oxc-parser fixes it, and it rules out installing on a WebAssembly-only host.
- Node 22 users must move to Node 24 or 26.

**Follow-ups**
- Close #81.
- ESLint 9 is end-of-life. Move to ESLint 10 in its own slice, replacing `eslint-plugin-import` (Nx's
  `update-24-1-0-migrate-to-eslint-v10` migration drives this).
- Drop the `ignoredOptionalDependencies` entry once oxc-parser's `wasm32-wasi` binding resolves cleanly.
- Revisit TypeScript 7 when Angular's compiler-cli admits it.
- ~~Revisit Vitest 5 when `@analogjs/vitest-angular` admits it~~ — done; see the update below.

## Update (2026-12-14): Vitest 5 and Analog 3

`@analogjs/vitest-angular` 3.1 accepts Vitest `^4.0.7 || ^5.0.0`, `@angular/build` 22.3.1 accepts
`^4.0.8 || ^5.0.0`, and `@nx/vitest` 24.1.1 already accepted `^5.0.0`. The frontend test tooling therefore
moves together, and `pnpm install` still reports no peer issues:

- `vitest` 4.1.8 → 5.1.2, with `@vitest/coverage-v8` and `@vitest/ui` 4.1.8 → 5.1.2, because Vitest 5 pins
  both to its own exact version;
- `@analogjs/vite-plugin-angular` and `@analogjs/vitest-angular` 2.7.5 → 3.1.0;
- `jsdom` 27.4.0 → 31.3.0.

Analog 3 does not work on Vitest 4 here. It loads a component's JIT `templateUrl` only when Vite's
`server.fs` rules allow the file. Vitest 4 builds `server.fs.allow` from `--root` exactly as given, and the
inferred Nx target passes a relative root (`--root frontend/libs/<context>/<type>`), so the allow list
shrinks to the lib's own folder. Every spec that renders another lib's component with an external template,
such as the `@roomy/shared-ui` layout, then fails to import. Vitest 5 builds the list from the resolved
root, which reaches the workspace root.

The lib Vite configs, the test setup files and the tests stay unchanged. `angular({ tsconfig })` and
`setupTestBed()` keep their shape; of Analog 3's removals only `angular({ supportedBrowsers })` and
`setupTestBed({ browserMode })` touch them, and Roomy uses neither. Analog still runs specs in the `vmThreads`
pool, and `maxWorkers: '25%'` resolves as before, to the rounded share of `os.availableParallelism()` and at
least one worker. Vitest 5 turns on its file-system module cache by default (`node_modules/.vitest-cache`), so a
rerun reuses transformed modules across processes; Analog 3 supplies the cache key for its JIT output. CI
installs from scratch and always starts with an empty cache.

The worker cap still holds. Across six alternating rounds of `nx run-many -t test --skip-nx-cache --parallel=4`
on an 8-core machine under heavy unrelated load, the slowest first-in-file test had a median of 1.4 s before the
move, 0.9 s after it with an empty module cache and 1.5 s with a warm one. The worst single test took 2.5 s
before and 2.4 s after, well inside the 5 s timeout.
