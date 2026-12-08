#!/usr/bin/env bash
# Packs the packages, installs the templates in a hive of their own, creates apps with a few combinations of the
# options, builds each against the packed packages and runs its tests, the Playwright one in Chromium. It then publishes
# each with the PDF viewer added, and checks that the packages' styles and scripts are served compressed. CI runs it; run
# it from the repository root.
set -euo pipefail

work="${RUNNER_TEMP:-${TMPDIR:-/tmp}}/trailblazor-templates"
packages="$work/packages"
hive="$work/hive"
apps="$work/apps"
export NUGET_PACKAGES="$work/nuget"
# The generated tests' browser goes in a folder of its own, since an install removes other projects' browsers from the
# shared one.
export PLAYWRIGHT_BROWSERS_PATH="$work/ms-playwright"

# Other packages stay in the apps' package folder between runs, but the Trailblazor ones are cleared: MinVer gives every
# local pack the same version until the next commit, so NuGet would otherwise restore the stale copy.
rm -rf "$packages" "$hive" "$apps" "$work/published" "$NUGET_PACKAGES"/trailblazor*
mkdir -p "$apps"

for project in src/*/*.csproj; do
    dotnet pack "$project" --configuration Release --output "$packages"
done

# The viewer's package, for the compression check, at the version just packed.
viewer="$(basename "$packages"/Trailblazor.PdfViewer.[0-9]*.nupkg .nupkg)"
viewer_version="${viewer#Trailblazor.PdfViewer.}"
# On Windows, python3 can be a link to the Microsoft Store.
python="$(command -v python || command -v python3)"

dotnet new install "$packages"/Trailblazor.Templates.*.nupkg --debug:custom-hive "$hive"

# The apps are outside the repository, so its build settings don't apply. This config restores them from the packed
# packages, with paths NuGet reads relative to this file.
cat > "$apps/nuget.config" <<'EOF'
<?xml version="1.0" encoding="utf-8"?>
<configuration>
  <packageSources>
    <clear />
    <add key="local" value="../packages" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
</configuration>
EOF

check() {
    local name="$1"
    shift
    echo "Checking trailblazor-app $*"
    dotnet new trailblazor-app --name "$name" --output "$apps/$name" --no-restore --debug:custom-hive "$hive" "$@"
    dotnet build "$apps/$name" -warnaserror
    if [ -d "$apps/$name/$name.Tests" ]; then
        # CI's runner also needs the browser's system libraries. Windows PowerShell stands in where pwsh isn't
        # installed.
        "$(command -v pwsh || command -v powershell)" -NoProfile -ExecutionPolicy Bypass \
            -File "$apps/$name/$name.Tests/bin/Debug/net10.0/playwright.ps1" install ${CI:+--with-deps} chromium
        # From the app's folder, so its global.json runs the tests on Microsoft.Testing.Platform.
        (cd "$apps/$name" && dotnet test --project "$name.Tests" --no-build)
    fi
    dotnet add "$apps/$name/$name" package Trailblazor.PdfViewer --version "$viewer_version"
    dotnet publish "$apps/$name/$name" --output "$work/published/$name"
    "$python" src/Trailblazor.Templates/check_compression.py \
        "$work/published/$name/$name.staticwebassets.endpoints.json"
}

check ServerApp --tests
check WebAssemblyApp --interactivity WebAssembly --tests
check AutoApp --interactivity Auto --tests --telemetry
