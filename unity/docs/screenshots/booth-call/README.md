# Call someone to the booth

Open **Producer → Booth**, pick a cast member and choose a question.
The call takes one move when they set off. A busy person, occupied booth,
blocked approach or insufficient time before the episode needs the booth
leaves the move available. An interrupted interview stays spent.

* **Ask** about praise, a complaint or a planted rumour you heard with them.
* **Press** with a recorded exchange they took part in. Older and Newer
  browse eligible moments from this place. The selected quote stays put if
  another exchange arrives.
* **Bluff** without evidence. The cast member loses up to 12 trust when they
  react, even if they answer. A refusal leaves a producer memory.

The normal booth camera preference applies. These interviews never become the
episode's tape. The wrap reports the outcome and keeps the words in the booth.
Only the saved witness log supplies quotes. A private whisper stays off the
cards even after disclosure. Naming a third person does not make them a witness.

## Paired results

`BoothInterviewTests.SameSeedsSameExchangeDifferentQuestion` runs seeds 1–320
with the same Studio cast, trust, recorded grumble and producer random stream
for each question. Each run takes the actor through the booth timers.

| Question | Answered | Dodged | Refused |
| --- | ---: | ---: | ---: |
| Press | 248 | 35 | 37 |
| Ask | 165 | 79 | 76 |
| Bluff | 44 | 121 | 155 |

Evidence changed 204 non-answers into answers. No seed went the other way.
These are interview replies, separate from secret admissions.

## Studio comparison

The macOS player uses seed 17, with Pip at 100 producer trust and one
successful rumour about Boo. The camera and sim pause for each shot.
The original panel has Rumour selected and Pip enters for a normal visit.
The Blender [source and export notes](../../../Tools/booth/README.md)
describe the table, cards, film viewer and three poses.

| Size | Producer before | Booth before |
| --- | --- | --- |
| 1024 × 768 | ![Original panel](before/panel-1024x768.png) | ![Original close-up](before/booth-1024x768.png) |
| 1280 × 720 | ![Original panel](before/panel-1280x720.png) | ![Original close-up](before/booth-1280x720.png) |
