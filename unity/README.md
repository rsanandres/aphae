# Aphae — Unity port (3D vertical slice)

A 3D diorama of the Aphae office, built to try out art styles. The Godot
project at the repo root remains the main version; this is a slice of it:
the office, three agents with needs, the heuristic brain, and
conversations.

- Unity **6000.3 LTS**, URP (forward renderer), desktop
- Everything on screen is built from code at runtime: there are no art
  assets, and the scene holds only a camera, a light, a volume, an event
  system and one `Game` object

## Run it

Open `unity/` in Unity 6000.3 and press Play in `Assets/Scenes/Office.unity`.

| Input | Does |
|---|---|
| Right-drag | Orbit the camera |
| W A S D / arrows / middle-drag | Pan |
| Mouse wheel | Zoom |
| Home | Back to the whole room |
| Left-click an agent | Follow them and open their inspector (click them again to pick the follow back up after a pan) |
| Left-drag furniture | Move it (green ghost: allowed, red: not) |
| Space, `,` and `.` | Pause time, slower, faster |
| 1 2 3 4, Tab | Switch look |
| Escape | Let go of the selected agent, then the pause menu |

## The four looks

| Key | Look | What it is |
|---|---|---|
| 1 | Toon | Bevelled shapes, three light bands, dark outlines |
| 2 | Flat diorama | Sharp low-poly shapes, soft light, light fog |
| 3 | Pixelated | Rendered at about 270 lines and upscaled with whole-number pixels, two bands, 1px outlines |
| 4 | Clay | Rounded shapes, lit shading, ambient occlusion, tilt-shift blur |

A look is a `StylePreset` in `Assets/Aphae/Game/Styles/StylePreset.cs`:
how primitives are cut, how surfaces are shaded, the light, the
post-processing and the render resolution. Every colour comes from
`Palette.cs`. To add a look, add a preset to `StylePresets.All()`.

## How it is put together

```
Assets/Aphae/
  Core/     the sim, no scene objects: clock, office, needs, pathfinding,
            agents, brain, relationships, conversations (ported from the
            Godot scripts; coordinates are the Godot world pixels)
  Game/     what you see and touch: looks, room, characters, camera, UI,
            effects, sound
  Shaders/  Toon, Glow, Transparent, and two full-screen passes
  Editor/   ProjectSetup (renderer, features, materials, scene),
            StyleStateGuard (keeps shared render assets neutral)
  Tests/    EditMode tests, one file per system
```

The sim never knows about the view. Every run logs its seed as `[seed] N`
and shows it in Settings. The same seed stepped the same way replays the
same run, but ordinary play steps the sim by the frame time, which differs
from machine to machine. For a line-for-line replay, start the player with
`--seed=N --fixed-step` (or tick `Fixed Step` on the `Game` object): the sim
then takes sixty equal steps a second. Movement is not smoothed between
those steps, so this is for replaying, not for normal play.

## Tests and checks

- EditMode tests: Window > General > Test Runner, or with the Editor
  open, `unity command test run --mode editor` from the Unity CLI.
- `Aphae > Set Up 3D Project` (or `ProjectSetup.Run()`) recreates the
  renderer asset, its features and the template materials if any are
  missing, and in the office scene the key light and the event system.
  It also puts the camera pose, the lighting and the pipeline's shadow
  settings back to the project's defaults, so re-running it undoes hand
  tuning of those. It does not recreate a missing camera, volume or
  `Game` object, and it will not switch scenes over unsaved changes.
- A built player started with `--smoke-test [folder]` shows each look,
  saves a frame of it and quits; `--skip-title` starts in the run.

## Replacing primitives with models

Characters are built from primitives unless
`Assets/Settings/VisualLibrary.asset` lists a prefab for them. Furniture
is always built from primitives for now; the library is not consulted
for it.

- key `agent/<id>` (`agent/alice`, `agent/bob`, ...) for a character
- the prefab's Animator, if it has one, is driven through three
  parameters: float `Speed`, int `Pose` (the `CharacterPose` value) and
  bool `Speaking`; a child named `BubbleAnchor` marks the top of the head
- an imported model keeps its own materials: the looks' lighting,
  outlines and post-processing still apply to it, but its meshes and
  colours do not change with the look

`ICharacterVisual` (in `Game/Characters`) is the whole contract.

## Dialogue

`Assets/Aphae/Resources/Data/dialogue.json` is generated from the Godot
conversation script. After editing the pools there, run
`python3 unity/Tools/extract_dialogue.py`.

## Not in the slice

The LLM backends, memory, goals, secrets, events, saves and the rest of
the Godot roadmap systems; agent-to-agent avoidance; a real AudioMixer
(sound runs through a simple gain layer); Unity Cloud services.

## Set gallery

Start a run in Office and press **G** to visit Studio, Velvet, Arcade, Pool,
Story room and then the live office. **Tab** alternates Night and Paper in
the gallery. **Escape** goes straight back. The existing office controls
and four looks resume with the same simulation. The gallery suspends the
office hierarchy. These sets have no navigation, collision or seating.

SetGallery loads one room at a time from Resources/Gallery using glTFast.
Office.glb is the Story room study. The live office still uses OfficeView.
The sources are in design-tests at 340a6a9. Studio, Office and Pool use
export_sets.py with Blender 5.3.1. Arcade replaces each cabinet sprite
with a nine-bar sound wave in the original screen color.

Velvet.glb and VelvetPaper.glb come from styles/Night.blend and
styles/Paper.blend. They preserve the authored palettes and static poses
of Pip at the mic, Mona behind the bar, Dot in dark glasses, and Peel
and Boo at the table. Two hanging lamps move sideways for visibility.
The study's dialogue card is omitted. Both exports have 535 meshes,
five head anchors and no zero-scale nodes. The closer camera uses the
17.6-unit framing from the studies. The other four sets share the wide
camera and use lighting changes for Paper. Gallery looks skip the office
edge filter to keep faces and floorboards clean.

At 16 pixels per unit, the 18.75 × 10 floor spans 300 × 160 simulation
pixels or 75 × 40 four-pixel navigation cells. The cast includes seated
and elevated poses, so head heights are relative to the set floor.
These groups are independent of VisualLibrary and agent IDs. Gameplay
integration still needs walkable masks, use points, agent mapping,
animation rigs, expressions, seating and tests for bubbles and selection.
