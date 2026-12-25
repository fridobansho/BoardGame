#!/usr/bin/env bash
set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"

# Ensure .NET is located
if [ -x "$HOME/.dotnet/dotnet" ]; then
    DOTNET_BIN="$HOME/.dotnet/dotnet"
elif command -v dotnet >/dev/null 2>&1; then
    DOTNET_BIN="$(command -v dotnet)"
elif [ -x "/home/linuxbrew/.linuxbrew/bin/dotnet" ]; then
    DOTNET_BIN="/home/linuxbrew/.linuxbrew/bin/dotnet"
else
    echo "Error: dotnet binary not found" >&2
    exit 1
fi

export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export DOTNET_NOLOGO=1
export DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
export DOTNET_SYSTEM_NET_DISABLEIPV6=1

PORT="${PORT:-5000}"
HTTPS_PORT="${HTTPS_PORT:-5001}"
CERT_PATH="$SCRIPT_DIR/certs/boardgame.pfx"

if [ -f "$CERT_PATH" ]; then
    export ASPNETCORE_Kestrel__Certificates__Default__Path="$CERT_PATH"
    export ASPNETCORE_Kestrel__Certificates__Default__Password="${BOARDGAME_CERT_PASSWORD:-boardgame}"
    URLS="${URLS:-http://0.0.0.0:${PORT};https://0.0.0.0:${HTTPS_PORT}}"
else
    URLS="${URLS:-http://0.0.0.0:${PORT}}"
fi

DLL_PATH="$SCRIPT_DIR/publish/BoardGame.Web.dll"
if [ ! -f "$DLL_PATH" ]; then
    echo "Error: Published binary not found at $DLL_PATH" >&2
    echo "Run ./install-service.sh (or dotnet build BoardGame/BoardGame.sln -c Release) first." >&2
    exit 1
fi

export ASPNETCORE_URLS="$URLS"
cd "$SCRIPT_DIR"
exec "$DOTNET_BIN" "$DLL_PATH" "$@"
