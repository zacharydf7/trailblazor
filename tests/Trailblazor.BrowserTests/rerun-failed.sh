#!/usr/bin/env bash
# Runs a test command, and when only browser tests failed, runs those test methods once more, so a test that fails once
# and then passes doesn't fail the run. CONTRIBUTING says when a failure is retried and where retried tests are listed.
#   bash tests/Trailblazor.BrowserTests/rerun-failed.sh dotnet test --configuration Release --no-build
set -uo pipefail

root="$(cd "$(dirname "$0")/../.." && pwd)"
most=10
log="$(mktemp)"
started="$(mktemp)"
trap 'rm -f "$log" "$started"' EXIT

"$@" 2>&1 | tee "$log"
code=${PIPESTATUS[0]}
if [ "$code" -eq 0 ]; then
  exit 0
fi

# The logs color their words, so the color codes come out before reading them.
plain="$(sed $'s/\x1b\\[[0-9;]*m//g' "$log")"
# dotnet test writes "failed <test>" for each failed case, and the test runner (the .dll run directly) writes "[FAIL]"
# beside the test's name.
failed_lines="$(grep -E '^\s*failed Trailblazor\.|\[FAIL\]' <<< "$plain" || true)"
failed_count="$(grep -c . <<< "$failed_lines" || true)"
browser_count="$(grep -c 'Trailblazor\.BrowserTests\.' <<< "$failed_lines" || true)"
# dotnet test sums its failures as "failed: N", and the test runner as "Failed: N" with "Errors: N" for a crash.
reported="$(grep -oE '^\s*failed: [0-9]+|Failed: [0-9]+' <<< "$plain" | grep -oE '[0-9]+' \
  | awk '{ s += $1 } END { print s + 0 }')"
errors="$(grep -oE 'Errors: [0-9]+' <<< "$plain" | grep -oE '[0-9]+' | awk '{ s += $1 } END { print s + 0 }')"
# dotnet test exits with 2 when tests failed, and with another code for a hang, a crash or no tests run.
other_exits="$(grep -oE 'non-success exit code: [0-9]+' <<< "$plain" | grep -vc 'code: 2$' || true)"
hang_logs="$(find "$root" -path '*TestResults*' -name '*_hang.log' -newer "$started" 2>/dev/null | grep -c . || true)"
methods="$(grep -oE 'Trailblazor\.BrowserTests\.[A-Za-z0-9_.]+' <<< "$failed_lines" | sed 's/\.$//' | sort -u)"
method_count="$(grep -c . <<< "$methods" || true)"

# Anything other than a few failed browser tests (a failed unit test, a hang, a crash) fails the run with its own
# exit code.
if [ "$failed_count" -eq 0 ] || [ "$browser_count" -ne "$failed_count" ] || [ "$reported" -ne "$failed_count" ] \
  || [ "$errors" -ne 0 ] || [ "$other_exits" -ne 0 ] || [ "$hang_logs" -ne 0 ] || [ "$method_count" -gt "$most" ] \
  || { [ "$code" -ne 1 ] && [ "$code" -ne 2 ]; }; then
  echo "Not retried: $failed_count failed, $browser_count of them browser tests, $method_count methods," \
    "$other_exits other exit codes, $hang_logs hang logs."
  exit "$code"
fi

echo "Retrying $method_count failed browser test methods once:"
echo "$methods"
args=()
while read -r method; do
  args+=(--filter-method "$method")
done <<< "$methods"

# Through dotnet test, so the retry has the project's hang dump too.
dotnet test --configuration Release --no-build --project "$root/tests/Trailblazor.BrowserTests" -- "${args[@]}"
retried=$?
if [ -n "${GITHUB_STEP_SUMMARY:-}" ]; then
  {
    echo "### Browser tests retried ($([ "$retried" -eq 0 ] && echo "passed" || echo "failed again"))"
    echo
    sed 's/^/- `/; s/$/`/' <<< "$methods"
  } >> "$GITHUB_STEP_SUMMARY"
fi
exit "$retried"
