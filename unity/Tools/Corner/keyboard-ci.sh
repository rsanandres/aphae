#!/bin/bash
# Hosted Mac only. Use a normal foreground app and LSUIElement test panels
# like the packaged corner. Leave permission and lock settings untouched.
set -euo pipefail
[[ ${GITHUB_ACTIONS:-} == true && ${APHAE_RUNNER:-} == github-hosted ]]
work=$(mktemp -d "$RUNNER_TEMP/aphae.XXXXXX")
trap 'touch "$work/quit"' EXIT
for tool in editor-test keyboard-test delivery-test; do
    bundle="$work/$tool.app/Contents"
    mkdir -p "$bundle/MacOS"
    clang -O2 -fobjc-arc -mmacosx-version-min=12.0 -framework Cocoa -framework Carbon -framework AudioToolbox "$tool.m" -o "$bundle/MacOS/$tool"
    plist="$bundle/Info.plist"
    plutil -create xml1 "$plist"
    plutil -insert CFBundleIdentifier -string "test.aphae.$tool" "$plist"
    plutil -insert CFBundleExecutable -string "$tool" "$plist"
    plutil -insert CFBundlePackageType -string APPL "$plist"
    if [[ $tool != editor-test ]]; then plutil -insert LSUIElement -bool YES "$plist"; fi
    codesign --force --sign - "$work/$tool.app"
done
open -n "$work/editor-test.app" --args "$work"
for ((i=0; i<100; i++)); do
    if grep -qsE '^[0-9]+ 1 0 ' "$work/state"; then break; fi
    sleep .1
done
grep -qE '^[0-9]+ 1 0 ' "$work/state" || { echo 'Test editor never acquired focus'; exit 1; }
result=0
"$work/keyboard-test.app/Contents/MacOS/keyboard-test" || result=1
"$work/delivery-test.app/Contents/MacOS/delivery-test" "$work" || result=1
exit "$result"
