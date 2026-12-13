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
// One gate exception (golden rule 3, ADR-0068): Dependabot's NuGet updater always writes
// `build(deps): Bump …` with a capitalised verb, which `subject-case` rejects, and no
// Dependabot option changes it. Only a commit that carries Dependabot's sign-off AND has
// exactly that header shape within the 100-character header limit is skipped; every other
// commit, human or bot, is linted in full.

const dependabotSignOff = /^Signed-off-by: dependabot\[bot\] <support@github\.com>$/m;
const dependabotNuGetHeader = /^build\(deps\): Bump \S.{0,81}$/;

const isDependabotNuGetCommit = (message) =>
  dependabotSignOff.test(message) && dependabotNuGetHeader.test(message.split('\n', 1)[0]);

/** @type {import('@commitlint/types').UserConfig} */
export default {
  extends: ['@commitlint/config-conventional'],
  ignores: [isDependabotNuGetCommit],
};
