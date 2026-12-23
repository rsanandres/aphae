#!/bin/bash
# Wrap a fresh, unmodified build from Aphae.EditorTools.DesktopBuild.BuildMac.
set -euo pipefail
cd "$(dirname "$0")/../.."
player=${1:-Builds/staging/mac/Aphae.app}
app=${2:-Builds/Aphae Corner.app}
test -x "$player/Contents/MacOS/Aphae" || { echo "Build Aphae.app first" >&2; exit 1; }
if test -e "$app"; then echo "Choose a new output path" >&2; exit 1; fi
mkdir -p "$app/Contents/"{MacOS,Helpers,Resources}
clang -O2 -fobjc-arc -mmacosx-version-min=12.0 -framework Cocoa -framework Carbon -framework AudioToolbox Tools/Corner/main.m -o "$app/Contents/MacOS/Corner"
clang -O2 -mmacosx-version-min=12.0 Tools/Corner/watch.c -o "$app/Contents/Helpers/Watch"
ditto "$player" "$app/Contents/Helpers/Aphae.app"
# Keep the headless renderer out of the Dock and the full game's launch path.
# Clone files on APFS. On other volumes the second copy costs extra space.
renderer="$app/Contents/Helpers/Room.app"
cp -cR "${player%/}" "$renderer" || ditto "$player" "$renderer"
# Keep the renderer's PlayerPrefs separate from the episode's look and volume.
plutil -replace CFBundleIdentifier -string com.rsanandres.aphae.room "$renderer/Contents/Info.plist"
plutil -insert LSBackgroundOnly -bool YES "$renderer/Contents/Info.plist"
codesign --force --sign - "$renderer"
cp "$player/Contents/Resources/PlayerIcon.icns" "$app/Contents/Resources/"
cat > "$app/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<plist version="1.0">
<dict>
    <key>CFBundleIdentifier</key><string>com.rsanandres.aphae.corner</string>
    <key>CFBundleName</key><string>Aphae Corner</string>
    <key>CFBundleExecutable</key><string>Corner</string>
    <key>CFBundleIconFile</key><string>PlayerIcon.icns</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleVersion</key><string>1</string>
    <key>LSUIElement</key><true/>
</dict>
</plist>
PLIST
codesign --force --deep --sign - "$app"
