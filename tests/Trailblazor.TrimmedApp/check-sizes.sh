#!/usr/bin/env bash
# Publishes the trimmed test app in Release and checks what Trailblazor adds to an app's download against budgets set
# about 5% above the sizes measured when each was last set. CONTRIBUTING says when to raise one.
set -euo pipefail

# Budgets in bytes.
trailblazor_wasm_budget=1390000
primitives_wasm_budget=14300
css_gzip_budget=90000
js_gzip_budget=300000

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="${RUNNER_TEMP:-${TMPDIR:-/tmp}}/trailblazor-sizes"
rm -rf "$out"
dotnet publish "$root/tests/Trailblazor.TrimmedApp" --configuration Release --output "$out" --nologo --verbosity quiet
www="$out/wwwroot"

# Published files carry a fingerprint, as in Trailblazor.abc123defg.wasm.
size_of() { find "$www/_framework" -regextype posix-extended -regex ".*/$1\.[a-z0-9]+\.wasm" -exec stat -c %s {} +; }
sum_of() { find "$@" -exec stat -c %s {} + | awk '{ total += $1 } END { print total + 0 }'; }

trailblazor_wasm=$(size_of Trailblazor)
primitives_wasm=$(size_of 'Trailblazor\.Primitives')
css_gzip=$(sum_of "$www/_content/Trailblazor" -name '*.css.gz')
js_gzip=$(sum_of "$www/_content/Trailblazor" "$www/_content/Trailblazor.Primitives" -name '*.js.gz')

failed=0
report="| What | Bytes | Budget |
| --- | ---: | ---: |"
check() {
    # A file that's missing, or found more than once, would otherwise pass as under budget.
    [[ $2 =~ ^[1-9][0-9]*$ ]] || {
        echo "::error::Couldn't measure $1: the publish output has no matching file, or more than one."
        failed=1
        return
    }
    report+=$'\n'"| $1 | $2 | $3 |"
    if (( $2 > $3 )); then
        echo "::error::$1 is $2 bytes, over its budget of $3. See \"Download size budgets\" in CONTRIBUTING.md."
        failed=1
    fi
}

check "Trailblazor.wasm" "$trailblazor_wasm" "$trailblazor_wasm_budget"
check "Trailblazor.Primitives.wasm" "$primitives_wasm" "$primitives_wasm_budget"
check "Stylesheets, gzipped" "$css_gzip" "$css_gzip_budget"
check "Scripts, gzipped" "$js_gzip" "$js_gzip_budget"

echo "$report"
if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
    printf '### Download sizes of the trimmed app\n\n%s\n' "$report" >> "$GITHUB_STEP_SUMMARY"
fi

exit "$failed"
