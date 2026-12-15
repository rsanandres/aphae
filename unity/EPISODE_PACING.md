# How a hundred episodes end

Measured 2026-12-15, for comparing after tuning. Every seed is played with
each of the three choices: 300 episodes a table, in the Studio. Run it again
with

```
dotnet test unity/CoreTests/Aphae.Tests --filter "FullyQualifiedName~EpisodePacing" --logger "console;verbosity=detailed"
```

How the four endings are told apart is in the README and is not for tuning.
The chances are in `Assets/Aphae/Resources/Data/episode.json`.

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

Being left alone only comes from airing it.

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
These marks were fixed before that, and are checked once on seeds 5001 to
5300, with `Spreading`. They hold with and without the producer's moves.

| What | Mark |
|---|---|
| Passed on before 15:00 | 8 to 18% |
| Out by 15:00 | at most 3% |
| Out by 22:00, Bury | 35 to 55% |
| Out by 22:00, Warn | 20 to 40% |
| Bury over Warn | at least 10 points |
| When someone passed it on after Bury or Warn, the owner knows who by 22:00 | at least half |
| Every ending, all three choices together | at least 10% |
| Whose tape it is | 12 to 30% each |
| Longest silence in the middle seed, every part of the day | under 45 seconds |
| Anyone's lowest need of the day in the middle seed | at most 2 points under main |
| Nobody stuck, and free play as on main | |

## What the moves do

`DoTheMovesMatter`, 300 episodes a row: the same seed and choice with
something done between the tape and the choice, against nothing done.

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

`DoRumoursMakeItHarsher`, on seeds 3001 to 3500, Air and Bury, 1000 episodes a
row. A harsh ending is "on their own" or "still in, but someone did". The pass
mark was set before the first run: at least 5 points more than nothing, with
the 95% interval above 0 against both nothing and the extra draw. It was run
once on each of two versions, with the same seeds.

Before `strollMinutes`, the Warn wording, the fix to the late question and the
result line of #31:

| Done | Harsh endings | Air | Bury |
|---|---|---|---|
| Nothing | 46.5% | 51.2% | 41.8% |
| One extra random draw | 48.2% | 54.4% | 42.0% |
| Two rumours about the owner | 53.3% | 63.8% | 42.8% |
| A star for the owner | 35.4% | 35.4% | 35.4% |

With all of those, at 81afa57:

| Done | Harsh endings | Air | Bury |
|---|---|---|---|
| Nothing | 47.5% | 55.0% | 40.0% |
| One extra random draw | 46.1% | 55.0% | 37.2% |
| Two rumours about the owner | 52.6% | 65.0% | 40.2% |
| A star for the owner | 34.8% | 36.8% | 32.8% |

How much more the rumours give, with the 95% interval. It is drawn over seeds,
with Air and Bury of one seed kept together:

| Against | Before | At 81afa57 |
|---|---|---|
| Nothing | 6.8 points (3.8 to 9.7) | 5.1 points (2.0 to 8.3) |
| One extra random draw | 5.1 points (1.7 to 8.5) | 6.5 points (2.8 to 10.1) |

- It passes both times, the second time only just. So rumours about the owner
  make the evening harsher on average, and no more than that.
- The effect is in Air. In Bury there is next to none.
- The star was only counted for information. It was not part of the pass
  mark.
