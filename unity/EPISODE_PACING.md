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
| Out, and people stood by them | 31% | 61% | 10% | 22% |
| Out, and on their own | 13% | 39% | 0% | 0% |
| Still in, and nobody fell out | 32% | 0% | 46% | 49% |
| Still in, but someone did | 24% | 0% | 44% | 29% |

All three choices together, other seeds:

| Seeds | Stood by | On their own | Nobody fell out | Fell out |
|---|---|---|---|---|
| 101 to 200 | 33% | 11% | 35% | 21% |
| 1001 to 1100 | 31% | 13% | 31% | 25% |

Being left alone only comes from airing it.

With both of the producer's moves used: any move, on anyone, at any two times
between the tape and the choice.

| Seeds | Stood by | On their own | Nobody fell out | Fell out |
|---|---|---|---|---|
| 1 to 100 | 31% | 12% | 31% | 26% |
| 101 to 200 | 34% | 11% | 30% | 26% |
| 1001 to 1100 | 36% | 11% | 25% | 27% |

## Whose tape it is

| Seeds | Alice | Bob | Clara | Dave | Emma |
|---|---|---|---|---|---|
| 1 to 100 | 12 | 29 | 19 | 19 | 21 |
| 101 to 200 | 17 | 24 | 18 | 21 | 20 |
| 1001 to 1100 | 18 | 25 | 19 | 11 | 27 |

Before the cast was shuffled, Emma had it in about 40 of 100 and Bob in 8.

## The day up to the choice

- The first secret is admitted at 08:59 in the middle seed, from 08:28 to
  10:45.
- Someone had to be sent in 3, 0 and 1 of 100 seeds.
- The tape had never got out by itself before 15:00 in these 300 seeds, so
  nobody was sent a second time and no choice was about a secret everyone
  knew. Tests set those two up.
- At the choice nobody else knew in 59 of 100, one person did in 37, and
  two in 5.
- A warned owner tells people in 40% of seeds, blames someone in 27% and goes
  quiet in 33%.
- Every episode is 14.00 minutes long at 1x, and the cards come on top.
  No seed got stuck.
