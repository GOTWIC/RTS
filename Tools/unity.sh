#!/bin/bash
# Runs Unity without its window and prints only what matters.
#   Tools/unity.sh check              import and compile
#   Tools/unity.sh build | builddev   Windows player in Builds/
#   Tools/unity.sh edit | play        run edit mode or play mode tests [optional name filter]
#   Tools/unity.sh run <Method>       any static editor method
# The project must not be open in the editor at the same time.
set -u
cd "$(dirname "$0")/.." || exit 1
root=$(pwd -W 2>/dev/null || pwd)
version=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt | tr -d '\r')
unity="${UNITY:-/c/Program Files/Unity/Hub/Editor/$version/Editor/Unity.exe}"
[ -x "$unity" ] || { echo "Unity $version not found at $unity"; exit 2; }
mode=${1:-check}; log="Logs/ci-$mode.log"; mkdir -p Logs
args=(-batchmode -projectPath "$root" -logFile "$root/$log")
case $mode in
  check)    args+=(-nographics -executeMethod Rts.EditorTools.Ci.Check) ;;
  build)    args+=(-executeMethod Rts.EditorTools.Ci.BuildWindows) ;;
  builddev) args+=(-executeMethod Rts.EditorTools.Ci.BuildWindowsDevelopment) ;;
  edit|play)
    results="Logs/tests-$mode.xml"; rm -f "$results"
    args+=(-runTests -testPlatform "$([ "$mode" = edit ] && echo EditMode || echo PlayMode)" -testResults "$root/$results")
    [ -n "${2:-}" ] && args+=(-testFilter "$2") ;;
  run)      args+=(-executeMethod "$2") ;;
  *) echo "unknown mode $mode"; exit 2 ;;
esac
"$unity" "${args[@]}"; code=$?
grep -E "error CS|Shader error|^CI: |Aborting batchmode|No valid Unity" "$log" | sort -u | cut -c1-300 | head -40
if [ -n "${results:-}" ]; then
  if [ -f "$results" ]; then
    python - "$results" <<'PY'
import sys, xml.etree.ElementTree as ET
r = ET.parse(sys.argv[1]).getroot()
print(f"tests: {r.get('passed')} passed, {r.get('failed')} failed, {r.get('skipped')} skipped of {r.get('total')}")
for c in r.iter('test-case'):
    if c.get('result') == 'Failed':
        m = c.find('.//message'); print('FAILED', c.get('fullname'), '|', (m.text or '').strip()[:400] if m is not None else '')
PY
  else echo "no test results were written"; [ $code -eq 0 ] && code=1; fi
fi
echo "unity exit $code (full log: $log)"; exit $code
