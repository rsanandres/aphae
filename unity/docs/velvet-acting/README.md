# Velvet acting cast

The original Velvet characters now inhabit the live simulation through
`Assets/Settings/VisualLibrary.asset`. The static gallery and its original
Blender files are unchanged. Studio and playable Velvet have all five; the test
office keeps its original three agents and seeded simulation.

| Stable ID / simulation name | Performer | Acting and voice |
| --- | --- | --- |
| clara / Clara | Pip | Warm, dramatic frog singer; two-foot hops, broad speech gestures, bright two-harmonic chirp |
| dave / Dave | Mona | Skeptical bar cat on the bartender's side of the bar. The stools in front are for guests. Restrained sway, raised paws and brows, low descending rasp |
| bob / Bob | Dot | Deadpan bluebird in hat and glasses; slow strut, understated gestures, low short tone |
| emma / Emma | Peel | Eager nervous banana newcomer; quick steps, tremble and wide eyes, rising high chirp |
| alice / Alice | Boo | Former employee and ghost manager; floats, airy gestures and tremolo voice |

World labels, the inspector, cards and spoken lines show the performer name
on its own. IDs and simulation names remain stable because existing relationships,
memories and dialogue use them. Descriptions and speech styles reflect the cast.

## Sources and runtime

`Tools/velvet-cast/*.blend` are editable, extracted from
`Tools/design-tests/styles/Night.blend`. `export_cast.py` reproduces those files
and the five GLBs in `Assets/Resources/Characters` with Blender 5.3.1. It keeps
original meshes and materials, removes scenery and Pip's floating music notes,
normalizes body height to 1.15 units, and adds independent rigid-part pivots.
Individual mesh origins are centered so facial scaling cannot detach the eyes.
Pupils blink with their whites, and both halves of Mona's muzzle speak together.
No skeleton, Animator, downloaded audio, or recordings are used.

`VelvetCharacter` implements the same `ICharacterVisual` contract as the primitive
cast. Walk, idle, sit, type, perch, piano, singing, sip and talk combine with happy, annoyed, sad, nervous
and smug expressions. Needs and current relationship affinity choose expressions
without writing simulation state. Pose transitions ease; gait follows game time,
while breathing follows real time. The sets' view scale and hip-placement
contract handle furniture. Each exported hip anchor is measured from its torso
base. Sit, Type, Perch and Play use the shared IsSeated helper; Sing stays
standing. Piano and microphone reaches blend onto and off the normal arm pose,
compensating paw size throughout. They use the actual instrument surfaces; the bubble anchor stays above the full motion envelope so speaking does not
make labels jitter.

The optional ICharacterPortrait contract keeps non-humanoid confession framing
independent of their torso-base hip height.

Each actor owns a short `VelvetVoice` PCM clip. Speaking triggers blips at distinct
cadences through the existing Effects volume control; pause, end of speech and
set deactivation stop playback. Destroying a view frees its clip.

## Proof

The five `*-moods.png` sheets render the actual runtime actors, left to right:
**happy · annoyed · sad · nervous · smug**. These are isolated portrait renders
from Play Mode for inspecting facial attachment and silhouettes, not normal-camera
screenshots. The temporary proof camera and layers are restored afterward.

`walk-0.png` through `walk-2.png`, `sit.png`, and `talk-0.png` through `talk-2.png`
show Dot in the real Studio at the normal camera. Movement uses the simulation's
path to the couch; sitting waits for furniture occupancy. The talk frames use a
held proof line through the regular bubble and speaking APIs. `office.png` shows
the original three-character office. Proof scripts live outside `Assets` in
`Tools/acting-proof` and are not included in the game.

To regenerate, enter Play Mode with Office.unity and run via Unity Pipeline:

```
script run --file Tools/acting-proof/Capture.cs --entry CaptureVelvet.Sheets
script run --file Tools/acting-proof/Sequence.cs --entry VelvetSequence.Run
script run --file Tools/acting-proof/Sequence.cs --entry VelvetSequence.Velvet
script run --file Tools/acting-proof/ReviewProof.cs --entry VelvetReviewProof.Run
```

Always pin CLI calls to this project path. Images initially go to `VelvetProof`
next to the Unity project; reviewed copies are kept in this documentation folder.

## Limitations

Expressions use rigid parts, not deforming skin. Mona's apron and Boo's sheet
retain their authored silhouettes; they have no invented humanoid leg skeleton.
Voices are stylized blips, not spoken words. Volume shares the Effects slider.
Short-legged performers may dangle their feet on tall stools. Instrument reaches
use bounded cartoon limb stretch while keeping paw size.
The core's original names remain visible in story logs for compatibility.

## Validation status

Unity 6000.3.29f1 on Mac, after the whisper hand, the Arcade and Velvet's own reasons:
Edit Mode 574 passed, 0 failed, 13 skipped (587). Play Mode 108 passed, 0 failed,
3 skipped (111). The Edit Mode skips are explicit benchmarks. The Play Mode
skips are picture captures, which run only when APHAE_SHOTS is set. The Story room pass gives Boo more room to lean in and lowers the whispering hand.
Over the first 90 ticks at 60 Hz the minimum sampled Boo-to-Dot hand and beak
vertex distance went from 0.028 to 0.189 character units. The final frame
went from 0.033 to 0.190. Every pair still clears 0.02 at that frame.
[Compare the pictures](../screenshots/story-acting/whisper.jpg). Name and pronoun checks that need only Core live in
CastNameCoreTests, so the GitHub core-tests job runs them. The Core tests also
passed on this Mac with .NET 10: 457 passed, 0 failed. No standalone player build
has been validated for this feature.

## Reviewed frames

### Pip

Happy · annoyed · sad · nervous · smug

![Pip moods](Pip-moods.png)

### Mona

Happy · annoyed · sad · nervous · smug

![Mona moods](Mona-moods.png)

### Dot

Happy · annoyed · sad · nervous · smug

![Dot moods](Dot-moods.png)

### Peel

Happy · annoyed · sad · nervous · smug

![Peel moods](Peel-moods.png)

### Boo

Happy · annoyed · sad · nervous · smug

![Boo moods](Boo-moods.png)

### Normal gameplay camera

![Dot walking in Studio](walk-0.png)

![Dot seated and speaking](talk-1.png)

![Original three-character office](office.png)

### Playable Velvet

![Pip singing, Dot playing piano, and the cast on stools](velvet-performance.png)

The proof script sends all five through the live navigation grid to their actual
stations, then records Sing, Play and Perch poses together.

### A whisper

A small tilt, one hand by the mouth, and a step apart in the picture only.
Where they stand in the simulation does not change. Dot with Mona, Boo with Pip, then Boo with Dot.
VelvetTests takes these in Edit Mode when APHAE_SHOTS is set, in the sets' own look and the Studio's night light.
The first two are from the side. Boo with Dot uses the original higher angle behind Dot.
The [game camera comparisons](../screenshots/story-acting/README.md#whispering) also show the default view and four close angles.

![Dot and Mona whispering](whisper-dot-mona.png)

![Boo and Pip whispering](whisper-boo-pip.png)

![Boo and Dot whispering](whisper-boo-dot.png)
