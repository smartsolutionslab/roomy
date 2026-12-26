#!/usr/bin/env bash
# Prints the mutation score of each library as a Markdown table, and appends it to the job summary in CI.
# The score itself never fails (ADR-0022). A library without a report or without a single killed mutant does: that
# means the harness is broken, not the tests.
# Usage: report-mutation-scores.sh <results directory of run-mutation-tests.sh>
set -euo pipefail
shopt -s nullglob

results_directory=${1:?usage: report-mutation-scores.sh <results directory>}

broken=()
table="| Library | Score | Killed | Timeout | Survived | No coverage |
|---|---:|---:|---:|---:|---:|"

library_directories=("$results_directory"/*/)
if ((${#library_directories[@]} == 0)); then
  echo "::error::No mutation results in $results_directory."
  exit 1
fi

for library_directory in "${library_directories[@]}"; do
  library=$(basename "$library_directory")
  report="$library_directory/reports/mutation-report.json"
  if [[ ! -s $report ]]; then
    broken+=("$library: no mutation report")
    table+=$'\n'"| $library | no report | | | | |"
    continue
  fi

  row=$(jq -r '
    [.files[].mutants[].status] as $statuses
    | def count(status): [$statuses[] | select(. == status)] | length;
    (count("Killed") + count("Timeout")) as $detected
    | ($detected + count("Survived") + count("NoCoverage")) as $valid
    | (if $valid == 0 then "none" else "\($detected / $valid * 1000 | round / 10) %" end) as $score
    | "\($detected)|\($score) | \(count("Killed")) | \(count("Timeout")) | \(count("Survived")) | \(count("NoCoverage"))"
  ' "$report")
  [[ ${row%%|*} != 0 ]] || broken+=("$library: no mutant was detected")
  table+=$'\n'"| $library | ${row#*|} |"
done

printf '## Mutation score\n\n%s\n' "$table" | tee -a "${GITHUB_STEP_SUMMARY:-/dev/null}"

if ((${#broken[@]} > 0)); then
  printf '::error::%s\n' "${broken[@]}"
  exit 1
fi
