#!/usr/bin/env bash
# Publishes the trimmed test app in Release and checks what Trailblazor adds to an app's download against budgets set
# about 5% above the sizes measured when each was last set. CONTRIBUTING says when to raise one.
set -euo pipefail

# Budgets in bytes.
trailblazor_wasm_budget=1513000
primitives_wasm_budget=14300
css_gzip_budget=71000
component_css_gzip_budget=24000
js_gzip_budget=315400

# The components that link a stylesheet of their own, which only the pages that show one of them load.
components=(chart data-grid dock-manager rich-text-editor tabs)

root="$(cd "$(dirname "$0")/../.." && pwd)"
out="${RUNNER_TEMP:-${TMPDIR:-/tmp}}/trailblazor-sizes"
rm -rf "$out"
dotnet publish "$root/tests/Trailblazor.TrimmedApp" --configuration Release --output "$out" --nologo --verbosity quiet
www="$out/wwwroot"

# Published files carry a fingerprint, as in Trailblazor.abc123defg.wasm.
size_of() { find "$www/_framework" -regextype posix-extended -regex ".*/$1\.[a-z0-9]+\.wasm" -exec stat -c %s {} +; }
gzip_of() { find "$www/_content/Trailblazor" -name "$1.css.gz" -exec stat -c %s {} +; }
sum_of() { find "$@" -exec stat -c %s {} + | awk '{ total += $1 } END { print total + 0 }'; }

trailblazor_wasm=$(size_of Trailblazor)
primitives_wasm=$(size_of 'Trailblazor\.Primitives')
# Every page loads trailblazor.css. The bundle repeats it and the components' own stylesheets, so it isn't counted.
css_gzip=$(gzip_of trailblazor)
js_gzip=$(sum_of "$www/_content/Trailblazor" "$www/_content/Trailblazor.Primitives" -name '*.js.gz')

failed=0
report="| What | Bytes | Budget |
| --- | ---: | ---: |"
# A size with no budget is only reported.
check() {
    # A file that's missing, or found more than once, would otherwise pass as under budget.
    [[ $2 =~ ^[1-9][0-9]*$ ]] || {
        echo "::error::Couldn't measure $1: the publish output has no matching file, or more than one."
        failed=1
        return
    }
    report+=$'\n'"| $1 | $2 | ${3:--} |"
    if [[ -n ${3:-} ]] && (( $2 > $3 )); then
        echo "::error::$1 is $2 bytes, over its budget of $3. See \"Download size budgets\" in CONTRIBUTING.md."
        failed=1
    fi
}

check "Trailblazor.wasm" "$trailblazor_wasm" "$trailblazor_wasm_budget"
check "Trailblazor.Primitives.wasm" "$primitives_wasm" "$primitives_wasm_budget"
check "trailblazor.css, gzipped" "$css_gzip" "$css_gzip_budget"
component_css_gzip=0
for component in "${components[@]}"; do
    size=$(gzip_of "$component")
    check "$component.css, gzipped" "$size"
    [[ $size =~ ^[0-9]+$ ]] && component_css_gzip=$(( component_css_gzip + size ))
done
check "The components' own stylesheets, gzipped" "$component_css_gzip" "$component_css_gzip_budget"
check "Scripts, gzipped" "$js_gzip" "$js_gzip_budget"

echo "$report"
if [[ -n "${GITHUB_STEP_SUMMARY:-}" ]]; then
    printf '### Download sizes of the trimmed app\n\n%s\n' "$report" >> "$GITHUB_STEP_SUMMARY"
fi

exit "$failed"
