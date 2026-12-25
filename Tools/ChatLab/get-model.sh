#!/usr/bin/env bash
# Fetches the language model of the computer players and the program that runs it into Models/ (or the folder given).
#   Tools/ChatLab/get-model.sh [folder] [windows|linux]
# Every file is pinned and checked. Finished files are kept, so it can be run again.
set -euo pipefail

target="${1:-$(cd "$(dirname "$0")/../.." && pwd)/Models}"
case "${2:-$(uname -s)}" in
    linux|Linux) system=linux ;;
    *) system=windows ;;
esac

model_url=https://huggingface.co/openbmb/MiniCPM5-2B-GGUF/resolve/8ad02b786ab81e33d465e1c80562640c55ab2877/MiniCPM5-2B-Q4_K_M.gguf
model_sum=ec2d5801640099e97d8d7e8003ad4d81f336e757811f03a26173dddf386602fd
llama=https://github.com/ggml-org/llama.cpp/releases/download/b13368
windows_sum=6ddc1b22f4d41c191097cb1474e6ccc64d76f006c2b178cb04c61e64cddc103f
linux_sum=20bc773e5520fd593df1cd7f51d9845f4b7e565296fbda940db739727358ba83
license_url=https://raw.githubusercontent.com/ggml-org/llama.cpp/b13368/LICENSE
license_sum=94f29bbed6a22c35b992c5c6ebf0e7c92f13b836b90f36f461c9cf2f0f1d010d
apache_url=https://www.apache.org/licenses/LICENSE-2.0.txt
apache_sum=cfc7749b96f63bd31c3c42b5c471bf756814053e847c10f3eb003417bc523d30

matches() { [ -f "$1" ] && echo "$2 *$1" | sha256sum -c --status -; }

fetch() { # file url sha256
    if matches "$1" "$3"; then return; fi
    echo "fetching $(basename "$1")"
    curl -fL --retry 3 --progress-bar -o "$1.part" "$2"
    if ! matches "$1.part" "$3"; then rm -f "$1.part"; echo "wrong checksum: $2" >&2; exit 1; fi
    mv -f "$1.part" "$1"
}

mkdir -p "$target/llama-$system"
fetch "$target/MiniCPM5-2B-Q4_K_M.gguf" "$model_url" "$model_sum"
fetch "$target/MiniCPM5-LICENSE.txt" "$apache_url" "$apache_sum"
fetch "$target/llama-$system/LICENSE.txt" "$license_url" "$license_sum"

work="$target/.unpack"
rm -rf "$work"; mkdir -p "$work"
trap 'rm -rf "$work"' EXIT
if [ "$system" = windows ]; then
    # Only the server and what it loads
    if [ ! -f "$target/llama-windows/llama-server.exe" ]; then
        fetch "$work/llama.zip" "$llama/llama-b13368-bin-win-cpu-x64.zip" "$windows_sum"
        if command -v unzip > /dev/null; then unzip -q "$work/llama.zip" -d "$work/files"
        else mkdir "$work/files"; (cd "$work" && tar -xf llama.zip -C files); fi
        for name in llama-server.exe llama-server-impl.dll llama-common.dll llama.dll mtmd.dll libomp.dll ggml.dll ggml-base.dll 'ggml-cpu-*.dll' LICENSE-LLVM-OpenMP; do
            find "$work/files" -name "$name" -exec cp {} "$target/llama-windows/" \;
        done
    fi
elif [ ! -f "$target/llama-linux/llama-server" ]; then
    fetch "$work/llama.tar.gz" "$llama/llama-b13368-bin-ubuntu-x64.tar.gz" "$linux_sum"
    mkdir "$work/files"
    # From inside, because a path like C:/... would look like another computer to tar. Git Bash turns links into copies,
    # which works only once the files they point to are there, so it may take a few rounds
    cd "$work"
    for round in 1 2 3 4; do if tar -xzf llama.tar.gz -C files 2> /dev/null; then break; fi; done
    test -n "$(find files -name llama-server)"
    cd - > /dev/null
    find "$work/files" \( -name 'llama-server' -o -name '*.so*' -o -name 'LICENSE*' \) -exec cp -P {} "$target/llama-linux/" \;
fi
echo "ready in $target:"; du -sh "$target"/*
