# Three days with the same cast

## Try the route in these frames

1. Start with `--seed=3`, pick Studio and play the episode. X skips the introductions. Choose Warn if the tape comes up. Use J on a moment to try the daily star, or leave the desk unchanged to match these frames.
2. At wrap, press Enter, choose the first three moments and press Enter again. Try C to recut. N commits the edit. The person you close on answers it in the morning.
3. Press Enter for the board, then 2 for Velvet. Return to the title partway through the day and choose Continue. Finish the second cut, press N, then Enter and 4 for Pool.
4. After the third cut press N for the verdict. Enter shows the nine moments. B goes back. K leaves for free play.

## Matched frames

The **before** frames are from `dc021ed`, with only a Play Mode capture test added. The **after** frames include #68. Both runs use the Office scene in Unity 6000.3.29f1, the same camera, seed 3, Studio, Warn and the first three offered moments. The room is paused at 08:00. The earlier build had only K on the grades to see the morning in free play. N in the new build takes the same cut into Last time. The new board and verdict have no earlier counterparts.

To capture the current run, set `APHAE_WEEK_SHOTS` to an empty absolute folder and run Unity Play Mode with `-testFilter WeekPlayTests --seed=3`. The test drives the controls, steps the simulation between decisions and uses the game's render path at both sizes. No test controls the reaction, grades or verdict.

### 1024x768

| Scene | Before | After |
| --- | --- | --- |
| Call sheet | ![Earlier Call sheet](before/title-1024x768.png) | ![New Call sheet](after/title-1024x768.png) |
| Opening | ![Earlier Opening](before/opening-1024x768.png) | ![New Opening](after/opening-1024x768.png) |
| Night | ![Earlier Night](before/night-room-1024x768.png) | ![New Night](after/night-room-1024x768.png) |
| Noir | ![Earlier Noir](before/noir-room-1024x768.png) | ![New Noir](after/noir-room-1024x768.png) |
| Desk | ![Earlier Desk](before/desk-1024x768.png) | ![New Desk](after/desk-1024x768.png) |
| Grades | ![Earlier Grades](before/grades-1024x768.png) | ![New Grades](after/grades-1024x768.png) |
| Day 2 morning | ![Earlier Day 2 morning](before/morning-2-1024x768.png) | ![New Day 2 morning](after/morning-2-1024x768.png) |

### 1280x720

| Scene | Before | After |
| --- | --- | --- |
| Call sheet | ![Earlier Call sheet](before/title-1280x720.png) | ![New Call sheet](after/title-1280x720.png) |
| Opening | ![Earlier Opening](before/opening-1280x720.png) | ![New Opening](after/opening-1280x720.png) |
| Night | ![Earlier Night](before/night-room-1280x720.png) | ![New Night](after/night-room-1280x720.png) |
| Noir | ![Earlier Noir](before/noir-room-1280x720.png) | ![New Noir](after/noir-room-1280x720.png) |
| Desk | ![Earlier Desk](before/desk-1280x720.png) | ![New Desk](after/desk-1280x720.png) |
| Grades | ![Earlier Grades](before/grades-1280x720.png) | ![New Grades](after/grades-1280x720.png) |
| Day 2 morning | ![Earlier Day 2 morning](before/morning-2-1280x720.png) | ![New Day 2 morning](after/morning-2-1280x720.png) |

### The rest of the run

| Screen | 1024 × 768 | 1280 × 720 |
| --- | --- | --- |
| Choose day 2 | ![Choose day 2 4:3](after/week-1-1024x768.png) | ![Choose day 2 16:9](after/week-1-1280x720.png) |
| Day 3 reply | ![Day 3 reply 4:3](after/morning-3-1024x768.png) | ![Day 3 reply 16:9](after/morning-3-1280x720.png) |
| Choose day 3 | ![Choose day 3 4:3](after/week-2-1024x768.png) | ![Choose day 3 16:9](after/week-2-1280x720.png) |
| Verdict | ![Verdict 4:3](after/verdict-1024x768.png) | ![Verdict 16:9](after/verdict-1280x720.png) |
| All nine moments | ![All nine moments 4:3](after/week-3-1024x768.png) | ![All nine moments 16:9](after/week-3-1280x720.png) |

## The three-day soak

