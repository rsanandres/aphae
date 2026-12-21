# Episode locations

Both sets of pictures use the Office scene in PlayMode, seed 3, at
1024×768 and 1280×720. The baseline shows the original title, opening
and Studio desk before the location controls were added. The matching
Studio pictures use the same opening skip and Warn choice.

To take the current pictures, set `APHAE_VENUE_SHOTS` to an output
folder and run `EpisodeVenuePlayTests` with `--seed=3`. The test clicks the
photos and Play, takes the opening, skips introductions and advances to
the choice. It picks Warn, advances to wrap and opens the desk. In
Velvet it first asks for a duet, frames the stage and presses J after
the chorus. The singers and the time on the starred moment come from
that performance. A different seed may produce a refusal.

The recovery pictures show the title with a partially readable backup.
Run `SavePlayTests.TheTitleFitsWhenOnlyTheStudioSurvivesInTheBackup`
with `APHAE_SAVE_SHOTS` set to an output folder to repeat that check.

The five photos used by the game come from the Locations test, which
stops the clock at 08:00 and hides the HUD. Each uses the centre 1024×576
of the 1024×768 picture scaled to 512×288. The station illustrations on
the desk come from [StationStills.svg](../../../Tools/StationStills.svg).
The atlas has two rows of five 160×120 frames in reading order.

| Row | 1 | 2 | 3 | 4 | 5 |
|---|---|---|---|---|---|
| Top | Piano | Duet | Hockey | Cabinet | Dance |
| Bottom | Float | Splash | Pin | Build | Veto |
