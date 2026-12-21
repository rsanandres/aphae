# Story room performances

Each cast sheet reads across as **Night before · Night after · Paper before · Paper after**.
Rows run **Boo · Dot · Pip · Mona · Peel**. Open a sheet to inspect the full frame.

| Table | Wall | Away from the table |
| --- | --- | --- |
| [Pitch](pitch.jpg) | [Pin](pin.jpg) | [Stuck at the keyboard](stuck.jpg) |
| [Answer](answer.jpg) | [Move](move.jpg) | [Drink on a pouf](drink.jpg) |
| [Live round](table.jpg) | [Study the wall](stare.jpg) | [Booth](booth.jpg) |

## Following a card

Pip takes hold of a sheet with the telescoping picker, lifts it clear,
slides it to another slot, presses it flat and retracts the picker.
The writing travels with the sheet.

![Pip moving a card in Paper](carry.jpg)

During a pin, the sheet passes in front of the coral card and settles in
the open slot above it. The picker then pulls away.

![Pip pinning a card in Paper](pin-motion.jpg)

## Close views

Before on the left, after on the right. The booth and counter show Night
above Paper. The confession uses the game's automatic close-up.

![Booth close-up](close.jpg)

![Boo at the counter in a sad mood](coffee.jpg)

## Whispering

The three paired renders show the original pose, the first Story pass
and the revised pose. At talking distance the minimum hand-to-beak vertex
gap over 90 ticks at 60 Hz went from 0.028 to 0.102 to 0.189 character units.
The final frame measured 0.033, 0.102 and 0.190.

![Whispering at conversation distance](whisper.jpg)

In the [Night](whisper-night.jpg) and [Paper](whisper-paper.jpg) game views,
the left column is the pose at e2e3765 and the right is the revision.
Rows start at the home camera and continue at distance 6 with yaw 150°, 165°,
180° and 195°. Pitch is 30° except at 180°, where it is 42°.

The table gives the smallest projected gap during the held whisper in pixels
at 1280 × 720. For each of 155 samples per view, the test projects both meshes
and checks for a separating line every 5°. Positive values measure an empty
strip. Negative values indicate overlapping projections on every sampled axis.

| View | Night before | Night after | Paper before | Paper after |
| --- | ---: | ---: | ---: | ---: |
| Home | 3.75 | 10.06 | 4.57 | 10.65 |
| 150° | −21.58 | 22.83 | −29.43 | 16.01 |
| 165° | −15.40 | 33.24 | −17.98 | 31.16 |
| 180° | 8.13 | 52.53 | 7.34 | 51.88 |
| 195° | 15.60 | 56.69 | 15.39 | 56.31 |

The revised entry and exit also stayed clear, with a minimum of 1.10 px
at home and 17.63 px in the close views during this capture.


## How the frames were made

The comparison uses the Office scene in Play Mode. StoryPictures stages
the cast at their station transforms, hides the HUD for the sheets and
advances the game actors at 60 Hz. The table and confession frames use
live simulation events. The whisper triptych uses VelvetTests' paired
Edit Mode render in Studio lighting. WhisperViews starts a conversation,
pauses the simulation and applies the episode whisper cue to both views.
Story and Studio share the same camera settings and character scale.
No geometry is edited in the pictures.

For a new capture set APHAE_SHOTS to an absolute output directory and run
StoryPictures in Play Mode and AWhisperLeavesAGapBetweenFacesAtTalkingDistance
in Edit Mode. The earlier cast frames used the same camera positions and
baseline station transforms on ec1f1a5 with the original poses. The earlier
live table frame is from TakeStoryRoomFrames on 6b30c3a, before the Pool merge.

The seat checks measure the base mesh against the cushion. The picker test
samples hand, grip, pad and sheet, and the release test measures arm thickness
through the transition to whispering. These are sampled checks, not exhaustive
collision detection. The character poses and partly completed strokes are
presentation state. On reload the wall shows the saved positions immediately.
