#!/usr/bin/env bash
# Builds the static site: the generator compiled to WebAssembly plus the viewer page and its bundled three.js.
#   tools/site/build.sh [out-dir]      (default: out/site)       needs: dotnet 10 SDK + `dotnet workload install wasm-tools`
# Serve the folder with any static web server (it needs application/wasm for .wasm files), e.g.
#   cd out/site && python3 -m http.server 8080
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
repo="$here/../.."
out="${1:-$repo/out/site}"
dotnet publish "$repo/src/NoorVegetation.Web" -c Release -nologo -v q
rm -rf "$out" && mkdir -p "$out"
cp -r "$repo/src/NoorVegetation.Web/bin/Release/net10.0/publish/wwwroot/_framework" "$out/framework"
rm -f "$out"/framework/*.map
cp "$repo/src/NoorVegetation.Cli/wwwroot/index.html" "$out/index.html"
cp -r "$repo/src/NoorVegetation.Cli/wwwroot/vendor" "$out/vendor"
touch "$out/.nojekyll"
echo "built $out ($(du -sh "$out" | cut -f1))"
