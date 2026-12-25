#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WWWROOT_DIR="$ROOT_DIR/BoardGame/BoardGame.Web/wwwroot"
ADDONS_DIR="$ROOT_DIR/addons"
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
if [ -d "$ADDONS_DIR" ]; then
  shopt -s nullglob
  for js_file in "$ADDONS_DIR"/*/wwwroot/js/*.js "$ADDONS_DIR"/*/wwwroot/*.js; do
    "$NODE_BIN" -c "$js_file"
  done
  shopt -u nullglob
fi

echo "Exporting standalone offline web bundle to $OUT_DIR..."
rm -rf "$OUT_DIR"
mkdir -p "$OUT_DIR"
cp -a "$WWWROOT_DIR"/. "$OUT_DIR"/

if [ -d "$ADDONS_DIR" ]; then
  mkdir -p "$OUT_DIR/addons"
  "$NODE_BIN" -e '
    const fs = require("fs");
    const path = require("path");
    const addonsDir = process.argv[1];
    const outAddonsDir = process.argv[2];
    const idRe = /id\s*:\s*[\x27"]([a-z0-9_-]+)[\x27"]/;
    const addons = [];
    for (const entry of fs.readdirSync(addonsDir).sort()) {
      const packDir = path.join(addonsDir, entry);
      const manifestPath = path.join(packDir, "addon.manifest.json");
      if (!fs.existsSync(manifestPath)) continue;
      const manifest = JSON.parse(fs.readFileSync(manifestPath, "utf8"));
      if (manifest.enabledByDefault === false) continue;
      const packWww = path.join(packDir, "wwwroot");
      if (fs.existsSync(packWww)) {
        fs.cpSync(packWww, path.join(outAddonsDir, manifest.id), { recursive: true });
      }
      const scripts = (manifest.scripts || []);
      const games = scripts.map(s => {
        const rel = s.replace(/^\/+/, "");
        const scriptPath = path.join(packWww, rel);
        let gid = path.basename(rel, path.extname(rel));
        if (fs.existsSync(scriptPath)) {
          const m = fs.readFileSync(scriptPath, "utf8").match(idRe);
          if (m) gid = m[1];
        }
        return gid;
      });
      addons.push({
        id: manifest.id,
        name: manifest.name || manifest.id,
        version: manifest.version || "1.0.0",
        description: manifest.description || "",
        scripts: scripts.map(s => `addons/${manifest.id}/${s.replace(/^\/+/, "")}`),
        styles: (manifest.styles || []).map(s => `addons/${manifest.id}/${s.replace(/^\/+/, "")}`),
        games
      });
    }
    fs.writeFileSync(path.join(outAddonsDir, "catalog.json"), JSON.stringify({ addons }, null, 2));
  ' "$ADDONS_DIR" "$OUT_DIR/addons"
fi

echo "Creating archive $ARCHIVE_PATH..."
tar -czf "$ARCHIVE_PATH" -C "$OUT_DIR" .

echo "✅ Standalone offline web bundle ready:"
echo "   Directory: $OUT_DIR"
echo "   Archive:   $ARCHIVE_PATH"
echo "   To preview locally: python3 -m http.server 8090 -d \"$OUT_DIR\""
