// Conventional Commits enforcement for Roomy (issue #11, ADR-0010).
//
// History is never squashed: every commit lands on `main` as written and feeds the
// Nx release changelog (CONTRIBUTING.md, ADR-0010). This config rejects a
// non-conforming commit message at commit time via the `commit-msg` Husky hook.
//
// We extend @commitlint/config-conventional unchanged. Its defaults already match the
// conventions this repo follows: the standard Conventional Commit types and an
// OPTIONAL scope (the history mixes scoped commits like `docs(adr):` with unscoped
// ones like `chore:`), so we do not mandate a scope. The CONTRIBUTING.md type list
// (feat, fix, refactor, test, docs, chore, build, ci) plus `style`, `perf`, and
// `revert` are all part of config-conventional, so no custom type list is needed.
//
// One gate exception (golden rule 3, ADR-0068): Dependabot writes `Bump …` with a capitalised
// verb, which `subject-case` rejects, and no Dependabot option changes it. Its NuGet updater
// always does; the npm and Actions updaters copy the capitalisation they find in recent history.
// Only a commit that carries Dependabot's sign-off AND has exactly one of its header shapes
// (`build(deps)`, `build(deps-dev)` or `ci(deps)`, then `Bump …`) within the 100-character
// header limit is skipped; every other commit, human or bot, is linted in full.

const dependabotSignOff = /^Signed-off-by: dependabot\[bot\] <support@github\.com>$/m;
const dependabotHeader = /^(?:build\(deps(?:-dev)?\)|ci\(deps\)): Bump \S/;
const headerMaxLength = 100;

const isDependabotCommit = (message) => {
  const header = message.split('\n', 1)[0];
  return (
    dependabotSignOff.test(message) &&
    header.length <= headerMaxLength &&
    dependabotHeader.test(header)
  );
};

/** @type {import('@commitlint/types').UserConfig} */
export default {
  extends: ['@commitlint/config-conventional'],
  ignores: [isDependabotCommit],
};
