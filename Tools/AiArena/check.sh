#!/bin/bash
# Builds the arena, then checks the difficulty ranking, stalls and the course of a match. About a minute.
cd "$(dirname "$0")/../.." || exit 1
(cd Tools/AiArena && dotnet build -c Release -v q -nologo) > "${TMPDIR:-/tmp}/arena-build.log" 2>&1 || { grep " error " "${TMPDIR:-/tmp}/arena-build.log" | sort -u | head -5; exit 1; }
A=Tools/AiArena/bin/Release/net9.0/AiArena.exe
slow='{split($5,a,","); if (a[1]+0>9 || !/, .*, .* min;/) print}'
(timeout 60 $A versus easy normal 40 | tail -1; timeout 60 $A versus hard brutal 40 | tail -1; ARENA_DIFFICULTY=brutal timeout 60 $A timeline 3 2 10 14 | tail -n +3) &
(timeout 60 $A versus normal hard 40 | tail -1; echo "stalled, brutal:"; timeout 60 $A alone brutal 40 | awk "$slow"; echo "stalled, easy:"; timeout 60 $A alone easy 40 | awk "$slow") &
wait
