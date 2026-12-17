#!/bin/sh
set -eu
cd -- "$(dirname -- "$0")"
export DOTNET_ROOT="$PWD/runtime"
export DOTNET_PROCESSOR_COUNT=1
export DOTNET_GCHeapHardLimit=0x08000000
exec "$DOTNET_ROOT/dotnet" ./Range.dll "$@"
