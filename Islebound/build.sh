#!/usr/bin/env bash
# Builds and tests the engine-agnostic ISLEBOUND core with the Mono C# compiler.
#
# The core deliberately has no UnityEngine dependency, so the whole simulation compiles and its
# tests run here — no editor, no Unity licence, no GPU. src/Islebound.Unity is excluded: it is the
# adapter layer and only builds inside Unity.
set -euo pipefail

ROOT="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUT="$ROOT/build"
MCS="${MCS:-mcs}"

if ! command -v "$MCS" >/dev/null 2>&1; then
  echo "error: '$MCS' not found. Install the Mono C# compiler (apt-get install mono-mcs)," >&2
  echo "       or set MCS to another C# compiler." >&2
  exit 127
fi

mkdir -p "$OUT"

echo "› building Islebound.Core"
"$MCS" -target:library -langversion:latest -warnaserror+ \
  -out:"$OUT/Islebound.Core.dll" \
  $(find "$ROOT/src/Islebound.Core" -name '*.cs')

echo "› building Islebound.Tests"
"$MCS" -target:exe -langversion:latest -warnaserror+ \
  -r:"$OUT/Islebound.Core.dll" \
  -out:"$OUT/Islebound.Tests.exe" \
  $(find "$ROOT/tests/Islebound.Tests" -name '*.cs')

echo "› building Islebound.Demo"
"$MCS" -target:exe -langversion:latest -warnaserror+ \
  -r:"$OUT/Islebound.Core.dll" \
  -out:"$OUT/Islebound.Demo.exe" \
  $(find "$ROOT/samples/Islebound.Demo" -name '*.cs')

echo "› running tests"
cd "$OUT"
exec mono "$OUT/Islebound.Tests.exe"
