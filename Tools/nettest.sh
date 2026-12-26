#!/bin/bash
# The finished build against the real dedicated server, which goes down and comes back during the match.
cd "$(dirname "$0")/.." || exit 1
dotnet build Server -c Release -v q -nologo > /dev/null || exit 1
server=$(ls Server/bin/Release/*/rts-server.exe | head -1); port=$((20000 + RANDOM % 20000)); out="$(pwd -W 2>/dev/null || pwd)/Logs/nettest"
rm -rf "$out"; mkdir -p "$out"
serve() { exec "$server" --port $port --save "$out/world.save" --bases 24 --ai 3 --seed 4 --seconds "$1" >> "$out/server.log" 2>&1; }
timeout 150 "${1:-Builds/Windows/RTS.exe}" -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile "$out/player.log" -selftest "$out" -join $port > /dev/null 2>&1 & game=$!
(serve 28)
sleep 5
(serve 120) & second=$!
wait $game; code=$?
kill $second 2>/dev/null; wait $second 2>/dev/null
cat "$out/report.txt" 2>/dev/null || echo "no report was written"
grep -iE "error|exception" "$out/server.log" | head -5
exit $code
