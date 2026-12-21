# Velvet fittings

Run from the repository root with Blender 5.3.1.

```sh
blender -b --factory-startup --python-exit-code 1 -P unity/Tools/velvet-props/build.py
python3 unity/Tools/velvet-props/check_clearance.py
```

This rebuilds the editable VelvetProps.blend and the single runtime export
`unity/Assets/Resources/Props/VelvetProps.glb`. The source uses Z up, X to
camera right and Y towards the back wall. The room turns 180 degrees on
import. The set data mirrors X. The exported scene sits at the room origin.

The playable room hides the static cups, globes, rail and stage microphone
from both gallery studies. The new pieces are the carpeted stage step with
footlights, pedal plinth, two ribbed microphones, bar rail with brackets, shortened side return,
three pendant lamps, three table lamps, ten coupe glasses with garnishes,
a cocktail shaker, three table footrests and a pleated booth with tiebacks,
scalloped canopy, stool, threshold and recording light. The two looks light
the same enamel, brass and fabric materials. No changes to the gallery or
the five cast models are needed.

Keep the names `Microphone stand` and `Harmony stand`. The hand targets
follow those renderers even when the player changes looks. Both mics use
the existing stage landing. The invitation-only harmony spot shares the
piano approach and adds no obstacle. The original fixed layout and walk
mask still describe older saves. If moving it off that approach in future,
update the layout mark and rerun the seeded parity and save tests.

The projecting booth has a sill, a recessed curtain and a stool centred at
(9.08, −3.91) on the visible floor. The seat offsets in velvet.json put
the cast there. The original booth approach and private area stay fixed.
The GLB check measures the side curtains against Boo's widest gesture,
the back against the sheet, the stool against the seat and both microphone
bases against the circular stage. The Play Mode checks also exercise all
five close-ups and every speaking and silent mood.

Run VelvetDuetTests and VelvetSetTests for the simulation, VelvetDuetPlayTests
and VelvetPlayTests for the imported geometry, seats and moving hands.
Set APHAE_SHOTS to a scratch folder to also capture the free-play room,
stage and bar in both looks and sizes. MatchedPictures uses the old solo
when run with the pre-duet velvet.json.
