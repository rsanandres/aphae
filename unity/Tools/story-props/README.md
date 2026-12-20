# Story room props

From the repository root, with Blender 5.3.1 on PATH, run

```sh
blender -b --factory-startup --python-exit-code 1 -P unity/Tools/story-props/build.py
python3 unity/Tools/story-props/check_clearance.py
```

The script builds the editable StoryProps.blend and three self-contained GLBs in
Assets/Resources/Props. The latte and picker are moved aside in the Blender
file after export. Each export has its own origin.

The booth faces Blender −Y. PlayableSetStage loads it with the Office model's
rotation at the old booth floor centre. Its bench is 0.18 m towards the opening,
0.82 m to the top. Keep the Booth prefix on the walls, curtains, ties, seat
and roof. The camera and clearance tests use these parts by name.

The picker is authored with the grip at the origin and a one-metre reach
along Blender Z. Unity scales only the shaft length during a stroke and
moves the collar and pad to the end. The cup origin is at the sleeve.
The player does not have to place either prop in a scene.

The CI check reads mesh bounds directly from the booth export. Run the
StoryRoomTests Play Mode suite as well for actual imported geometry, the
opening, the cast's moving hands and the confession camera.
