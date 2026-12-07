#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WWWROOT_DIR="$ROOT_DIR/BoardGame/BoardGame.Web/wwwroot"
DIST_DIR="$ROOT_DIR/dist"
OUT_DIR="$DIST_DIR/web-offline"
ARCHIVE_PATH="$DIST_DIR/boardgame-web-offline.tar.gz"

if command -v node >/dev/null 2>&1; then
  NODE_BIN="$(command -v node)"
elif [ -x "/home/linuxbrew/.linuxbrew/bin/node" ]; then
  NODE_BIN="/home/linuxbrew/.linuxbrew/bin/node"
else
  echo "Error: Node.js not found on PATH or /home/linuxbrew/.linuxbrew/bin/node" >&2
  exit 1
fi

echo "Validating JavaScript syntax..."
"$NODE_BIN" -c "$WWWROOT_DIR/sw.js"
for js_file in "$WWWROOT_DIR"/js/*.js "$WWWROOT_DIR"/js/games/*.js; do
  "$NODE_BIN" -c "$js_file"
done

echo "Exporting standalone offline web bundle to $OUT_DIR..."
rm -rf "$OUT_DIR"
mkdir -p "$OUT_DIR"
cp -a "$WWWROOT_DIR"/. "$OUT_DIR"/

echo "Creating archive $ARCHIVE_PATH..."
tar -czf "$ARCHIVE_PATH" -C "$OUT_DIR" .

echo "✅ Standalone offline web bundle ready:"
echo "   Directory: $OUT_DIR"
echo "   Archive:   $ARCHIVE_PATH"
echo "   To preview locally: python3 -m http.server 8090 -d \"$OUT_DIR\""
