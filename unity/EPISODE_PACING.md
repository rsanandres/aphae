# How a hundred episodes end

Measured 2026-12-15, for comparing after tuning. Every seed is played with
each of the three choices: 300 episodes a table, in the Studio. Run it again
with

```
dotnet test unity/CoreTests/Aphae.Tests --filter "FullyQualifiedName~EpisodePacing" --logger "console;verbosity=detailed"
```

How the four endings are told apart is in the README and is not for tuning.
The chances are in `Assets/Aphae/Resources/Data/episode.json`.

The tables on seeds 1 to 1100 are from before the secret could go round by
itself, and were not measured again. How it ends with that in is under
[How the secret goes round](#how-the-secret-goes-round).

## Endings

Seeds 1 to 100:

| Ending | All | Air | Bury | Warn |
|---|---|---|---|---|
| Out, and people stood by them | 26% | 52% | 15% | 12% |
| Out, and on their own | 16% | 48% | 0% | 0% |
| Still in, and nobody fell out | 35% | 0% | 46% | 59% |
| Still in, but someone did | 23% | 0% | 39% | 29% |

All three choices together, other seeds:

| Seeds | Stood by | On their own | Nobody fell out | Fell out |
|---|---|---|---|---|
| 101 to 200 | 32% | 15% | 35% | 18% |
| 1001 to 1100 | 29% | 17% | 33% | 22% |

Being left alone only came from airing it then. Now it can follow Bury and
Warn too, once the secret gets out.

With both of the producer's moves used: any move, on anyone, at any two times
between the tape and the choice.

| Seeds | Stood by | On their own | Nobody fell out | Fell out |
|---|---|---|---|---|
| 1 to 100 | 32% | 14% | 33% | 21% |
| 101 to 200 | 28% | 16% | 32% | 24% |
| 1001 to 1100 | 32% | 12% | 31% | 25% |

## Whose tape it is

| Seeds | Alice | Bob | Clara | Dave | Emma |
|---|---|---|---|---|---|
| 1 to 100 | 14 | 23 | 19 | 17 | 27 |
| 101 to 200 | 18 | 25 | 20 | 12 | 25 |
| 1001 to 1100 | 13 | 21 | 23 | 17 | 26 |

Before the cast was shuffled, Emma had it in about 40 of 100 and Bob in 8.

## The day up to the choice

- The first secret is admitted at 08:55 in the middle seed, from 08:28 to
  10:45.
- Someone had to be sent in 1, 1 and 0 of 100 seeds.
- The tape was still in at 15:00 in 100, 99 and 100 of 100 seeds. There
  was another one to use in the one where it was not, so nobody was sent a
  second time and no choice was about a secret everyone knew. Tests set those
  two up.
- At the choice nobody else knew in 50 of 100, one person did in 44, and
  two in 6.
- A warned owner tells people in 38% of seeds, blames someone in 31% and goes
  quiet in 31%.
- Every episode is 14.00 minutes long at 1x, and the cards come on top.
  No seed got stuck.

## How quiet it gets

`Chats` plays every seed twice, without `pace` and with it. The longest time
nobody says anything, in seconds at 1x (a second is a game minute), seeds 1
to 100, no moves. The first number is the middle seed, the second is the one
only one seed in ten is longer than.

| From | Without | With, Air | With, Bury | With, Warn |
|---|---|---|---|---|
| 08:00 to 11:00 | 20, 36 | 20, 36 | 20, 36 | 20, 36 |
| 11:00 to 15:00 | 144, 206 | 38, 58 | 38, 58 | 38, 58 |
| 15:00 to 19:00 | 66 to 85, 91 to 150 | 27, 42 | 31, 43 | 33, 50 |
| 19:00 to 22:00 | 72 to 81, 100 to 138 | 34, 50 | 32, 47 | 30, 50 |

With moves, and with the other two hundred seeds, the middle seed stays at 40
or less everywhere.

- Talks a day: 25 instead of 13. Lines said before on the same day: 27%
  instead of 36%.
- The middle seed's lowest need of the day is no lower for anyone, and the
  worst seed's is at most a point lower. People eat and rest sooner too.
- The morning is left alone because it has enough talk in it, and because
  going to the booth is settled there. With the same pace from 08:00, Bob had
  the tape in 46 of 100.
- `strollMinutes` is there because people paced. When what they need is taken
  they take a stroll, and with a decision every minute they took another and
  another. Strolls per person per hour from 11:00 to 15:00, seeds 1 to 100:

| | Strolls | Longest row of them | Longest anyone stands still |
|---|---|---|---|
| main | 0.38 | 5 | 118 min |
| Without `strollMinutes` | 2.39 | 26 | 17 min |
| As it is | 1.09 | 6 | 20 min |

## How the secret goes round

The numbers under `spread` in `episode.json` were set on seeds 4001 to 4300.
The marks below were fixed before that. `Spreading` has had two final sets,
each run once with the code and data frozen:

- First, seeds 5001 to 5300, at 0230465.
- Second, seeds 9001 to 9300, at db506b7.

There is a second one because the reviews of the pull request led to code
changes after the first. The numbers under `spread` are the same in both.
Every mark was met both times. "Moves" is both of the producer's moves, used
before 15:00.

| What | Mark | First, no moves | First, moves | Second, no moves | Second, moves |
|---|---|---|---|---|---|
| Passed on before 15:00 | 8 to 18% | 15.7% | 15.3% | 14.0% | 15.3% |
| Out by 15:00 | at most 3% | 0.3% | 1.0% | 1.7% | 1.7% |
| Out by 22:00, Bury | 35 to 55% | 44.0% | 47.0% | 51.0% | 48.7% |
| Out by 22:00, Warn | 20 to 40% | 28.0% | 30.0% | 31.3% | 29.7% |
| Bury over Warn | at least 10 points | 16.0 | 17.0 | 19.7 | 19.0 |
| When someone passed it on after Bury, the owner knows who by 22:00 | at least half | 75.7% | 67.9% | 78.2% | 71.3% |
| The same after Warn | at least half | 66.2% | 72.5% | 67.6% | 69.2% |
| Longest silence in the middle seed, worst part of the day | under 45 seconds | 36 | 34 | 37 | 37 |
| Anyone's lowest need of the day in the middle seed, most under main | at most 2 points | 0.3 | 0.4 | 0.6 | 0.4 |

Nobody got stuck, and free play is as on main.

How it ended, where every ending had to be at least 10% of all three choices
together:

| | Stood by | On their own | Nobody fell out | Fell out |
|---|---|---|---|---|
| First, Air | 47.7% | 52.3% | 0% | 0% |
| First, Bury | 28.3% | 15.7% | 19.3% | 36.7% |
| First, Warn | 23.3% | 4.7% | 47.3% | 24.7% |
| First, all, no moves | 33.1% | 24.2% | 22.2% | 20.4% |
| First, all, moves | 37.9% | 21.1% | 22.1% | 18.9% |
| Second, Air | 48.7% | 51.3% | 0% | 0% |
| Second, Bury | 37.0% | 14.0% | 19.7% | 29.3% |
| Second, Warn | 29.0% | 2.3% | 48.3% | 20.3% |
| Second, all, no moves | 38.2% | 22.6% | 22.7% | 16.6% |
| Second, all, moves | 39.7% | 19.8% | 22.2% | 18.3% |

Whose tape it was, where each had to be 12 to 30%. Main is at 27a06ab, on the
same seeds:

| | Alice | Bob | Clara | Dave | Emma |
|---|---|---|---|---|---|
| First, no moves | 13.7% | 28.7% | 18.3% | 14.7% | 24.7% |
| First, moves | 13.7% | 28.3% | 19.0% | 14.7% | 24.3% |
| First, main, with and without moves | 13.7% | 28.7% | 18.3% | 14.7% | 24.7% |
| Second, no moves | 22.0% | 25.7% | 18.7% | 13.3% | 20.3% |
| Second, moves | 21.7% | 25.3% | 18.0% | 13.7% | 21.3% |
| Second, main, no moves | 22.3% | 25.0% | 18.3% | 13.3% | 21.0% |
| Second, main, moves | 21.7% | 25.0% | 18.0% | 13.7% | 21.7% |

A move can change whose tape it is when it gets the first tape out before
15:00, because then another one is used. On main that was 3 of the 300 second
seeds.

A rumour about the owner, told to someone who knows, gets the secret passed on
more often. `DoesARumourMakeThemTalk` was run once, at 0230465, on seeds 6001
to 7000, all buried. Someone knew early enough in 477 of them. There it was passed on in
57.4% with the rumour and 53.2% without, 4.2 points more (95% from 0.4 to 8.0).
So the effect is small.

## What the moves do

`DoTheMovesMatter`, from before the secret could go round, 300 episodes a row:
the same seed and choice with something done between the tape and the choice,
against nothing done.

| Done | Another ending | Someone stands elsewhere | The wrap says a move decided something | The choice card speaks of one |
|---|---|---|---|---|
| One extra random draw | 61 | 149 | 0 | 0 of 100 |
| Two moves, any | 70 | 160 | 58 | 45 of 100 |
| Two moves, on the owner | 74 | 175 | 105 | 78 of 100 |
| Two rumours about the owner | 63 | 151 | 114 | 90 of 100 |
| The owner put off a friend | 47 | 132 | 67 | 54 of 100 |

Any small thing sends the rest of a day with this much talk in it another way,
so the first two columns say little about the moves. The third does: there the
same roll is made again without the memory, and nothing else is changed. It is
lowest for Warn, 2 to 8 of 100, so the Warn card never speaks of a move.

### Which way they push

`DoRumoursMakeItHarsher`, Air and Bury, 1000 episodes a row. A harsh ending is
"on their own" or "still in, but someone did". The pass mark was set before the
first run: at least 5 points more than nothing, with the 95% interval above 0
against both nothing and the extra draw.

With the secret going round, at 0230465, run once on seeds 7001 to 7500:

| Done | Harsh endings | Air | Bury |
|---|---|---|---|
| Nothing | 49.1% | 52.4% | 45.8% |
| One extra random draw | 48.6% | 54.2% | 43.0% |
| Two rumours about the owner | 55.0% | 63.0% | 47.0% |
| A star for the owner | 37.4% | 38.2% | 36.6% |

How much more the rumours give, with the 95% interval. It is drawn over seeds,
with Air and Bury of one seed kept together. The two versions before this one
were both run on seeds 3001 to 3500:

| Against | Before `strollMinutes` | At 81afa57 | At 0230465 |
|---|---|---|---|
| Nothing | 6.8 points (3.8 to 9.7) | 5.1 points (2.0 to 8.3) | 5.9 points (2.7 to 9.2) |
| One extra random draw | 5.1 points (1.7 to 8.5) | 6.5 points (2.8 to 10.1) | 6.4 points (2.7 to 10.1) |

- It passes. Rumours about the owner make the evening harsher on average, and
  no more than that.
- Most of it is in Air: 10.6 points against nothing there, and 1.2 in Bury.
- The star was only counted for information. It was not part of the pass
  mark.

## Booth calls in the five rooms

Measured with the shared witness log. To repeat the check from the repository root, run

```
dotnet test unity/CoreTests/Aphae.Tests -c Release --filter "FullyQualifiedName=Aphae.Tests.EpisodeVenueTests.VenueSoak" --logger "console;verbosity=detailed"
```

Seeds 1 through 50 in each room, with a duet request at the start in Velvet.
Each day uses one choice, cycling through Bury, Warn and Air. "Called" counts
episodes where the tape came from someone the show sent to the booth. "Latest" is the latest
time a tape used for the choice was made. A call can wait for a conversation,
an occupied booth or a station to finish.

| Room | First call | Called (episodes out of 50) | Latest | 15:00 choice | Ending and graded cut | Matched after load | Stuck | Desks with stills |
|---|---|---:|---|---:|---:|---:|---:|---:|
| Studio | 10:30 | 1 | 10:45 | 50 | 50 | 50 | 0 | 0 |
| Velvet | 10:15 | 2 | 10:31 | 50 | 50 | 50 | 0 | 50 |
| Arcade | 10:10 | 3 | 10:57 | 50 | 50 | 50 | 0 | 50 |
| Pool | 10:00 | 6 | 10:29 | 50 | 50 | 50 | 0 | 50 |
| Story room | 10:20 | 2 | 10:36 | 50 | 50 | 50 | 0 | 50 |

The check takes the first three moments on offer, gets both grades and
compares the episode state with a second run loaded at the choice. Each
step also checks for a walk without movement for 15 game minutes, or a walk
lasting 15 game minutes overall (30 for the Pool and Story room, as in their
set tests). The counts and tape times above matched in .NET 10 and Unity
6000.3.29f1 EditMode. Save parity compares each run with its reload in
the same runtime. The longest walk was at the Pool in both runs, 15.52
minutes in .NET and 14.82 in Unity. Separate tests hold everyone idle to
check the call time, interrupt an occupied booth before a second call,
and check a saved star at the desk and after the cast watches the cut.
