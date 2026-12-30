#!/usr/bin/env bash
# Self-test for detect-changes.sh: every case pins the jobs one path must trigger.
set -u

here="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
source "$here/detect-changes.sh"

failures=0
cases=0

check_together() {
  local expected="$1"; shift
  backend=false; web=false; web_e2e=false; reasons=()
  local path
  for path in "$@"; do
    classify "$path"
  done
  local actual="$backend $web $web_e2e"
  cases=$((cases + 1))
  if [[ "$actual" != "$expected" ]]; then
    echo "FAIL $*: expected [$expected] got [$actual]"
    failures=$((failures + 1))
  fi
}

check() {
  check_together "$2" "$1"
}

# columns: backend web web_e2e
check "docs/technical/prd/x/prd.md"                            "false false false"
check "README.md"                                              "false false false"
check "CLAUDE.md"                                              "false false false"
check ".claude/skills/testing-guide-Financial/SKILL.md"        "false false false"
check ".worktreeinclude"                                       "false false false"
check ".github/pull_request_template.md"                       "false false false"
check "scripts/README.md"                                      "false false false"
check "src/Financial.Web/src/foo.md"                           "false true true"
check "src/Tests/Financial.Api.Tests/README.md"                "true true true"
check "src/Financial.CashFlow.Domain/README.md"                "true false true"
check "src/Financial.Api/Program.cs"                           "true true true"
check "src/Tests/Financial.Api.Tests/Contract/openapi-v1.snapshot.json" "true true true"
check "src/Financial.CashFlow.Application/DTOs/ExpenseDTO.cs"  "true true true"
check "src/Financial.Web/src/api/types.ts"                     "false true true"
check "src/Financial.Web/src/App.tsx"                          "false true true"
check "src/Financial.CashFlow.Domain/Entities/X.cs"            "true false true"
check "src/Tests/Financial.Architecture.Tests/X.cs"            "true false true"
check ".github/workflows/build.yml"                            "true true true"
check ".github/scripts/detect-changes.sh"                      "true true true"
check "Dockerfile"                                             "true true true"
check "infra/test/docker-compose.yml"                          "true true true"
check "infra/production/docker-compose.yml"                    "true true true"
check "infra/drive-backup/backup.gs"                           "true true true"
check "infra/observability/docker-compose.yml"                 "false false false"
check "infra/observability/grafana/dashboards/slos.json"       "false false false"
check "infra/sign-in-test/docker-compose.yml"                  "false false false"
check "infra/observability-other/docker-compose.yml"           "true true true"
check "data/data-cashflow.example.json"                        "true true true"
check "some-unknown/file.txt"                                  "true true true"

check_together "true false true"   "infra/observability/docker-compose.yml" "src/Financial.CashFlow.Domain/Entities/X.cs"
check_together "false true true"   "src/Financial.Web/src/App.tsx" "infra/sign-in-test/docker-compose.yml"
check_together "true true true"    "infra/sign-in-test/docker-compose.yml" "infra/production/docker-compose.yml"
check_together "false false false" "infra/observability/docker-compose.yml" "infra/sign-in-test/docker-compose.yml"

check_moved_file() {
  local from="$1" to="$2" expected="$3" repo actual
  repo="$(mktemp -d)"
  actual="$(
    cd "$repo" || exit 1
    commit() { git add -A && git -c user.name=test -c user.email=test@example.com -c commit.gpgsign=false commit -qm "$1"; }
    git init -q
    mkdir -p "$(dirname "$from")" "$(dirname "$to")"
    echo "content" > "$from"
    commit before
    mv "$from" "$to"
    commit after
    GITHUB_OUTPUT=jobs GITHUB_STEP_SUMMARY=/dev/null FULL_RUN=false bash "$here/detect-changes.sh" HEAD~1 HEAD
    cut -d= -f2 jobs | paste -sd' ' -
  )"
  rm -rf "$repo"
  cases=$((cases + 1))
  if [[ "$actual" != "$expected" ]]; then
    echo "FAIL $from moved to $to: expected [$expected] got [$actual]"
    failures=$((failures + 1))
  fi
}

check_moved_file "infra/production/routes.yml" "infra/observability/routes.yml" "true true true"

echo "$((cases - failures))/$cases classifier cases passed"
[[ "$failures" -eq 0 ]]
