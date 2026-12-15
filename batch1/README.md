# Velvet • art batch 1

[Ten looks](Looks.jpg) · [Cast and expressions](Cast.jpg) · [Props](Props.jpg) · [UI sampler](Sampler.jpg) · [Follow-up screens](After.jpg) · [Triangle counts, dimensions and bytes](inventory.csv)

## What to prototype

**Prototype Switchboard with the supplied toy cast.** All 13 UI screens show this line. Blocks is a separate Blender study that I would test next for its broad forehead and readable brow gesture. An opaque face survives small portraits, and the three camera tiles give Dot a reaction shot even when the other two are talking. Use Radar for the playable floor when proximity matters. For a confessional, Encore makes Dot's surprise the focus.

The first four looks come from the original Paper, Pixel, Noir and Night scenes. All ten use the Velvet framing and gestures. Both obstructing pendant assemblies move sideways in memory for these ten comparison frames. The separate UI backdrop keeps the original pendant positions. Pixel keeps the 400 × 225 raster. The other frames are 1280 × 720. The six studies test squared volumes, flat facets, wire shells, transmissive glass, wide ribbed fabric and emissive contours respectively. The reusable GLBs are a separate, simplified toy line for Unity. The studies use Blender shaders and are not ten sets of GLBs.

## Producer comparison

Day 3 at 19:42, live at 1x. Mona confronts Peel over her missing solo. Dot overhears. Mona is selected and Ask Dot has focus. The inspector and speed controls retain visible numeric values. A chevron marks the selected action and speed.

| Direction and interaction | Best use | Weak point | 800 × 450 |
|---|---|---|---|
| [01 Switchboard](Switchboard.jpg) routes a cue between three feeds | Simultaneous reactions | Room geography | Clear, meters take space |
| [02 Windowsill](Windowsill.jpg) floats a cast strip with a popover | Idle monitoring | Small figures | Readable bubbles, subtle brows |
| [03 Thread](Thread.jpg) offers chat replies beside a contact profile | Tracking speaker order | Split attention across columns | Contact portraits small |
| [04 Matchpoint](Matchpoint.jpg) stages a broadcast face-off | Fast rivalry read | Implies a winner | Strong silhouette contrast |
| [05 Splice](Splice.jpg) cues the next timeline segment | Reviewing story beats | Busy transport area | Clip names still legible |
| [06 Gambit](Gambit.jpg) plays a nudge card | Deliberate choices | Hides movement | Largest targets |
| [07 Evidence](Evidence.jpg) links pinned testimony with score strings | Tracing relationships | Strings scale poorly with cast size | Score tags need attention |
| [08 Radar](Radar.jpg) connects actors through a hearing map | Spatial decisions | Potential line crossings | Clear selection, dense backdrop |
| [09 Encore](Encore.jpg) pairs closeups with a dialogue choice | Emotion and confession | Weak location cues | Best facial read |
| [10 Dollhouse](Dollhouse.jpg) separates rooms in section | Checking adjacent spaces | Less portrait detail | Small faces, labels help |

[Switchboard confession](SwitchboardAfter.jpg) · [Radar episode wrap](RadarAfter.jpg) · [Encore confession](EncoreAfter.jpg)

Reviewed PR #10 at 2920a3b via gh pr view and gh pr diff against unity/Assets/Aphae/Game/UI. At 2× the 640 × 360 canvas, reserve the raycastable time bar at (12,12) sized 264 × 36 and the inspector at (12,476) sized 380 × 232, measured from top left. Give added controls their own raycast targets and keep bubbles passive. Show bubbles only for active gameplay and positive camera depth. Discard title-screen events. Two speaker frames fit the four-bubble cap, 150 reference-unit width and 24/34/6 top/bottom/side margins. Portrait, feed and dossier modes use dedicated slots. These are static mockups with illustrative relationships and nudges. They do not implement runtime layout, selection or the sim.

## Unity handoff

Pip, Mona, Dot, Peel and Boo return alongside Fern the sprout, Rusk the toast bear, Sola the flower and Inky the little octopus. One file per character or prop. Import at unit scale with a glTF 2.0 importer that preserves node names and local transforms. Y is up in the GLB. Origins are at the floor or supporting surface, so place tabletop items at tabletop height. The 1.82–2.20 unit cast fits the 18.75 × 10 set. The square proof cells auto-frame each asset. Use the CSV for relative scale.

