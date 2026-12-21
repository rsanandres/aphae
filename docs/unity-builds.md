# Unity Desktop Builds

Aphae builds standalone zips for macOS (Universal: Apple silicon + Intel) and Windows (x64, Mono) from one script in `unity/`.

The first Unity release is macOS only, with Windows listed as upcoming. The Windows build is made by the script, has not been run on a Windows PC yet, and is not ready for players.

## Requirements

- Unity `6000.3.29f1` (matching `unity/ProjectSettings/ProjectVersion.txt`)
- For Windows builds from macOS, the `windows-mono` module:

```sh
unity install-modules --editor-version 6000.3.29f1 -m windows-mono --no-cm
```

## Version

The version lives in one place: `bundleVersion` in `unity/ProjectSettings/ProjectSettings.asset`.

Unity writes it into `Application.version` and macOS `Info.plist` (`CFBundleShortVersionString`), and `unity/build.sh` reads the same field to name the output zips. Do not hardcode the version anywhere else.

## Build commands

Run from `unity/`:

```sh
cd unity
./build.sh            # builds both macOS and Windows zips
./build.sh all        # same as above
./build.sh mac        # macOS Universal zip only
./build.sh windows    # Windows x64 zip only
```

Outputs land in `unity/Builds/` (gitignored):

- `unity/Builds/aphae-<version>-macos-universal.zip`
- `unity/Builds/aphae-<version>-windows-x64.zip`

Pass `--keep-staging` to keep the unzipped staging folders under `unity/Builds/staging/`. Set `UNITY_EDITOR=/path/to/Unity` if your Editor lives outside the default Unity Hub location.

`unity/build.sh` always invokes Unity directly in `-batchmode` against `unity/` and never attaches to or kills other running Unity Editors.

## Release steps

Tagging does not build or publish a release. Use these steps for a macOS Unity release.

1. From a clean checkout of the exact commit, at the repo root, build the Mac zip:

   ```sh
   ./unity/build.sh mac
   ```

   The zip is `unity/Builds/aphae-<version>-macos-universal.zip`. Read the version from `bundleVersion` in the same checkout.

2. Unzip that archive and run `--build-check` on the unzipped app. The binary is `Aphae.app/Contents/MacOS/Aphae` (productName is Aphae). `--build-check` takes an optional folder and exits non-zero if a check fails. Confirm the exit code is 0:

   ```sh
   version=$(awk '/^  bundleVersion:/ {print $2; exit}' unity/ProjectSettings/ProjectSettings.asset)
   check_dir=$(mktemp -d)
   ditto -x -k "unity/Builds/aphae-$version-macos-universal.zip" "$check_dir"
   "$check_dir/Aphae.app/Contents/MacOS/Aphae" --build-check "$check_dir/screenshots"
   echo $?
   ```

3. Tag that exact commit and push the tag. Only tag a commit that contains this workflow change, because GitHub uses the workflow file in the tagged commit, and a tag on an older commit that still has the publish step would still build and attach the Godot zips.

   ```sh
   git tag "v${version:?}" && git push origin "v$version"
   ```

4. Create the GitHub release by hand for that tag and attach only the Mac zip. Do not attach the Windows zip. Windows stays upcoming.

## Opening unsigned builds

These builds are not signed or notarized yet, so macOS and Windows will warn on first launch.

### macOS (Gatekeeper)

Downloads from a browser carry a quarantine flag. On first launch, macOS says `"Aphae" cannot be opened because Apple cannot check it for malicious software` (or `"Aphae" is damaged and can't be opened` on newer macOS versions).

To open it:

1. Unzip `aphae-<version>-macos-universal.zip` and double-click `Aphae.app` once so macOS registers the attempt.
2. Open **System Settings > Privacy & Security**, scroll to the **Security** section, and click **Open Anyway** next to `Aphae`.
3. Click **Open** in the confirmation dialog.

If macOS still refuses to open it (or reports it as damaged because of browser quarantine), strip the quarantine flag in Terminal and launch again:

```sh
xattr -dr com.apple.quarantine /path/to/Aphae.app
open /path/to/Aphae.app
```

### Windows (SmartScreen)

Status: the Windows build is made by `./build.sh windows` (and `./build.sh all`), has not been run on Windows yet, and is not ready for players. The first Unity release is macOS only, with Windows upcoming.

Once Windows builds ship, Windows Defender SmartScreen shows a blue dialog: **Windows protected your PC** ("Microsoft Defender SmartScreen prevented an unrecognized app from starting").

To open it:

1. Right-click `aphae-<version>-windows-x64.zip` and choose **Extract All...** so the entire `Aphae` folder is unpacked to disk. Do not run `Aphae.exe` directly from inside the zip preview window, or Unity cannot find `Aphae_Data` and `UnityPlayer.dll`.
2. Open the extracted `Aphae` folder and double-click `Aphae.exe`.
3. In the SmartScreen dialog, click **More info**.
4. Click **Run anyway**.

Player logs live at:

- macOS: `~/Library/Logs/rsanandres/Aphae/Player.log`
- Windows: `%USERPROFILE%\AppData\LocalLow\rsanandres\Aphae\Player.log`
