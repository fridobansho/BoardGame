#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
WWWROOT_DIR="$ROOT_DIR/BoardGame/BoardGame.Web/wwwroot"
ADDONS_DIR="$ROOT_DIR/addons"
ANDROID_DIR="$ROOT_DIR/BoardGame.Android"
APP_DIR="$ANDROID_DIR/app"
MAIN_DIR="$APP_DIR/src/main"
ASSETS_DIR="$MAIN_DIR/assets"
WWW_ASSETS_DIR="$ASSETS_DIR/www"
BUILD_DIR="$APP_DIR/build/cli"
GEN_DIR="$BUILD_DIR/gen"
CLASSES_DIR="$BUILD_DIR/classes"
DEX_DIR="$BUILD_DIR/dex"
DIST_DIR="$ROOT_DIR/dist"
OUT_APK="$DIST_DIR/BoardGame-Android.apk"

ANDROID_SDK="${ANDROID_SDK_ROOT:-${ANDROID_HOME:-/opt/android-sdk}}"
if [ ! -d "$ANDROID_SDK" ]; then
  echo "Error: Android SDK not found at $ANDROID_SDK (set ANDROID_SDK_ROOT)." >&2
  exit 1
fi

BUILD_TOOLS_DIR=""
for ver in 35.0.0 34.0.0 33.0.2; do
  if [ -d "$ANDROID_SDK/build-tools/$ver" ]; then
    BUILD_TOOLS_DIR="$ANDROID_SDK/build-tools/$ver"
    break
  fi
done
if [ -z "$BUILD_TOOLS_DIR" ]; then
  BUILD_TOOLS_DIR="$(ls -d "$ANDROID_SDK"/build-tools/* 2>/dev/null | sort -V | tail -n 1 || true)"
fi

PLATFORM_JAR=""
for api in android-35 android-36 android-34; do
  if [ -f "$ANDROID_SDK/platforms/$api/android.jar" ]; then
    PLATFORM_JAR="$ANDROID_SDK/platforms/$api/android.jar"
    break
  fi
done

if [ -z "$BUILD_TOOLS_DIR" ] || [ -z "$PLATFORM_JAR" ]; then
  echo "Error: Android build-tools or android.jar not found under $ANDROID_SDK" >&2
  exit 1
fi

AAPT2="$BUILD_TOOLS_DIR/aapt2"
D8="$BUILD_TOOLS_DIR/d8"
ZIPALIGN="$BUILD_TOOLS_DIR/zipalign"
APKSIGNER="$BUILD_TOOLS_DIR/apksigner"

echo "Using Android SDK: $ANDROID_SDK"
echo "  build-tools: $BUILD_TOOLS_DIR"
echo "  platform:    $PLATFORM_JAR"

if command -v node >/dev/null 2>&1; then
  NODE_BIN="$(command -v node)"
elif [ -x "/home/linuxbrew/.linuxbrew/bin/node" ]; then
  NODE_BIN="/home/linuxbrew/.linuxbrew/bin/node"
else
  NODE_BIN=""
fi

