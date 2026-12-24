#!/usr/bin/env bash
# Coverage floor for the domain and application assemblies (ADR-0075).
# Usage: check-coverage-floor.sh <directory with the unit suites' coverage.cobertura.xml files>
set -euo pipefail

floor=85
gated_assemblies=(
  SmartSolutionsLab.Roomy.Identity.Domain
  SmartSolutionsLab.Roomy.Identity.Application
  SmartSolutionsLab.Roomy.Organization.Domain
  SmartSolutionsLab.Roomy.Organization.Application
  SmartSolutionsLab.Roomy.Attendance.Domain
  SmartSolutionsLab.Roomy.Attendance.Application
)

coverage_directory=${1:?usage: check-coverage-floor.sh <coverage directory>}
report_directory=$(mktemp -d)
trap 'rm -rf "$report_directory"' EXIT

dotnet reportgenerator \
  "-reports:$coverage_directory/**/coverage.cobertura.xml" \
  "-targetdir:$report_directory" \
  "-reporttypes:JsonSummary" \
  "-verbosity:Warning"

# Prints "<covered> <total>", or "0 0" when the report has no such assembly.
counts() {
  jq -r --arg assembly "$1" --arg covered "$2" --arg total "$3" \
    '[.coverage.assemblies[] | select(.name == $assembly)][0] // {} | "\(.[$covered] // 0) \(.[$total] // 0)"' \
    "$report_directory/Summary.json"
}

failures=0
check() {
  local assembly=$1 metric=$2 covered=$3 total=$4 verdict=ok
  if ((total == 0)); then
    verdict="FAILED: missing from the report, or nothing to cover"
  elif ((covered * 100 < floor * total)); then
    verdict="FAILED: below $floor%"
  fi
  [[ $verdict == ok ]] || failures=$((failures + 1))
  printf '%-50s %-6s %4d/%-4d %s\n' "$assembly" "$metric" "$covered" "$total" "$verdict"
}

for assembly in "${gated_assemblies[@]}"; do
  read -r covered total <<<"$(counts "$assembly" coveredlines coverablelines)"
  check "$assembly" line "$covered" "$total"
  read -r covered total <<<"$(counts "$assembly" coveredbranches totalbranches)"
  check "$assembly" branch "$covered" "$total"
done

if ((failures > 0)); then
  echo "::error::Coverage floor ($floor% line and branch, per domain and application assembly): $failures check(s) failed."
  exit 1
fi
