#!/bin/bash
# Starts the finished build in a window, lets it test itself without sound, and prints its report.
#   Tools/selftest.sh [path to RTS.exe]
cd "$(dirname "$0")/.." || exit 1
exe=${1:-Builds/Windows/RTS.exe}; out="$(pwd -W 2>/dev/null || pwd)/Logs/selftest"; rm -f "$out/report.txt"; mkdir -p "$out"
timeout 150 "$exe" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$out/player.log" -selftest "$out" > /dev/null 2>&1; code=$?
cat "$out/report.txt" 2>/dev/null || echo "no report was written"
exit $code