if [ -n "$NODE_BIN" ]; then
  echo "Validating JS modules..."
  "$NODE_BIN" -c "$WWWROOT_DIR/sw.js"
  for js_file in "$WWWROOT_DIR"/js/*.js "$WWWROOT_DIR"/js/games/*.js; do
    "$NODE_BIN" -c "$js_file"
  done
  if [ -d "$ADDONS_DIR" ]; then
    shopt -s nullglob
    for js_file in "$ADDONS_DIR"/*/wwwroot/js/*.js; do
      "$NODE_BIN" -c "$js_file"
    done
    shopt -u nullglob
  fi
fi

echo "Syncing web assets into $WWW_ASSETS_DIR..."
rm -rf "$WWW_ASSETS_DIR"
mkdir -p "$WWW_ASSETS_DIR"
cp -a "$WWWROOT_DIR"/. "$WWW_ASSETS_DIR"/

if [ -d "$ADDONS_DIR" ]; then
  mkdir -p "$WWW_ASSETS_DIR/addons"
  python3 -c '
import json, os, shutil, sys
addons_dir, out_dir = sys.argv[1], sys.argv[2]
addons = []
for entry in sorted(os.listdir(addons_dir)):
    pack_dir = os.path.join(addons_dir, entry)
    manifest_path = os.path.join(pack_dir, "addon.manifest.json")
    if not os.path.isfile(manifest_path):
        continue
    with open(manifest_path, "r", encoding="utf-8") as f:
        manifest = json.load(f)
    if manifest.get("enabledByDefault") is False:
        continue
    pack_www = os.path.join(pack_dir, "wwwroot")
    if os.path.isdir(pack_www):
        shutil.copytree(pack_www, os.path.join(out_dir, manifest["id"]), dirs_exist_ok=True)
    pid = manifest["id"]
    addons.append({
        "id": pid,
        "name": manifest.get("name", pid),
        "version": manifest.get("version", "1.0.0"),
        "description": manifest.get("description", ""),
        "scripts": ["addons/" + pid + "/" + s.lstrip("/") for s in manifest.get("scripts", [])],
        "styles": ["addons/" + pid + "/" + s.lstrip("/") for s in manifest.get("styles", [])]
    })
with open(os.path.join(out_dir, "catalog.json"), "w", encoding="utf-8") as f:
    json.dump({"addons": addons}, f, indent=2)
' "$ADDONS_DIR" "$WWW_ASSETS_DIR/addons"
fi

rm -rf "$BUILD_DIR"
mkdir -p "$GEN_DIR" "$CLASSES_DIR" "$DEX_DIR" "$DIST_DIR"

echo "Compiling Android resources with aapt2..."
"$AAPT2" compile --dir "$MAIN_DIR/res" -o "$BUILD_DIR/res.zip"

echo "Linking resources and assets..."
"$AAPT2" link \
  -o "$BUILD_DIR/unaligned.apk" \
  -I "$PLATFORM_JAR" \
  --manifest "$MAIN_DIR/AndroidManifest.xml" \
  -A "$ASSETS_DIR" \
  --java "$GEN_DIR" \
  "$BUILD_DIR/res.zip"

echo "Compiling Java sources..."
mapfile -t JAVA_FILES < <(find "$GEN_DIR" "$MAIN_DIR/java" -name "*.java")
javac --release 11 -cp "$PLATFORM_JAR" -d "$CLASSES_DIR" "${JAVA_FILES[@]}"

echo "Converting bytecode to DEX with d8..."
mapfile -t CLASS_FILES < <(find "$CLASSES_DIR" -name "*.class")
"$D8" --lib "$PLATFORM_JAR" --min-api 24 --output "$DEX_DIR" "${CLASS_FILES[@]}"

echo "Packaging classes.dex into APK..."
python3 - "$BUILD_DIR/unaligned.apk" "$DEX_DIR/classes.dex" << 'PYEOF'
import sys, zipfile
apk_path, dex_path = sys.argv[1], sys.argv[2]
with zipfile.ZipFile(apk_path, 'a', compression=zipfile.ZIP_DEFLATED) as zf:
    zf.write(dex_path, 'classes.dex')
PYEOF

echo "Aligning APK with zipalign..."
"$ZIPALIGN" -f -p 4 "$BUILD_DIR/unaligned.apk" "$BUILD_DIR/aligned.apk"

KEYSTORE_DIR="$HOME/.android"
KEYSTORE="$KEYSTORE_DIR/debug.keystore"
if [ ! -f "$KEYSTORE" ]; then
  echo "Generating debug signing keystore at $KEYSTORE..."
  mkdir -p "$KEYSTORE_DIR"
  keytool -genkeypair -v \
    -keystore "$KEYSTORE" \
    -storepass android \
    -alias androiddebugkey \
    -keypass android \
    -keyalg RSA \
    -keysize 2048 \
    -validity 10000 \
    -dname "CN=Android Debug,O=Android,C=US" >/dev/null 2>&1
fi

echo "Signing APK with apksigner..."
"$APKSIGNER" sign \
  --ks "$KEYSTORE" \
  --ks-pass pass:android \
  --ks-key-alias androiddebugkey \
  --key-pass pass:android \
  --out "$OUT_APK" \
  "$BUILD_DIR/aligned.apk"

echo "Verifying APK signature..."
"$APKSIGNER" verify --print-certs "$OUT_APK"

echo "✅ Android APK built and verified:"
echo "   $OUT_APK ($(du -h "$OUT_APK" | cut -f1))"
echo "   To install on a connected device: adb install -r \"$OUT_APK\""
