#!/usr/bin/env bash
# Build macOS Universal and Windows x64 zips for Aphae from unity/.
# Usage:
#   ./build.sh           # build both mac and windows
#   ./build.sh all       # build both mac and windows
#   ./build.sh mac       # build macOS Universal zip only
#   ./build.sh windows   # build Windows x64 zip only
#
# Optional flags:
#   --keep-staging       keep unzipped staging folders under Builds/staging/
#
# Reads version from ProjectSettings/ProjectSettings.asset (bundleVersion).
# Override Unity path with UNITY_EDITOR=/path/to/Unity if needed.

set -euo pipefail

SCRIPT_DIR="$(cd "$(dirname "$0")" && pwd)"
cd "$SCRIPT_DIR"

TARGET="all"
KEEP_STAGING=0

for arg in "$@"; do
  case "$arg" in
    all|mac|windows)
      TARGET="$arg"
      ;;
    --keep-staging)
      KEEP_STAGING=1
      ;;
    -h|--help)
      sed -n '2,13p' "$0" | sed 's/^# \{0,1\}//'
      exit 0
      ;;
    *)
      echo "Unknown argument: $arg" >&2
      echo "Usage: ./build.sh [all|mac|windows] [--keep-staging]" >&2
      exit 2
      ;;
  esac
done

VERSION="$(awk -F': ' '/^[[:space:]]*bundleVersion:/ {print $2; exit}' ProjectSettings/ProjectSettings.asset | tr -d '\r')"
if [ -z "$VERSION" ]; then
  echo "Could not read bundleVersion from ProjectSettings/ProjectSettings.asset" >&2
  exit 1
fi

EXPECTED_ID="$(awk '
  /^[[:space:]]*applicationIdentifier:[[:space:]]*$/ { in_id=1; next }
  in_id && /^[[:space:]]*Standalone:[[:space:]]*/ { sub(/^[[:space:]]*Standalone:[[:space:]]*/, ""); print; exit }
  in_id && /^  [^ ]/ { in_id=0 }
' ProjectSettings/ProjectSettings.asset | tr -d '\r')"
if [ -z "$EXPECTED_ID" ]; then
  echo "Could not read Standalone applicationIdentifier from ProjectSettings/ProjectSettings.asset" >&2
  exit 1
fi

EDITOR_VERSION="$(awk -F': ' '/^m_EditorVersion:/ {print $2; exit}' ProjectSettings/ProjectVersion.txt | tr -d '\r')"
if [ -n "${UNITY_EDITOR:-}" ]; then
  UNITY="$UNITY_EDITOR"
elif [ -x "/Applications/Unity/Hub/Editor/${EDITOR_VERSION}/Unity.app/Contents/MacOS/Unity" ]; then
  UNITY="/Applications/Unity/Hub/Editor/${EDITOR_VERSION}/Unity.app/Contents/MacOS/Unity"
else
  echo "Unity ${EDITOR_VERSION} not found. Set UNITY_EDITOR or install ${EDITOR_VERSION}." >&2
  exit 1
fi

if [ "$TARGET" = "windows" ] || [ "$TARGET" = "all" ]; then
  EDITOR_ROOT="$(cd "$(dirname "$UNITY")/../../.." && pwd)"
  if [ ! -d "$EDITOR_ROOT/PlaybackEngines/WindowsStandaloneSupport" ] && \
     [ ! -d "$EDITOR_ROOT/Unity.app/Contents/PlaybackEngines/WindowsStandaloneSupport" ]; then
    echo "Windows Build Support (Mono) is not installed for Unity ${EDITOR_VERSION}." >&2
    echo "Install it with: unity install-modules --editor-version ${EDITOR_VERSION} -m windows-mono --no-cm" >&2
    exit 1
  fi
fi

BUILDS_DIR="$SCRIPT_DIR/Builds"
STAGING_DIR="$BUILDS_DIR/staging"
LOG_FILE="$BUILDS_DIR/build-${TARGET}.log"
mkdir -p "$BUILDS_DIR"

case "$TARGET" in
  mac)     METHOD="Aphae.EditorTools.DesktopBuild.BuildMac" ;;
  windows) METHOD="Aphae.EditorTools.DesktopBuild.BuildWindows" ;;
  all)     METHOD="Aphae.EditorTools.DesktopBuild.BuildAll" ;;
esac

echo "Building Aphae ${VERSION} (${TARGET}) with Unity ${EDITOR_VERSION}..."
"$UNITY" \
  -batchmode \
  -quit \
  -projectPath "$SCRIPT_DIR" \
  -executeMethod "$METHOD" \
  -outputDir "$STAGING_DIR" \
  -logFile "$LOG_FILE" || { echo "Unity build failed, see $LOG_FILE" >&2; exit 1; }

if [ "$TARGET" = "mac" ] || [ "$TARGET" = "all" ]; then
  APP="$STAGING_DIR/mac/Aphae.app"
  BIN="$APP/Contents/MacOS/Aphae"
  PLIST="$APP/Contents/Info.plist"
  if [ ! -x "$BIN" ]; then
    echo "Missing macOS binary at $BIN" >&2
    exit 1
  fi

  ARCHS="$(lipo -archs "$BIN")"
  case " $ARCHS " in
    *" arm64 "* ) ;;
    * ) echo "macOS binary is missing arm64 slice: $ARCHS" >&2; exit 1 ;;
  esac
  case " $ARCHS " in
    *" x86_64 "* ) ;;
    * ) echo "macOS binary is missing x86_64 slice: $ARCHS" >&2; exit 1 ;;
  esac

  BUILT_VER="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleShortVersionString' "$PLIST")"
  BUILT_ID="$(/usr/libexec/PlistBuddy -c 'Print :CFBundleIdentifier' "$PLIST")"
  if [ "$BUILT_VER" != "$VERSION" ]; then
    echo "Info.plist version mismatch: got '$BUILT_VER', expected '$VERSION'" >&2
    exit 1
  fi
  if [ "$BUILT_ID" != "$EXPECTED_ID" ]; then
    echo "Info.plist bundle ID mismatch: got '$BUILT_ID', expected '$EXPECTED_ID'" >&2
    exit 1
  fi

  MAC_ZIP="$BUILDS_DIR/aphae-${VERSION}-macos-universal.zip"
  rm -f "$MAC_ZIP"
  ditto -c -k --sequesterRsrc --keepParent "$APP" "$MAC_ZIP"
  echo "macOS:   $MAC_ZIP ($(du -h "$MAC_ZIP" | awk '{print $1}'), archs: ${ARCHS}, id: ${BUILT_ID})"
fi

if [ "$TARGET" = "windows" ] || [ "$TARGET" = "all" ]; then
  WIN_DIR="$STAGING_DIR/windows/Aphae"
  if [ ! -f "$WIN_DIR/Aphae.exe" ] || [ ! -d "$WIN_DIR/Aphae_Data" ]; then
    echo "Missing Windows build outputs under $WIN_DIR" >&2
    exit 1
  fi

  rm -rf "$WIN_DIR"/*_DoNotShip "$WIN_DIR"/*_ButDontShipItWithYourGame

  WIN_ZIP="$BUILDS_DIR/aphae-${VERSION}-windows-x64.zip"
  rm -f "$WIN_ZIP"
  (cd "$STAGING_DIR/windows" && zip -qr "$WIN_ZIP" Aphae)
  echo "Windows: $WIN_ZIP ($(du -h "$WIN_ZIP" | awk '{print $1}'))"
fi

if [ "$KEEP_STAGING" -eq 0 ]; then
  rm -rf "$STAGING_DIR"
fi
