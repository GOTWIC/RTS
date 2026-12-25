#!/bin/sh
# b.sh script.py [args]  - run one script headless
S=$1; shift
"/c/Program Files/Blender Foundation/Blender 5.2/blender.exe" --background --factory-startup --python-exit-code 1 --python "$(dirname "$0")/$S" -- "$@" 2>&1 | grep --line-buffered -v "^FBX\|^export fin\|^$\|Blender 5\|Blender quit\|Saved\|Time:\|^import\|^FBX import\|^Info: Bak\|^Fra\|cycles  \|^UR adapt" || true
