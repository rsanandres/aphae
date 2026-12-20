# Pool props and actions

From the repository root with Blender 5.3.1, run

```sh
blender -b --factory-startup --python-exit-code 1 -P unity/Tools/pool-props/build.py
```

This rebuilds the editable `PoolProps.blend` and three GLBs in
`unity/Assets/Resources/Props`. Edit the script to keep the next build in sync.
Each export has its own floor or counter origin. The preview scene then lays
them side by side. The models face Blender −Y and use the Pool room rotation.
The playable set hides the first towel roll to give both bottles space on
the moved cart. The gallery keeps its original towels.

The cabin seat centre is 0.18 m towards the door from the floor origin.
The names of the two walls, the four curtain pieces, the bench, the back
and the roof are used to check the imported geometry in Play Mode. Keep
the inside edges of both curtains at least 0.921 m from the centreline
to clear Boo's widest gesture.

## Checking the acting

Run `PoolRoomTests` in Play Mode. Set `APHAE_SHOTS` to a writable output
directory before starting Unity to include the in-game captures.
`PoolActionFrames` uses fixed camera positions and a seeded simulation.
For comparisons, run just that method with the same camera helper on the
base revision. `CastContactsAndSplashRecovery` also stages each swimmer on
both sides of a splash. `TakePoolFrames` covers the full room and confession.

The Pool reads the station, path and splash event for each view. Its timing
uses game time for swimming and real time for breathing, like the rest of
the cast. The imported rigs have no knees. Pip kicks from the hip, Dot
and Peel move their shoes, and Boo and Mona brace with their hands because
their rigs end at the sheet and apron. Mona stays out of the rings.

[Matched views](../../docs/screenshots/pool-acting/README.md)

## Regression checks

Run `python3 unity/Tools/pool-props/check_clearance.py` at the repository root
to check the shipped cabin without Unity. The script compares the station
with the exported bench, checks the hand and back clearances for Boo, and
checks that the sides, curtains and ties meet. Keep these meshes axis-aligned
at the scene root so their accessor bounds remain in the expected frame.

`PoolShieldFrames` stages Pip and Peel in each ring and captures the recoil
every nine frames. `BothHandsShieldTheTurningFace` checks both hands against
the animated eyes through the hold, for both types of reaction.
`CastContactsAndSplashRecovery` samples the width and depth of the wings and
sleeves for 35 frames after leaving a lounger and the Pool edge.
