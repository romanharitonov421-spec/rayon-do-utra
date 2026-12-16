#!/usr/bin/env bash
set -eu
project="$(realpath "$(dirname "$0")/../Rayon.sbproj")"
cd "${SBOX_DIR:?Set SBOX_DIR to the sbox-server directory}"
export DOTNET_ROOT="$PWD/bin/dotnet"
export LD_LIBRARY_PATH="$PWD:$PWD/linux64:$PWD/bin/linuxsteamrt64:${LD_LIBRARY_PATH:-}"
exec ./sbox-server -nooverlay "$@" +game "$project"
