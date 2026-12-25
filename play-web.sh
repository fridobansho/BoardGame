#!/usr/bin/env bash
set -euo pipefail

# Ensure .NET is available on PATH
if ! command -v dotnet >/dev/null 2>&1; then
    if [ -x "$HOME/.dotnet/dotnet" ]; then
        export PATH="$HOME/.dotnet:$PATH"
    elif [ -x "/home/linuxbrew/.linuxbrew/bin/dotnet" ]; then
        export PATH="/home/linuxbrew/.linuxbrew/bin:$PATH"
    fi
fi

# Performance & reliability flags on Linux
export DOTNET_CLI_TELEMETRY_OPTOUT=1
export DOTNET_SKIP_FIRST_TIME_EXPERIENCE=1
export DOTNET_NOLOGO=1
export DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE=1
export DOTNET_SYSTEM_NET_DISABLEIPV6=1

SCRIPT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
PROJECT_PATH="$SCRIPT_DIR/BoardGame/BoardGame.Web/BoardGame.Web.csproj"
PORT="${PORT:-5000}"
HTTPS_PORT="${HTTPS_PORT:-5001}"
CERT_PATH="$SCRIPT_DIR/certs/boardgame.pfx"

WATCH_MODE=1

# Parse command line flags
while [[ $# -gt 0 ]]; do
    case "$1" in
        --no-watch)
            WATCH_MODE=0
            shift
            ;;
        --watch|-w)
            WATCH_MODE=1
            shift
            ;;
        --port|-p)
            if [[ $# -lt 2 ]] || [[ -z "${2:-}" ]]; then
                echo "Error: --port requires a port number." >&2
                exit 1
            fi
            PORT="$2"
            shift 2
            ;;
        *)
            break
            ;;
    esac
done

if [ -f "$CERT_PATH" ]; then
    export ASPNETCORE_Kestrel__Certificates__Default__Path="$CERT_PATH"
    export ASPNETCORE_Kestrel__Certificates__Default__Password="${BOARDGAME_CERT_PASSWORD:-boardgame}"
    URLS="http://0.0.0.0:${PORT};https://0.0.0.0:${HTTPS_PORT}"
else
    URLS="http://0.0.0.0:${PORT}"
fi

# Detect primary LAN IP address
LAN_IP=""
if command -v ip >/dev/null 2>&1; then
    LAN_IP="$(ip route get 1.1.1.1 2>/dev/null | awk '{print $7; exit}' || true)"
fi
if [ -z "$LAN_IP" ] && command -v hostname >/dev/null 2>&1; then
    LAN_IP="$(hostname -I 2>/dev/null | awk '{print $1}' || true)"
fi
LAN_IP="${LAN_IP:-127.0.0.1}"

echo "=========================================================="
echo " 🎲 BoardGame Mobile-Friendly Local Web Server"
echo "=========================================================="
echo ""
echo "  💻 Local:   http://localhost:${PORT}"
if [ -f "$CERT_PATH" ]; then
    echo "  🔒 HTTPS:   https://localhost:${HTTPS_PORT}"
fi
if [ "$LAN_IP" != "127.0.0.1" ]; then
    echo "  📱 Mobile:  http://${LAN_IP}:${PORT}"
fi
echo ""
echo "  24 games available (5 core + 19 across 6 addon packs):"
echo "    • Strategy, Puzzles, Card Games, Deduction, Race & Dice, Territory & Tile"
echo "    • Pass & Play, vs AI, Solo/Daily Puzzles, and Wi-Fi Rooms"
echo ""
echo "  To play on your phone:"
echo "    1. Connect your phone to the same local Wi-Fi."
echo "    2. Open your mobile browser and go to:"
echo "       👉 http://${LAN_IP}:${PORT}"
echo "    3. Tap 'Share' in the web app to display a QR code for other devices!"
echo ""
echo "  Note: If your phone cannot connect, verify your firewall permits port ${PORT}:"
echo "        sudo firewall-cmd --add-port=${PORT}/tcp --temporary"
if [ "$WATCH_MODE" -eq 1 ]; then
    echo "  ⚡ AUTO-RECOMPILE ENABLED: changes to C# and web files reload on save!"
    echo "     (Pass --no-watch to run standard single-build server)"
    echo "=========================================================="
    echo ""
    exec dotnet watch --project "$PROJECT_PATH" run --no-restore --urls "$URLS" "$@"
else
    echo "  Standard mode active (no watch)."
    echo "=========================================================="
    echo ""
    exec dotnet run --project "$PROJECT_PATH" --no-restore --urls "$URLS" "$@"
fi
