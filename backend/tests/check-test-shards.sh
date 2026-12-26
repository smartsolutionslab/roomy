#!/usr/bin/env bash
# Fails when a test project runs in no shard of the dotnet-test job, or a shard names a missing project.
# Usage: check-test-shards.sh [workflow file]
set -euo pipefail

cd "$(dirname "${BASH_SOURCE[0]}")/../.."
workflow=${1:-.github/workflows/ci.yml}

test_projects=$(git grep -l 'Include="Microsoft.NET.Test.Sdk"' -- '*.csproj' | sort)
sharded_projects=$(grep -v '^ *#' "$workflow" | sed -n '/^  dotnet-test:/,/^    steps:/p' | { grep -oE 'backend/[^ ]+\.csproj' || true; } | sort)

if [[ -z $test_projects || -z $sharded_projects ]]; then
  echo "::error::Found no test projects or no shards in $workflow; this check needs an update."
  exit 1
fi

failures=0
report() {
  local message=$1 project
  while read -r project; do
    [[ -n $project ]] || continue
    echo "::error::$message: $project"
    failures=$((failures + 1))
  done
}

report "Test project runs in no CI shard" < <(comm -23 <(echo "$test_projects") <(echo "$sharded_projects" | uniq))
report "Shard names a project that is no test project" < <(comm -13 <(echo "$test_projects") <(echo "$sharded_projects" | uniq))
report "Test project runs in more than one shard" < <(echo "$sharded_projects" | uniq -d)

if ((failures > 0)); then exit 1; fi
echo "All $(echo "$test_projects" | wc -l | tr -d ' ') test projects run in exactly one CI shard."
