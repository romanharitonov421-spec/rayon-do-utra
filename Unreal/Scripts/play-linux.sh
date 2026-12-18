#!/bin/bash
set -eu
cd -- "$(dirname -- "$0")"
export PHOENIX_DOTNET="$PWD/dotnet/dotnet"
export DOTNET_ROOT="$PWD/dotnet"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_PROCESSOR_COUNT=1
opts=(--windowed --rendering-method gl_compatibility)
flags=()
if [[ "${1:-}" = --qa ]]; then
    opts+=(--audio-driver Dummy)
    flags+=(--qa)
elif [[ "${1:-}" = --guest ]]; then
    flags+=(--guest)
fi
if [[ ! -x "$PHOENIX_DOTNET" || ! -x "$PWD/PhoenixCheck.x86_64" ]]; then
    printf '%s\n' 'Распакуйте архив целиком на диск с правом запуска файлов.'
    exit 1
fi
if [[ "${PHOENIX_ECO:-auto}" == 1 ]] || { [[ "${PHOENIX_ECO:-auto}" != 0 ]] && ! grep -qw sse4_2 /proc/cpuinfo; }; then
    export LIBGL_ALWAYS_SOFTWARE=1 LP_NUM_THREADS=1 OMP_NUM_THREADS=1
    opts+=(--resolution 960x540 --max-fps 15)
    flags+=(--eco)
    if [[ "${1:-}" != --qa ]] && command -v systemd-run >/dev/null && systemctl --user show-environment >/dev/null 2>&1; then
        exec systemd-run --user --scope --quiet -p CPUQuota=72% nice -n 10 "$PWD/PhoenixCheck.x86_64" "${opts[@]}" -- "${flags[@]}"
    fi
else
    opts+=(--resolution 1280x720 --max-fps 50)
fi
exec nice -n 9 "$PWD/PhoenixCheck.x86_64" "${opts[@]}" -- "${flags[@]}"