Run `dotnet test unity/CoreTests/Aphae.Tests -c Release --filter Name=ThreeDaySoak --logger "console;verbosity=detailed"` from the repository root. Each day previews, recuts and broadcasts. The tape choice rotates by seed and day. The test checks which witness ids actually aired, the grades, the closing speaker and the privacy of every whisper. It reports cumulative completions, stalls and tape choices after each seed.

| Seeds | Day 1 | Day 2 | Day 3 | Completed | Stuck |
| --- | --- | --- | --- | ---: | ---: |
| 1, 6, 11, 16 | Studio | Velvet | Arcade | 4 | 0 |
| 2, 7, 12, 17 | Velvet | Arcade | Pool | 4 | 0 |
| 3, 8, 13, 18 | Arcade | Pool | Story room | 4 | 0 |
| 4, 9, 14, 19 | Pool | Story room | Studio | 4 | 0 |
| 5, 10, 15, 20 | Story room | Studio | Velvet | 4 | 0 |

All 20 runs reached the verdict. Of 60 days, 55 had a tape decision. The other five continued to the edit desk without one.

`DayTwoContinueAndUninterruptedReachTheSameVerdict` plays seed 3 in Studio, Velvet and Pool. It saves with a live day 2 star, finishes both copies with the same choices and compares the complete day 3 state. `RefusalSurvivesTheMoveAndContinueWithoutAnotherChargeOrPrivateEvidence` follows a refused booth bluff through a venue change and two loads.

## Player saves

### Where the old save came from

`pre-week-dc021ed.save` is the unmodified `game.save` from the first run of a clean macOS Universal player at `dc021ed749aec75ad621f5374780af974c32e58a`. Unity 6000.3.29f1 built it with `Aphae.EditorTools.DesktopBuild.BuildMac`. Its bundle version was 0.4.0. The release tag `v0.4.0` itself points to `8094b91`, before autosave in `589d50d`. There is no save to import from that tag.

We ran the player with `--seed=3 --save-check <empty-folder>` at 1024×768. The first launch had no Continue button. The built-in check visited six places and quit during the Studio episode. We copied the file from `<empty-folder>/aphae-saves/` **before** the second launch, which clicked Continue at 1280×720 and confirmed an exact byte match. Neither run used the player's own saves.

- 42,997 bytes
- SHA-256 `3061c8d58741127df6f208c8df749750fb17fb8b052297947dff8c757a4df0d3`

The older `before-the-first.save` fixture is from the first Core save implementation in `9b9face`. Both go through `ASaveFromAnEarlierVersionStillGoesOn`. The Play Mode check `WeekContinuesFromThePreFeaturePlayer` also takes the player file through the title, a cut, the reply and the week board.

[First launch](player/title-without.png) · [Before quitting](player/before-quitting.png) · [Continue offered](player/title-with.png) · [Continued on the old build](player/continued.png)

### Continue in the new player

The integrated macOS player also reported version 0.4.0. We used three
different empty folders, copying each unmodified fixture into its own
`aphae-saves/game.save`. The command for each copy was

```sh
Aphae.app/Contents/MacOS/Aphae -screen-width 1280 -screen-height 720 -screen-fullscreen 0 --seed=3 --save-check "$folder" --check-legacy
```

The check clicked Continue and compared the loaded game before its first
step to the original file read and written with the current save map.
All three matched byte for byte after migration. No location reset. Without
`--check-legacy`, the two-launch check still compares the file directly.

| Fixture and origin | Input bytes | After migration | Places | Continued in the player |
| --- | ---: | ---: | ---: | --- |
| [pre-week-dc021ed.save](../../../Assets/Aphae/Tests/EditMode/SampleSaves/pre-week-dc021ed.save) · pre-feature player | 42,997 | 43,234 | 6 | [Studio, 10:55 to 11:23](player/pre-week-dc021ed.png) |
| [before-the-first.save](../../../Assets/Aphae/Tests/EditMode/SampleSaves/before-the-first.save) · Core in `9b9face` | 75,310 | 81,504 | 6 | [Studio, 18:30 to 18:58](player/before-the-first.png) |
| [quiet-desk.bytes](../../../Assets/Aphae/Tests/EditMode/SampleSaves/quiet-desk.bytes) · saved in `4dee837` before witness fields, checked in with #64 | 12,481 | 13,219 | 1 | [Studio desk waiting for picks at 22:00](player/quiet-desk.png) |
