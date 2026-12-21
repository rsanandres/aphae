# Place sound

In Settings, Music keeps its existing job of setting the level of the room.
Ambience switches that loop off and on without changing either slider.
Sound controls station sounds along with voices, the murmur and interface sounds.
The room and station sounds dip under speech. Pause still halves all of
the director's groups. The test office keeps its original synthesized room tone.

All twelve mono WAV files under `Assets/Aphae/Resources/Places` are original.
Run `python3 Tools/place_sound.py` from the Unity project with NumPy and SciPy
installed to synthesize them again. The generator uses noise, oscillators and
a simulated room impulse response. There are no sampled performances.

| Place | Continuous loop | Station cues |
| --- | --- | --- |
| Studio | studio.wav · 23 s · ventilation and passing traffic | keys.wav at a desk, cup.wav at the coffee bar |
| Velvet | velvet.wav · 31 s · bar air and distant piano | piano.wav at the piano, cup.wav at the bar |
| Arcade | arcade.wav · 19 s · fans and distant cabinets | credit.wav at a cabinet, puck.wav at air hockey, cup.wav at the snack bar |
| Pool | pool.wav · 21 s · moving water and bubbles | splash.wav at the edge, on a ring or during a splash, cup.wav at the bar |
| Story room | story_room.wav · 25 s · rain on the roof | card.wav when a card is pinned, keys.wav at a desk, cup.wav at the coffee bar |

The loop generator filters periodic noise, wraps decays into the beginning
and chooses a quiet join. One source fades down, changes clip and fades up.
Station sounds share a separate source with a minimum interval of 850 ms.
Only new activity events can trigger them. Rebuilding the room from a save
or returning to a station already in use does not replay them.

## Listen

[40-second in-game recording](place-sound.wav) · Studio at 0 s, Velvet at
11.5 s, Arcade at 18.3 s, Pool at 26.7 s and Story room at 33.6 s.
Listen for the Studio speaker at 8.4 s. The background recedes and comes
back as the speaker finishes.

This is the Mac player's AudioListener output, mono at 48 kHz. A temporary
capture script changed rooms and triggered the activity handlers, including
a card pin, and the character speech and bubble views. The recording uses
one constant gain increase of 17.54 dB for listening and fades at its two ends.
The game itself uses the quieter levels. Music was at 70% and Sound at 80%.

| Resolution | Before | Ambience on | Ambience muted |
| --- | --- | --- | --- |
| 1024 × 768 | [Before](before-1024x768.png) | [On](after-1024x768.png) | [Muted](muted-1024x768.png) |
| 1280 × 720 | [Before](before-1280x720.png) | [On](after-1280x720.png) | [Muted](muted-1280x720.png) |
