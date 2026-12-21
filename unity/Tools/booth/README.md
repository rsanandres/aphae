# Booth interviews

Rebuild with Blender 5.3.1 from the repository root.

```sh
blender -b --factory-startup --python-exit-code 1 -P unity/Tools/booth/build.py
```

`Interview.blend` has the writing table, three cue cards and two brass-framed
waveforms. The viewer's waveforms are decoration. The producer panel gets the
actual words from the selected witness beat. The `Evidence` parent allows
the whole viewer to be hidden for a bluff.

The three timeline markers preview listening, startled and scoff at frames
1, 21 and 41 on an appended copy of Pip. The script exports the furniture
to `Assets/Resources/Props/BoothTable.glb` **before** adding the performer.
It writes the pose channels separately to `Assets/Resources/Props/BoothPoses.json`.
These are local degrees at the existing Body, Head, ArmLeft and ArmRight pivots.
The Blender rig faces −Y and uses YXZ to match Unity's ZXY order after converting
axes. The five approved actors and their identifiers stay unchanged.
