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

## Close views

Before on the left, after on the right. The booth and counter show Night
above Paper. The confession uses the game's automatic close-up.

![Booth close-up](close.jpg)

![Boo at the counter in a sad mood](coffee.jpg)

![Whispering at conversation distance](whisper.jpg)

## How the frames were made

The comparison uses the Office scene in Play Mode. StoryPictures stages
the cast at their station transforms, hides the HUD for the sheets and
advances the game actors at 60 Hz. The table and confession frames use
live simulation events. The whisper uses VelvetTests' paired Edit Mode
render in Studio lighting. No geometry is edited in the pictures.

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
