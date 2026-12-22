# Aphae in Unity (3D, in testing)

This is the 3D version of Aphae, and new work goes here. The Godot project
at the repo root is the older version that features are ported from. The web
demo and the Windows and Linux downloads are still that one.

Play starts in the Studio with five characters. The older test office has
three agents and four looks, and O switches to it. Both have needs, the
heuristic brain, conversations, memories and secrets.

Pick the Studio, Velvet, Arcade, Pool or Story room on the call sheet.
**Play the episode** opens a [three-day run](#three-days) with the same five
cast members. Auto pace runs through quiet stretches and slows for replies.
A Studio day takes about three minutes before time spent on cards.
Pick the location again after each broadcast. **Free play** starts in the Studio.
**Continue** returns to the saved place. See [The episode](#the-episode).

Still only in Godot: two of the producer tools (nudge and interview), goals,
life events, seasons and the LLM brain.
[Not ported yet](#not-ported-yet) has more.

- Unity **6000.3 LTS** (6000.3.29f1), URP (forward renderer), desktop
- The test office is built in code. The Studio and the set gallery load
  imported Blender models. All of them share the Office scene.

## Run it

Open `unity/` in Unity 6000.3.29f1 and press Play in `Assets/Scenes/Office.unity`.

| Input | Does |
|---|---|
| 1 to 5 or left and right on the title | Select a location for Play the episode. You can also click the photo. Play again and New day during the episode keep that location. |
| Enter on the title | Play the episode (Space or a letter: free play) |
| With a save, on the title | Enter: continue. E: a new episode. F: new free play. Choosing an episode location leaves Continue alone |
| Enter or Space on a card | Next. Neither one makes a choice |
| 1, 2 or 3 on the choice | Pick that one |
| X, P or K on a card | Skip the opening, play again, keep watching. The buttons show their keys |
| Enter or Space on the closing card | Cut the episode |
| T in an episode | Toggle auto pace. Selecting 2x or 3x switches to manual pace |
| H or L on the film tab | Ask someone to back the speaker or take a jab. Click either button or let the bar run out |
| J or the star on the film tab | Keep one exchange or station action for today's edit desk. Press J again on a later moment, then Y to replace or N to keep the old star. Both answers are clickable |
| At the edit desk | 1 to 9: put a moment in, or take it out. N, M: swap the first two, or the last two. Backspace: take the last one out. Enter: show it. B: back. All of it works with the mouse too |
| On the grades | C to recut. N to air it and continue the run. K to air it and leave for free play. P to start over |
| On Last time or Final verdict | Enter or Space to see the week board. K to leave for free play. P starts a new run after the verdict |
| On the week board | Click a location or press 1 to 5 to start the next episode. B to see the reply or verdict again |
| O | Switch between the Studio and the test office. Not during an episode |
| G during free play | Step through the five gallery sets, then back to the game |
| Tab / Escape in gallery | Toggle Night and Paper / return immediately |
| Right-drag | Orbit the camera |
| W A S D / arrows / middle-drag | Pan |
| Mouse wheel | Zoom |
| Home | Back to the whole room |
| Left-click an agent | Follow them and open their inspector (click them again to pick the follow back up after a pan) |
| Space, `,` and `.` | Pause time, slower, faster |
| 1, 2, 3, 4 or Tab in a playable set | Night, Paper, Noir, Pixel or cycle to the next look |
| Esc → Settings → Compare | Try looks on the paused scene. Keep saves the choice for this room. Cancel or Esc restores the previous look. |
| 1 2 3 4 or Tab, test office only | Pick one of the four looks, or go to the next one |
| Left-drag furniture, test office only | Move it (green ghost: allowed, red: not) |
| B on the pause menu | Open the witness board. Click a photo or press its number to cycle through that person’s links. Click a symbol or use the left and right arrows to read the evidence. B or Escape returns to pause |
| Escape | Leave a confession close-up, let go of the selected agent, then the pause menu. New day there is another episode during an episode, and Title goes back to the title |

## The four office looks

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
            agents, brain, relationships, memories, secrets, conversations (ported from the
            Godot scripts; coordinates are the Godot world pixels)
  Game/     what you see and touch: looks, room, characters, camera, UI,
            effects, sound
  Shaders/  Toon, Glow, Transparent, and two full-screen passes
  Editor/   ProjectSetup (renderer, features, materials, scene),
            StyleStateGuard (keeps shared render assets neutral)
  Tests/    EditMode system tests and PlayMode gallery regressions
```

The sim never knows about the view. Every run logs its seed as `[seed] N`
and shows it in Settings. The same seed stepped the same way replays the
same run, but ordinary play steps the sim by the frame time, which differs
from machine to machine. For a line-for-line replay, start the player with
`--seed=N --fixed-step` (or tick `Fixed Step` on the `Game` object): the sim
then takes sixty equal steps a second. Movement is not smoothed between
those steps, so this is for replaying, not for normal play.

## Memory and reasons

Each agent remembers up to 12 things the others did to them
(`Core/Memories.cs`): who, what, how it felt and when. A memory fades with
game time, and a strong one fades more slowly. `Core/SocialMemory.cs` holds
the rest: what each event is worth, and how it sways a choice.

| What happened | Felt as | Half gone after |
|---|---|---|
| A talk ran to its end | +3 | 3 hours |
| A talk in which the other was short with them | -3 | 3 hours |
| Got to an object and someone had just taken it | -4 | 4 hours |
| Walked over to someone who stayed at their desk, couch or coffee | -4 | 4 hours |
| Walked over to someone already talking to another person | -5 | 5 hours |

Memories only weigh on who to walk over to and which lines to say. They
never overrule a need that sends someone to an object, and a lonely agent
stops avoiding people. Looking them up draws no random number, so a run
with a memory can be compared with the same seed without it.

Every decision records a reason, and the agent panel shows the last three
under "Why". A memory is named only when the choice would have been
different without it. Memories hold a character's id; names and pronouns
are read from the character data when the reason is written, with "they"
where the data uses neither "she" nor "he".

## Secrets and the confession booth

Everyone arrives with a secret, picked by the seed from three of their own
in `Resources/Data/secrets.json`. `Core/Secrets.cs` holds the rules.

- **Telling.** After a finished talk, someone may whisper their secret to a
  person they trust more than 40. Whoever was told may pass it on to a
  person they trust more than 60, never to its owner or to the person it is
  about. Every telling is recorded: who told whom, and when.
- **Out.** When three people besides the owner know, it is out, once. The
  owner holds it against those who really passed it on and remembers who
  kept quiet; the others remember their part. These are ordinary memories,
  so they change who people walk up to, and turn up under "Why".
  Secrets can get out in the Studio, which has five characters. The test
  office has only three, so nothing gets out there.
- **New ones.** With nothing left to hide, a strong memory that still
  matters after an hour becomes a secret about that person. Nobody has more
  than one hidden secret.
- **Words.** Nothing outside the booth shows or speaks what a secret says.
  A whisper shows a line like "Can you keep something to yourself?".

Secrets draw from their own random numbers, so a run is the one its seed
always gave until a secret or a booth changes something.

Two settings are data:

- `telling_rate` in `secrets.json` scales how often secrets are told. 1 is
  the default; 0.5 about halves how many get out. The trust limits and the
  three people stay as they are.
- `Resources/Data/relationships.json` is how much each of the cast trusts
  the others on day one. Affinity still starts at zero.

`SECRET_PACING.md` has measurements of both.

A set has a booth if it has an object of type `confession_booth`:
`office.Place(OfficeObject.ConfessionBooth, position)`. One person uses it
at a time, standing at its `UsePoint`. With no booth nobody decides to go;
with one, they go only when no need is pressing. The Studio has one and
the test office has none. A camera or UI listens to `Simulation.Secrets`:

| Event | When |
|---|---|
| `ConfessionStarted` | They have sat down. Has the agent and the booth |
| `BoothLine` | A line, and how many game seconds to show it: an opener, then the admission |
| `Admitted` | The admission was said to the end, and counts |
| `ConfessionEnded` | They are out. `Said` is false if they were pulled away first |

`InBooth` is who is in there now and `Admissions` is all the player has
been told. Without a model the booth is invisible; the lines show in the
speech bubble.

### A private booth

From the moment someone sets off to confess until they are done, the booth
and the floor in front of it are theirs. `Core/BoothPrivacy.cs` holds the
rule.

- Nobody else picks a spot or a seat there. Walking past is fine.
- Anyone already there steps out. A talk or a task going on there is not cut
  off; nobody sets off to confess until it is over.
- Nobody picks that person for a chat. Someone on their way to them drops
  it, with no bad memory on either side.
- One person heads in at a time.

The area comes from the station: its seat, the way it faces and how big the
set draws people. It reaches 2.68 of the set's character scale in front of
the seat, 1.5 to each side and 1 behind. In front and to the sides that is
what the close-up shows on a 16:9 screen, plus the width of a head. In the
Studio it is 3.9 units in front, which is about 2.4 past the opening, and
2.2 to each side. Nothing extra is needed in a set's data, and a set with no
booth plays out as it did before.

### The close-up

When someone on screen confesses, the camera can cut to their face.
Settings > Confession camera says when:

| Choice | What happens |
|---|---|
| Always cut | The camera cuts to them by itself |
| Ask (the default) | A button, "Confession in the booth", cuts to them when clicked. It goes away when they are done |
| Never | Only the speech bubble |

- **Getting out.** The view comes back when the confession ends. Moving the
  camera, selecting someone, changing set, a menu, the gallery or Escape
  gets out sooner, and the input then acts on the player's own view. Pause
  and speed keys do not. The camera never cuts back in by itself for the
  same confession, but the button is there to look again.
- **Caption.** The line shows at the bottom, in place of the bubble. Each
  one stays long enough to read in real time at every game speed, so at 3x
  the last one often finishes over the normal view. If someone else sits
  down before it has been read, "Always cut" waits so that nobody's face is
  shown over another person's words, and both admissions get their time.
  Someone who talks in the room before theirs has been read has a bubble as
  well, and the caption keeps their name on it.
- **When it waits.** "Always cut" does not cut in while the player is moving
  the camera or dragging furniture. Someone already talking when the set
  comes on screen is only offered.

The code is in `Game/Booth`:

| File | What it does |
|---|---|
| `ConfessionCloseUp` | The rules: when to cut, offer, leave and come back |
| `CloseUpShot` | Where the camera goes, and what it hides on the way |
| `CaptionQueue` | How long each line stays |
| `ConfessionOverlay` | How the button and the caption look, and nothing else |

A set needs nothing extra: a station of kind `confession_booth` is enough,
facing any way. The head comes from the character's `BubbleAnchor` and the
direction from the station. Anything standing between the camera and the
person, such as a prop or someone walking by, is not drawn during the shot.
An animated character gets pose `Sit` with `Speaking` on while they talk.

To save pictures of all this, run the PlayMode test `TakeFrames` with
`APHAE_SHOTS` set to a folder.

## The episode

One day, 08:00 to 22:00, on top of an ordinary simulation. The rules are in
`Core/Episode`, with no scene objects. The numbers are in
`Resources/Data/episode.json` and every word is in `episode_lines.json`.

1. Title card, then one card for each of the five. The clock is held while
   any card is up.
2. The first secret admitted in the booth is the tape. If nobody has gone,
   someone is sent, and then someone else, until there is one. The first
   call is at 10:30 in the Studio, 10:15 in Velvet, 10:10 in the Arcade,
   10:00 at the Pool and 10:20 in the Story room.
3. At 15:00 a card asks what to do with it. Each option says what is likely,
   read from the same chances the outcome is rolled from.
   - **Air**: everybody knows at once. Each of the others takes a side.
   - **Bury**: the owner relaxes and tells one more person. Someone may ask
     about the gap.
   - **Warn**: the owner tells people themselves, blames someone, or stops
     talking to anybody for two hours.
4. At 22:00 the ending is read off what is true by then. It is never rolled.

   - It got out, and as many stood by the owner as turned on them, or more.
   - It got out, and more turned on them than stood by them.
   - It stayed in, and nobody fell out with the owner over it.
   - It stayed in, and somebody did.

Then **Cut the episode** (below), **Play again** (a new seed) or **Keep
watching**, which goes on as free play in the same simulation.

- After a fresh exchange or a shared station action, the film tab can offer
  seven game minutes to ask the other person for a reply. The buttons show
  their chance of refusing. A refusal costs five points of trust in you.
  A warm answer brings them closer, a jab hurts. Star either side to keep
  both shots on the desk. Passing leaves the scene alone. These calls use
  neither of the two Producer moves.
- The producer's two moves a day work as they do in free play, before and
  after the choice, and their backfires cost the same trust the choice does.
  The wrap says what each one was and what came of it. One that is still
  waiting at 15:00 or 22:00 holds nothing up.
- What people remember of a move weighs on what they do about the tape: who
  is kind, who asks, who gets told or blamed, who passes it on. It counts as much as it still
  hurts or pleases by then. Air on the choice card says so if it shifts the
  chance by enough. Warn never does, because it seldom matters there. The
  wrap names a move only if the same roll without that memory would have gone
  the other way. The weights are under `moves` in
  `episode.json`.
- From 11:00 the day picks up (`Core/Episode/EpisodePace.cs`, numbers under
  `pace`). Whoever has finished something decides what is next within a
  minute, instead of waiting for their turn. Nobody strolls twice within ten
  minutes (`strollMinutes`), so nobody paces while what they need is taken.
  Nobody stops someone with a need
  below 60 for a chat. In a chat people first bring up what has happened: the
  tape, then the producer's moves, then how somebody treated them. Never to
  that person's face, and never about a secret that is still in. The lines
  are the ones the booth has for memories. Free play has none of this.
- At 20:15 there can be one more scene about the tape: someone who was told
  it is thanked for keeping it, as far as the owner knows, someone who was refused asks again, or an owner
  who had gone quiet comes back. With nothing on record to go on there is none.
- A confession under way at 20:00 is waited for. One that comes later still
  makes no tape, and the wrap says it came too late.
- Two people on their way to seats they agreed to are not called to the booth.
  Somebody else is. From 14:30, with nobody else left, they are called anyway.
- The closing cards are made of `EpisodeRecord`s: memories, tellings, changes
  of trust, times and moves. Every line carries the records it states, and
  `EpisodeTests` checks them against the simulation.
- `Episode` does the stepping while it runs: steps of 1/128 of a game minute
  at every speed, more of them when it is faster. The same seed, the same
  moves and the same choice give the same episode however it was watched.
- Reactions and words have random numbers of their own, so free play is the
  one the seed always gave.
- The seed also shuffles who joins first and where they start, or Emma would
  have the tape in two episodes out of five.
- **The secret on the tape goes round** (`Core/Episode/EpisodeSpread.cs`,
  numbers under `spread`). Every other secret stays with whoever was told.
  - Someone who was told may pass it on at the end of a finished talk, once
    each, to a person they trust. Less agreeable and more nervous people do it
    more, and so do people with something against the owner. Three who know and
    it is out.
  - Before 15:00 it goes one step at most, and only while exactly one person
    knows. After Bury it goes further than after Warn. Someone the owner has
    blamed is the most likely to talk.
  - The owner is not told that it happened. Whoever was told can go to the
    owner and say they have heard, and from whom, or say it when the two of
    them talk anyway. Then the owner holds it against the one who passed it on
    and goes to ask them.
  - The room shows it: the two lean in, and a line by the clock says who told
    whom for four real seconds at any speed. The wrap names the chain.
  - It has random numbers of its own, so an episode in which nobody passes it
    on goes as it would without this.
- If every tape has got out by itself, one more person is sent at 13:40. If
  that fails too, the choice is about a secret everyone knows, with its own
  words. Both are rare.
- `Game/Episode/EpisodeDirector.cs` runs it on screen. How the cards look is
  all in `EpisodeCards.cs`, the line next to the clock in `EpisodeBar.cs`, and
  the one under it, about who told whom, in `EpisodeNote.cs`.
- It runs on any set with a booth. `episode.json` says which one it opens in.

[EPISODE_PACING.md](EPISODE_PACING.md) has how a hundred seeds end.

### Cutting the episode

![The edit desk with a full cut](docs/screenshots/cut-desk-full.jpg)

Three moments out of the day, in order: an opening, a middle and an ending.
Two audiences watch the same cut and each gives it a letter. The rules are in
`Core/Episode/Cut`, the numbers in `Resources/Data/cut.json`, and the words in
`episode_lines.json`, under `cut_`.

- **The footage** (`EpisodeFootage.cs`) is written down while the day runs, as
  ids, times and the line that was said. It only listens. It takes no random
  numbers and changes nothing, so the day is the one it would have been
  without it.
- The desk can also offer illustrated stills of things that happened in the
  room. Velvet has the piano and a **completed** duet. The Arcade has
  air hockey, watching a cabinet and dancing together. The Pool has
  floats and splashes. In the Story room someone pins a card, builds on
  a pitch or shoots it down. A caption describes the action. Nobody is
  quoted, and no secret travels with the still.
- Nothing is footage that the player could not have seen or heard. The booth
  is, as they heard it. A secret whispered to somebody is not, except the one
  on the tape, because only that one gets a line by the clock.
- The desk offers six to nine moments. Another one from the same person, of the
  same kind or with the same tag is worth less, so they get mixed. No rule
  stops one from being more than half of them, but over the 1,200 days that
  were measured none ever was.
- **The star** keeps the latest eligible joke, kindness, row, cold remark,
  praise, grumble or station action on the desk. It lasts for the episode day.
  The tab shows a time, the cast involved and a quote or action caption.
  A star takes the last ranked slot if the desk is full. It never picks a
  place in the cut. The producer's Pick a Star move is independent.
- **Witnesses** live in each saved place. Read `Simulation.Witnesses.Beats`
  or `Find(id)` with a clip's `beatId`. Each beat has a stable local id,
  original participant ids, absolute game minutes, the observed words and
  a nullable `PublicAt`. A positive `Still` identifies the frame of a station
  action, which has no spoken line. Use `Observed` for quotable material. Whisper and
  reveal records have no quote, even after disclosure. Count only `reveal`
  beats for distinct disclosures. An observed third party goes in `About`
  and need not have witnessed the exchange. Room announcements, played tapes
  and screened clips get a public time. Learning the same secret elsewhere
  leaves the words of a private exchange private. A skipped intro can be
  screened and still have no observed words. Old saves recover available
  observations and start unstarred.
- **The witness board** reads the current place’s saved observations when
  opened. The five numbered prints use the same cast models as the room.
  Friends and Rivals mark an exchange of kind words or a two-sided row.
  A joke, a cold remark or gossip about a third person is insufficient.
  Crush points one way and requires Pip’s explicit spoken declaration.
  Told follows a named handoff, never the subject of a rumour. A planted
  rumour links two cast members only once the wrap names its recipient.
  Private words stay off the board, even after a public reveal.
  The latest example of each kind and direction gets a note. Pairs share a
  string, so step through the notes to see each direction or kind. Blank
  space means there is no such evidence. The board never reads relationship
  scores, changes play or saves its own history.
- **The grades** (`CutScreening.cs`) come from the cut alone. The same footage
  and the same cut always get the same two letters. The Blankets like kindness
  and count the ending twice. The Keyholes like secrets and trouble and count
  the opening twice. Both like it when the same person keeps turning up, and
  neither likes the same thing twice. The comments are the biggest reasons for
  the grade, the biggest first. Only the wording depends on what was said
  about the cut before.
- A secret that is still in gets out if a moment in the cut gives it away. The
  grades name each one, and the player can go back and change the cut. N or
  K settles the list. If one of them gets out by itself in the night,
  whoever has not heard it still does at 08:00.
- **The night** runs after N or K on the grades, and only after a cut.
  The same simulation runs from 22:00 to 08:00, in the steps the day is made of, a few
  milliseconds a frame behind a card. Nothing of it is shown or heard
  (`GameRoot.Hush`). Without a cut, free play goes on at 22:00.
- **The morning** (`CutMorning.cs`): everyone watches it at 08:00. Somebody
  whose booth words were used trusts the producer less, and so does somebody
  shown at their worst. Who talked about whom is remembered by the one it was
  about. None of this pushes out a memory that came of a secret: if there is
  no room it is not kept, and the trust goes down all the same. A secret gets
  out by the rule for a tape (`Secrets.Air`). They say so
  in bubbles, and the booth and the inspector know about it afterwards.
- `Game/Episode/EpisodeCutCards.cs` lays out the desk, grades and night.
  Each kind of moment has a symbol and a word. A heavy border marks
  each pick, and its heading says where it goes. Hover for the whole line.
  The art comes from [Tools/EpisodeCut.svg](Tools/EpisodeCut.svg). Its first
  comment gives the command to refresh the PNG under `Assets/Aphae/Resources`.
  The atlas uses the same top-left coordinates as the cards, at two pixels
  per unit. All words and grade letters are still live text.

[CUT_PACING.md](CUT_PACING.md) has the spread of the grades, what a secret
costs, and how long a night takes.

A build can play one by itself and save a picture of every card:
`Aphae.app/Contents/MacOS/Aphae --play-episode warn /some/folder`, with
`air` or `bury` for the other choices, `--speed 3` to hurry and `--moves` to
make both moves on the way. At the end it cuts the episode, with a booth
moment first, and sleeps on it.

### Three days

**N** on the grades keeps the run going. The cast watches at 08:00. On the
second and third mornings the person in the closing shot answers the way
you showed them. Change the ending on the desk to give someone else the
last word. A day without a tape still has a cut.

The **week board** shows the three moments in order, their times, the location
and both grades. Pick a venue for the new day, including the one you just
left. Trust, relationships, grudges, secrets and their tellings follow the
cast. A refusal can leave a reminder the next morning without charging trust
again. Everyone gets a fresh start at the new stations. The producer gets
two moves and a new star to use. **K** leaves the run for free play.

After the third cut the **final verdict** counts A and B grades for each
audience. Two or more win that audience. The number of public reveals
counts each disclosed secret once, even if its tape also airs.

- `Core/Episode/Week.cs` stores a venue, three witness ids and the two
  original grades per broadcast in the saved witness log. A draft adds
  nothing. Reopening a reply never rerolls a line or plays the cut again.
- The person, time and subject on the cards come from screened witness
  records. A still can show an action without a quote. A handoff never
  supplies the words of a whisper. Booth evidence follows the same cast
  across locations with its original participants.
- `Game/Episode/ScreeningCards.cs` lays out the cards. See the
  [matched frames and save checks](docs/screenshots/week/README.md) and
  [art sources](Tools/screening/README.md).

## Saves

The game saves by itself, and the title offers Continue. A save is the whole
game: the place the player is in, its episode if one is running, and every
other place they have been to. The rules and the file are in `Core/Save/`,
and when to save is in `Game/Save/SaveKeeper.cs`.

**The rule: saving and loading changes nothing.** A game that was saved,
closed and loaded at any minute goes on exactly like one that never was.
Saving takes no random numbers.

"Exactly" is for equal steps. An episode always takes equal steps. Free play
follows the frame rate, and one frame that comes a millisecond later can
already make it another day, with or without a save. So after a load free
play goes on from exactly the same state, but nobody can play the same
evening twice by loading it twice, unless the game runs with `--fixed-step`.

How it works:

- `SavedGame.Write` and `SavedGame.Read` are all there is to call, and
  `SavedGame.Peek` says what the title needs to know. Reading throws a
  `SaveException` and nothing else. Its `Problem` is `Damaged`, `Older` or
  `Newer`.
- Never in the middle of a step: `SavedGame.MayWrite` is false then.
- `SaveMap.cs` names every field of every class in Core. Loading builds the
  place from its data, as if it had just opened, and then fills in what was
  saved.
- Whatever shows the game has to listen before the first step after a load.
  Some lines are only picked when somebody hears them (`BoothLine`,
  `Remarked`, `Told`, `Whispered`), and picking takes a random number.
- Each place has a part of the file to itself. One that cannot be read is
  named in `StartFresh`, and only that place starts again. If it is the one
  the player is in, the whole save cannot be read. Nor can one with bytes left
  over in its front part or after its last place.
- If a set's layout has changed since the save, everybody stands up where
  they are, or next to it if something is in the way now.
- A save is read as if a stranger had written it. Counts are checked before
  anything is made, and only the classes in `SaveMap.cs` can be.
- Nothing about the player is in it: no names, no folders. A test looks.

When it saves:

- Every 30 seconds, when a card changes, after a choice, a change to the cut,
  a move or a change of place, when the window loses focus, on the way to the
  title or a new day, and on quitting. A crash costs 30 seconds at most.
- The bytes are put together between two frames' steps. Another thread takes
  them to the disk.
- A new game leaves the old save alone until its first card is closed, or
  until it has had a minute of free play. So a wrong click costs nothing.
  A game that goes on from the save before the last one follows the same
  rule, with its first card, its first choice or a minute with no card up.
  Until then both files stay as they are, also when the window loses focus or
  the game quits.
- After an error in the simulation nothing is saved any more until the game
  is started again or goes back to the title. A broken game must not take the
  place of a good save. A line says so once. Continue on the title then opens
  the last save from before the error, and saving works again in it. If there
  is no save to go back to, the line says to start over instead.
- If the disk is full or the folder is locked, the old save stays, a line
  says so once, and it tries again.

- If Aphae is open twice, the first one to save goes on saving. The other
  finds a save that it has neither read nor written, leaves it alone, says so
  once and stops saving. It compares the content, right before it would put
  its own there. If both save within the same few milliseconds, one may not
  see the other: the later save then stays, it is a whole one, and the copy
  that lost finds out with its next save.

The files, in `~/Library/Application Support/rsanandres/Aphae` on a Mac and
`AppData\LocalLow\rsanandres\Aphae` on Windows:

- `game.save`, and `game.before.save` with the one before it. If the first is
  damaged, or from an older or a newer version, the title goes on from the
  second and says so.
- `game.new.0123456789ab.1.5e0c7a92d114.none.save` is the next one while it is
  being written. It is put on the disk before it takes the place of the last
  one. The name says which run writes it, a number higher than any other such
  file there, and the first digits of the SHA-256 of `game.save` and
  `game.before.save` as they were then (`none` if there was none).
- `game 2026-12-16 14-05-33 damaged.save`, or `older` or `newer`: a save that
  could not be read. It gets that name right before another one would have
  replaced it.

What is kept, and what is not:

- **Kept:** the last save, the one before it, and every file the game finds in
  place of one of those two and cannot open, or not all of. Those get a dated
  name, and the game never touches them again.
- **Replaced:** the one before the one before. Each save takes the place of
  `game.before.save` with the last one.
- **Removed:** unfinished files (`game.new...`) of a game that was killed. Each
  run removes only what it has itself seen lying there unchanged for a minute,
  and looks when it saves. It leaves one from a newer version alone, and any
  that is too long for a save. A run whose own new save could not take its
  place removes that one itself.

If a game is killed in the middle of the swap, there is no `game.save`, and
the title finishes it. The times of the files say nothing here, because the
clock can be set. The names do:

- A new one that was written to take the place of what is `game.before.save`
  now, or that names it as the one before, is later than it. The title goes on
  from that one. Of several, the one with the highest number.
- One that names neither is left from some earlier day. `game.before.save` is
  better.
- If the name does not say, `game.before.save` is opened if it is good, and the
  new one is kept as `game 2026-12-16 14-05-33 unfinished.save`. If there is no
  good one before, the new one is opened.
- A whole new one next to a last save that cannot be opened is kept under such
  a name too, unless it is from some earlier day.

Only a game the player started uses that folder. The Editor saves in
`Library/aphae-saves`. `--play-episode`, `--build-check`, `--smoke-test` and
`--save-check` save in `aphae-saves` inside the folder they are given, and
`--skip-title` and `--episode` in a temporary one. Tests save nothing unless they name a folder
(`SaveFolder.ForTests`). `--save-folder /some/folder` puts the save where you
want it.

The first three of those checks start as if nothing was saved there, so that
a second run in the same folder goes like the first. The first save of that
run makes the old one the one before, and the next replaces it.

To see a build quit and go on for real, start it twice:
`Aphae.app/Contents/MacOS/Aphae --save-check /some/folder`. The first time
it goes to every place, plays into an episode, measures the frames and quits.
The second time it presses Continue and compares what it loaded with the file.

What it costs, on Unity's runtime on an M3 Pro, the middle of 60 tries in
the Editor (`PrintSizesAndTimes`, run by name; a KB is 1000 bytes):

| | Size | Write | Read |
|---|---|---|---|
| One place, day 1 | 6 to 14 KB | up to 0.7 ms | up to 1.8 ms |
| One place, day 7 | 8 to 22 KB | up to 1.1 ms | up to 2.5 ms |
| One place, day 30 | 11 to 43 KB | up to 2.7 ms | up to 10.6 ms |
| An episode, at night | 19 to 26 KB | up to 1.2 ms | up to 3.3 ms |

A build saves only now and then, and then it takes longer. With all six places
visited and an episode running (43 KB), `--save-check` took 7 ms to put a save
together, and 10 ms at most. The longest frame was 33.5 ms with a save in it
and 31.3 ms without, and in a second run 31.9 and 27.7 ms. Another copy of
Aphae was open during all of these.

When you change something in Core:

- **A new field or class.** `EverythingInTheSimIsInTheSaveMap` fails until
  `SaveMap.cs` names it: `Saves` for what changes, `Built` for what is the
  same whenever the place is built, `Without` and a reason for what does not
  matter. Once a version with saves is out, use `Added` in place of `Saves`.
  An older save then leaves the field as the class starts it, so make sure
  that is right for a game that is already running. The test cannot tell
  whether the word you picked is the right one. The tests that load every
  minute can, if their days come past it.
- **A new name for a field.** `Saves("oldName=newName")`.
- **A field that goes.** `Had("oldName")`, by the name the save has: the
  field's without the `_`.
- **A value that means something else now**, or anything else that the above
  cannot put right: raise `SavedGame.Format` and refuse or convert the older
  one in `SavedGame.Read`. A version that meets a higher number than its own
  says `Newer` and touches nothing.
- **A struct** (`ScriptLine`, `Telling`) is saved by the order of its names in
  `SaveMap.cs`, without them. Any change to one needs a new `Format`.
- **Somebody or something that leaves a set** makes every save with it
  `Older`.
- **State that a function keeps to itself** (a variable it has captured)
  cannot be saved. Keep it in a field.

Sample saves are in `Tests/EditMode/SampleSaves`, and
`ASaveFromAnEarlierVersionStillGoesOn` loads every one and plays on.
`before-the-first.save` is from before any version with saves was out. It
only keeps the test working: if it stands in the way before that release,
delete it and write another. **With every release, add one from that
version, and never change or delete it afterwards**:

```bash
APHAE_SAMPLE_NAME=v0.5.0 dotnet test unity/CoreTests/Aphae.Tests -c Release --filter Name=WriteASample
```

Commit the file with the `.meta` Unity makes for it. If a sample no longer
loads, players of that version lose their game: that is a decision, not a
test to fix.

The long check plays 20 seeds of everything, all saved and loaded every
minute. Run it before a pull request that touches Core. `PrintSizesAndTimes`
says how big saves are and how long they take.

```bash
dotnet test unity/CoreTests/Aphae.Tests -c Release --filter Name=EveryMinuteOverManySeeds
```

## Tests and checks

- EditMode tests: Window > General > Test Runner, or with the Editor
  open, `unity command test run --mode editor` from the Unity CLI.
- `Aphae > Set Up 3D Project` (or `ProjectSetup.Run()`) recreates the
  renderer asset, its features and the template materials if any are
  missing, and in the office scene the key light and the event system.
  It also puts the camera pose, the lighting and the pipeline's shadow
  settings back to the project's defaults, so re-running it undoes hand
  tuning of those. It does not recreate a missing camera, volume or
  `Game` object. It opens the office scene on its own, so it does nothing
  at all while any open scene has unsaved changes.
- A built player started with `--smoke-test [folder]` shows each look,
  saves a frame of it and quits; `--skip-title` starts in the run.
  `--build-check [folder]` runs a standalone build check (Title, live
  Studio soak and FPS, following an agent, confession close-up, Set
  Gallery, every playable place after the Studio, Settings, audio, and
  Quit), saves screenshots to `[folder]`, leaves saved player settings
  untouched, and exits non-zero if any check fails. Those places are the
  same ones the O key switches to, in that order, not a fixed list of
  names. The test office is passed through and not checked.
  `--place-seconds=N` is how long each of them runs at 3x (default 20).
  Each one saves a picture as it opens, halfway through, and at the end,
  and the log records how many lines were said and how far each person
  moved. That run uses the look the place opened in. Every other look is
  checked for meshes and materials, without that wait, and the player's
  look is put back in memory only. The check fails if a place does not
  open, if opening it throws, if no place was visited, if nobody there
  moves or speaks, if a mesh renderer has no mesh or material, if a
  material has no shader, an unsupported shader, or Unity's error shader,
  or if the log records an error. It finishes back in the Studio. If the
  check hangs, a deadline moves forward at each step and place and quits
  with code 1 within a few minutes, including when a place runs for 120
  seconds. If the output folder cannot be made, it quits with code 1.

## Replacing live office primitives with models

Characters are built from primitives unless
`Assets/Settings/VisualLibrary.asset` lists a prefab for them. Furniture
is always built from primitives for now; the library is not consulted
for it.

- key `agent/<id>` (`agent/alice`, `agent/bob`, ...) for a character
- the prefab's Animator, if it has one, is driven through three
  parameters: float `Speed`, int `Pose` (the `CharacterPose` value) and
  bool `Speaking`; a child named `BubbleAnchor` marks the top of the head
- the test office, Night and Paper keep imported character materials.
  Noir and Pixel swap materials on the live models. The same meshes,
  rig, poses and picking targets stay in place.

`ICharacterVisual` (in `Game/Characters`) is the whole contract.

## Speech bubbles

A bubble with nothing near it sits above its speaker. When bubbles would
cover each other they move just far enough apart to be read, in the same
left to right order as their speakers, and stay on screen and clear of the
panels. Someone in the booth whose line is in the caption has no bubble for it, and
pushes nobody. `Game/UI/BubbleLayout.cs` works out the places and keeps to
the arrangement it has until another is clearly better, so bubbles do not
jump about.

There is one bubble a person, and at most four in all. Small talk replaces
small talk. A line that matters is up for all of the time it has at that
speed:

- what somebody says about the tape, and the morning after about the cut
- what is said in the booth
- a talk somebody came over to have: blaming, asking, confiding, owning up
- a whisper, when a secret is told
- something that has happened, told in an ordinary talk. That is also how
  people talk about a producer move. The answer to the move itself is in the
  Producer panel's line, where no bubble can take it away.

Producer answers get six visible seconds each, in order. Opening Producer
pauses the line. A quick look at Last leaves the remaining time intact.
An answer shown in full under Last for six seconds need not come up again.
Cancel withdraws that request's waiting lines, even ones still in the queue.
Its refund is acknowledged under Last. Other requests keep their turns.
A set change, a load or the episode wrap clears the strip and its queue.
Returning to a set still shows its three newest notes under Last.

Small talk by the same person in that time is left out, unless it can still
come up within the half second between two lines of a talk. Another line that
matters waits for the first, and the lines of one talk keep their order. If
more than two would be waiting for one person, the one that has waited longest
goes. With four bubbles up, small talk makes way. All of this is about what is
shown: the simulation has said the line either way. `Game/UI/BubbleTurns.cs`
has the rule.

## Dialogue

`Assets/Aphae/Resources/Data/dialogue.json` is generated from the Godot
conversation script. After editing the pools there, run
`python3 unity/Tools/extract_dialogue.py`.

## Not ported yet

Two of the producer tools (nudge and interview), seasons, the LLM backends, life summaries and reflections, goals, events and the rest of
the Godot roadmap systems; agent-to-agent avoidance while walking
(nobody settles on anyone, see `Core/PersonalSpace.cs`); a real AudioMixer
(sound runs through a simple gain layer); Unity Cloud services.

## Set gallery

During a run, press **G** to visit Studio, Velvet, Arcade, Pool, Story room
and then go back to the game. **Tab** alternates Night and Paper in
the gallery. **Escape** goes straight back. The same
simulation, controls and look resume. The gallery suspends the
office hierarchy. G on the title starts the run. Press G again to visit
Studio. Entering cancels active furniture drags and finishes menu fades.
The gallery has static poses and no navigation, collisions or seat logic.

SetGallery loads one room at a time from Resources/Gallery using glTFast.
Office.glb is the Story room study. The test office still uses OfficeView.
The six editable sources in `Tools/design-tests` come from 340a6a9.
The gallery exporter replaces each Arcade cabinet sprite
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
These groups are independent of VisualLibrary and agent IDs. Press Play
and all five personalities start in the Studio. The test office still starts
Alice, Bob and Clara. The Studio walk mask, seats, use points and camera
are `Resources/Data/sets/studio.json`. Velvet, the piano bar, is
`velvet.json` next to it, the Arcade is `arcade.json`, the Pool is
`pool.json` and the Story room is `story_room.json`. The confession booth is a
station in that file: someone sits in the red chair, facing the room, and
confesses. O, or the set button, goes Studio, Velvet, Arcade, Pool, Story room,
Office and round again: every playable set that has
data, by its `order`, then the test office. Each set keeps the look last picked
for it in its own setting. The gallery and the test office have separate controls.

**Noir** gives the room a low side light, deep ink outlines, silver faces and
spots of red. **Pixel** uses three bands of light and a reduced palette.
It renders the world at the nearest whole-number scale to 225 lines, then
enlarges it with point sampling. The HUD stays at window resolution.

In **Settings**, **Compare** moves the four choices to the bottom of the
screen and leaves the room paused. Use the buttons, number keys or Tab.
**Keep** saves that look for the room. **Cancel** or Escape puts the old
one back. Both return to Settings. See the [five rooms and cast close-ups](docs/screenshots/looks/README.md).

In Velvet free play, choose **Ask for duet** beside the set button. A soloist
can invite a guest. If nobody is singing, the most outgoing free performer
takes the lead. The nearest free guest can decline from fatigue, shyness,
distrust or rivalry. The request waits up to an hour of game time for two
available performers. Nobody is called out of a conversation or the booth.
After eight minutes of harmony, listeners clap or heckle. After fourteen,
both singers gain company, the guest gains stage presence and the lead
continues the solo. A save keeps the invitation, singers and audience.
See the [Velvet props](Tools/velvet-props/README.md) and
[matched game frames](docs/screenshots/velvet-duet/README.md).

In the Arcade people play the cabinets, dance, and play air hockey, which takes
two. `Core/RoomActivities.cs` runs that, and only for a set with those stations.
Someone at the table waits for an opponent for 15 game minutes and asks whoever
is idle; if nobody comes they say so, leave, and do not try again for 90. The
winner and the loser both remember the last match with each other, unless their
memory is full and nothing in it is fainter than the score; a score never pushes
out a memory that came out of a secret. Two people
danced together when their dances overlapped by five minutes. A shy person does
not set off for the floor while more than one other is near it.

At each cabinet one hand steers and the other taps a button.
At the table both players track the puck and return it with their paddles.
The puck waits at centre until both places are occupied. On the lit tiles
Peel takes quick steps, Dot shuffles and Boo floats. These movements read
the interaction timers, so pausing, switching sets and loading a save keep
the same beat. The sim still decides who wins. Only the playable room lowers
the controls and table to fit the cast. See the [game frames](docs/screenshots/arcade-acting/README.md).

At the Pool people float in the two swim rings, dip their feet from the edge,
lie on the loungers, drink at the little table or the bar and confess in the
changing cabin. `Core/RoomActivities.Pool.cs` runs that. Two in the rings chat,
and now and then one splashes the other: funny from a friend, annoying from a
rival, and more likely from somebody who is cross with them. The way into the
water is the ladder, one person at a time. Mona never goes in, whatever the
producer asks. Nobody can stay in the water with nothing to do there, and no
head goes under.

In the Story room the five make up the show. `Core/RoomActivities.StoryRoom.cs`
runs that. At the round table one pitches and the others answer one at a time:
a friend builds on it, a rival or somebody who is cross shoots it down, and both
remember it. Somebody nobody comes to waits 15 game minutes, says so and leaves.
Each of the five goes through all their pitches, in an order from the seed,
before one comes back. On the wall they pin cards, put them back and move each
other's, which the owner may notice and a rival may mind until the card is back.
`Core/CardWall.cs` has the cards, at most two each in twelve places, and
`Game/Sets/CardWallView.cs` only draws them. At a desk they write alone, or get
stuck and go once to the wall or the table for help.
`VelvetCharacter.Story.cs` follows the speaker, answer, writing state and
card placement events. A telescoping picker carries the sheet to the new
slot. The confession booth, picker and latte come from
[StoryProps.blend](Tools/story-props/README.md). See the
[cast and camera comparisons](docs/screenshots/story-acting/README.md).

A set that names a `place` in its data is not an office, so no reason there
mentions work, unless the place is marked `work` in `places.json`, as the Story
room is. `OffDutyReasons` in `Core/Reasons.cs`
puts those reasons another way and changes nothing else.

A set's data can also use these:

- `hiddenPreviewGroups`: parts of the model to leave out, by name. Velvet
  hides the five posed figures, so the people who live there can use the room.
- `movedGroups`: parts of the model to shift, by name, in the same units
  as the props. The Arcade moves its air hockey table half a unit, so the
  widest character fits between the table and the low wall. An optional
  `scale` resizes a group about its local origin. The Pool parasol stands
  at the foot of the left lounger, inside the same blocked area. It leaves
  just its shadow whenever the camera puts it over the cast or a name.
- `props` adds scenery in station coordinates. A `Box`, `Cylinder` or
  `Sphere` uses its centre as the origin and borrows the material of a
  named room part, so it follows the room's Night and Paper materials.
  For a model, set `model` to a path relative to Resources without the
  extension, such as `Props/PhotoBooth`. Place the model's floor origin at
  `x`, `y`, `z` and author it in the room's orientation. The stage applies
  `roomRotationY` and mirrors position X for rooms turned 180 degrees.
  Arcade's booth faces Blender −Y and sits at (8.25, 0, 3.6) in set data.
  Models keep their own materials under both Night and Paper lighting.
  Changing to a `paperVisualAsset` only swaps the room's materials.
- `seatOffsetX` and `seatOffsetZ` move a station's visible seat in set units.
  Velvet's alcove uses them to clear Boo's gestures while retaining the
  original walk target, private area and saved positions.
- `blockedRows`: the floor as rows of `#` and `.`, for rooms that rectangles
  describe badly. X runs opposite to the picture when the room is turned 180.
- `personalSpace`: how much more room people keep than in the office. The
  office distances suit people 16 pixels to a unit; Velvet's are 23.2, and the
  widest two side by side need 1.26 times as much.
- `seatsPassedOver`: people take the nearest free seat, so in a long room one
  seat is used all day. With 2, the last two of a kind are passed over for the
  nearest other that is free. 0, the default, changes nothing.
- `order`: where the set comes when O goes round. Lower comes first.
- `matchPairs`: two stations that are the two ends of one game for two.
- `boothRestMinutes`: how long someone leaves the booth alone after a
  confession. 0, the default, keeps the usual six hours.
- `floorZones`: how high the floor is. Velvet's round stage is one zone per row.
- `pose` on a station: `Type`, `Sit`, `Sip`, `Perch` (a high stool), `Play`
  (at the piano), `Sing`, `Cabinet`, `Hockey` or `Dance`. For the seated ones
  the use point is the hips, for the others the feet.
- `place`: the kind of place this is, from `Resources/Data/places.json`. That
  file marks the lines and secrets that only make sense in an office, and
  gives a place lines and secrets of its own, shared and per person. A set
  with no `place` says everything, as the Studio does. `left_out` on a place
  lists shared lines only that place leaves out.
- `way` on a station: the points and heights from the floor to a place that is
  not on it, such as a swim ring. The floor's own paths never cross one.
- `wayThrough` on a station: what its way goes through. One person at a time
  moves on ways that share a name, and whoever comes out goes first.
- `notFor` on a station: ids of people who never use it. The producer can't send
  them there either.
- `walkways`: parts of the floor where nobody stops to stand while there is
  room anywhere else.
- `walkRoundPeople`: true makes paths go round whoever is standing still.

### Rebuild and verify gallery models

Run from the repository root with Blender 5.3.1. The exporter reads the
six original scenes, converts lettering to meshes, and applies the Arcade
and Velvet edits in memory. It writes only to the supplied directory.
Use a fresh directory to compare with the committed files.

```sh
out=$(mktemp -d)
blender -b --python-exit-code 1 -P unity/Tools/design-tests/export_gallery.py -- "$out" &&
for name in Studio Velvet VelvetPaper Arcade Pool Office; do
    cmp "$out/$name.glb" "unity/Assets/Resources/Gallery/$name.glb" || exit 1
done
```

All six comparisons were byte-identical with Blender 5.3.1 and glTF
exporter 5.3.43. Other exporter versions can change the serialized bytes.
Each cabinet has nine waveform bars. The mesh data can retain the original
Pixel names. The exported objects are named Sound wave.

### Test the gallery

In Unity Test Runner, run PlayMode > GalleryTests with audio enabled.
For a batch run from the repository root, set `UNITY` to the Unity
6000.3.29f1 editor executable and close this project's editor first.

```sh
"$UNITY" -batchmode -projectPath "$PWD/unity" -runTests -testPlatform PlayMode -testResults "$PWD/gallery-results.xml"
```

## Characters that act

The five original Velvet performers now inhabit Studio and playable Velvet via
VisualLibrary: Pip (clara), Mona (dave), Dot (bob), Peel (emma), and Boo (alice).
The test office keeps its original three agents. Their rigid parts animate independently, with five moods and synthesized speech
blips controlled by the Effects slider. Original simulation names remain stable
for relationship and memory compatibility. See [sources, proof frames, and
limitations](docs/velvet-acting/README.md).
