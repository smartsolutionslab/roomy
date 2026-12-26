#!/usr/bin/env bash
# Runs Stryker.NET on the domain and application libraries, one report per library, then prints the scores.
# Usage: run-mutation-tests.sh <empty results directory> [library]     e.g. ... /tmp/mutation Roomy.Identity.Domain
set -euo pipefail

libraries=(
  "identity Roomy.Identity.Domain"
  "identity Roomy.Identity.Application"
  "organization Roomy.Organization.Domain"
  "organization Roomy.Organization.Application"
  "attendance Roomy.Attendance.Domain"
  "attendance Roomy.Attendance.Application"
)

results_directory=${1:?usage: run-mutation-tests.sh <results directory> [library]}
only=${2:-}
mkdir -p "$results_directory"
results_directory=$(cd "$results_directory" && pwd)
mutation_directory=$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)

# Switches the test projects to Microsoft.Testing.Platform, see backend/tests/Directory.Build.targets.
export MutationTesting=true

for entry in "${libraries[@]}"; do
  read -r tests library <<<"$entry"
  [[ -z $only || $only == "$library" ]] || continue

  mkdir -p "$results_directory/$library"
  echo "::group::Stryker.NET $library"
  # A library without a report fails report-mutation-scores.sh, so the others still run.
  (cd "$mutation_directory/../$tests" &&
    dotnet stryker \
      --config-file "$mutation_directory/stryker-config.json" \
      --project "$library.csproj" \
      --output "$results_directory/$library") || echo "::error::Stryker.NET failed for $library."
  echo "::endgroup::"
done

"$mutation_directory/report-mutation-scores.sh" "$results_directory"
