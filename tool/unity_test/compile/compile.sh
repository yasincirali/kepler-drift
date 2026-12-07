#!/usr/bin/env bash
# Unity-free C# compile gate for Core + Game (2026-12-07). Why: the cloud has no Unity, and before this gate the Game/ layer
# (MonoBehaviours, UI Toolkit) was first compiled by the TestFlight build; Birdie Smash lost two TestFlight builds that way
# (29 Nov 2026) and added the same gate. Roslyn (dotnet SDK) + Unity 2021.3 module reference DLLs (nuget) + Stubs.cs.
# Known errors from Unity 6-only API missing in the 2021 DLLs sit in baseline.txt (no line numbers: file + code + message).
# Any error not in the baseline is red. mcs is not used: it cannot parse local functions.
# Usage: bash tool/unity_test/compile/compile.sh             (gate)
#        bash tool/unity_test/compile/compile.sh --baseline  (rewrite the baseline after a deliberate API change)
set -euo pipefail
cd "$(dirname "$0")"
if [ ! -d ue_dll/lib/net35 ]; then
  curl -fsSL -o /tmp/ue.nupkg https://api.nuget.org/v3-flatcontainer/unityengine.modules/2021.3.33/unityengine.modules.2021.3.33.nupkg
  rm -rf ue_dll && mkdir ue_dll && unzip -q /tmp/ue.nupkg "lib/*" -d ue_dll && chmod -R u+rwX,go+rX ue_dll   # nupkg permissions can block reads (MSB3246)
fi
# Only reference the module DLLs the project actually ships (2026-12-07): ScreenCapture compiled here but broke the first
# TestFlight build because com.unity.modules.screencapture was missing from Packages/manifest.json. A DLL whose module is an
# optional package (com.unity.modules.<name>) is referenced only if the manifest lists that package; always-on core modules stay.
OPTIONAL=" ai androidjni animation assetbundle audio cloth director imageconversion imgui jsonserialize particlesystem physics physics2d screencapture terrain terrainphysics tilemap ui uielements umbra unityanalytics unitywebrequest unitywebrequestassetbundle unitywebrequestaudio unitywebrequesttexture unitywebrequestwww vehicles video vr wind xr accessibility "
MANIFEST=../../../unity/KeplerDrift/Packages/manifest.json
{ echo '<Project><ItemGroup>'; for f in ue_dll/lib/net35/*.dll; do n=$(basename "$f" .dll)
  m=$(echo "${n#UnityEngine.}" | sed 's/Module$//' | tr 'A-Z' 'a-z')
  if [[ "$OPTIONAL" == *" $m "* ]] && ! grep -q "\"com.unity.modules.$m\"" "$MANIFEST"; then continue; fi
  echo "<Reference Include=\"$n\"><HintPath>$PWD/$f</HintPath><Private>false</Private></Reference>"; done; echo '</ItemGroup></Project>'; } > ue_dll/refs.props
dotnet build -nologo -v q "-clp:NoSummary;ForceNoAlign" Compile.csproj > /tmp/kd_compile.log 2>&1 || true
{ grep -E ': error ' /tmp/kd_compile.log || true; } | sed -E 's/ \[[^]]*\]$//; s#^.*/Assets/KeplerDrift/##; s#^.*/tool/unity_test/compile/##; s/\([0-9]+,[0-9]+\)//' | sort -u > /tmp/kd_errors.txt
if [ "${1:-}" = "--baseline" ]; then cp /tmp/kd_errors.txt baseline.txt; echo "baseline: $(wc -l < baseline.txt) lines"; exit 0; fi
new=$(comm -23 /tmp/kd_errors.txt <(sort -u baseline.txt 2>/dev/null) || true)
if [ -n "$new" ]; then
  echo "New compile errors (Unity would break the TestFlight build on these):"
  echo "$new" | sed 's/^/  /'
  echo "(full log: /tmp/kd_compile.log)"
  exit 1
fi
echo "Compile gate: no new errors ($(wc -l < /tmp/kd_errors.txt) known)."