The booth now has a 1.72 wide × 1.64 deep × 2.34 high standing area in front of the bench. For the Blender source orientation place a standing actor at (0, −0.57, 0.14) relative to the booth. This leaves room for the tallest head and widest hat without requiring a seated pose.

Each actor has a Body and six sibling face meshes. Happy starts at unit scale, others at zero. In the imported prefab, cache each named node. Restore localScale to Vector3.one on the active face and deactivate unused faces to skip their draws. Keep Body active. Check that the importer preserves zero-scale nodes. Example for a dictionary of face transforms only:

```cs
foreach (var pair in faces) {
    pair.Value.localScale = Vector3.one;
    pair.Value.gameObject.SetActive(pair.Key == mood);
}
```

Keys are Happy, Angry, Sad, Shocked, Smug and InLove. Materials use core glTF metallic/roughness and solid colors. Meshes are static, with no rig, colliders or navigation metadata. The CSV includes all six faces in the total. Unity 6000.3.29f1 was unlicensed during the transform follow-up. Import, shader appearance, camera-facing orientation, prefab hookup, raycasts, UI scaling and play tests still need Unity verification. PR #10's model library resolves characters only.

## Rebuild and checks

Run from this directory on macOS using Blender 5.3.1, Python 3.14, Pillow 13 and the system Arial and Georgia families. Generated proof PNGs stay local. No blend file is saved. The generators depend on the object order at base 340a6a9.

```sh
python3 -m venv /tmp/velvet-env
/tmp/velvet-env/bin/pip install Pillow==13.0.0
for script in assets.py looks.py backdrop.py; do
  /opt/homebrew/bin/blender -b --python-exit-code 1 -P "$script" || exit 1
done
/tmp/velvet-env/bin/python sheets.py
/tmp/velvet-env/bin/python ui.py
/tmp/velvet-env/bin/python verify.py
```

- assets.py exports and reimports 34 files. It switches all 54 faces, asserts one face plus body, checks visible world-space minimum Z within 0.002 of zero after Blender import and all extents between 0.03 and 4 units, then renders the proof cells. The CSV records width, depth and height in set units.
- verify.py independently parses GLB JSON to check indexed triangle totals, node names, default face scales, identity rotation and zero translation on all 88 nodes (including matrix encodings, tolerance 1e-6), byte counts, image count and frame size. It checks every top-level file against the strict 10,000,000-byte limit.
- Visual review covered the cast matrix, props, looks and UI at 1280 × 720 and 800 × 450. Cuts included a second wire treatment too close to Filament, a deep block shell hiding Boo's eyes, a decimated cube that collapsed Mona's head, and a rectangular wire cage obscuring her ears. Lantern gained a lighter core. The mug gained a raised rim and coffee to separate it from the kettle. Splice switched to portraits after the old staging put feet on tables. Dollhouse gained a floor and contact shadows. A color-only highlight gave way to a chevron.

Blender Freestyle reported automatic degenerate triangle corrections while rendering the legacy outline scenes. These scenes are only used for stills. The new GLBs use independent meshes. Re-export can vary binary layout and byte counts, so regenerate inventory.csv with the models.


## Transform regression

At 0674e88 the active leaf, cushion or lens passed its rotation to the joined object. The current verifier rejects Plant (53.29°), Sofa (12.61°), Speaker and Spotlight (90.01° each) from that revision. To reproduce from batch1 without modifying the checkout, run the current verifier against a temporary copy of the original files.

```sh
old=$(mktemp -d)
git -C .. archive 0674e88:batch1 | tar -x -C "$old"
cp verify.py "$old/"
(cd "$old" && /tmp/velvet-env/bin/python verify.py)
```

The exporter bakes rotation before assigning the floor pivot. All four keep the original bounds and triangle counts. Plant, Speaker and Spotlight match the earlier world vertices within 0.000001 units. Sofa also has small upholstery insets to remove coplanar seams. Only the microphone changed triangle count, from 860 to 2,452. The smaller mug is 0.198 units tall. The booth needs 2.845 units of depth including its sign.
