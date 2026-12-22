# Cutting the episode: what was measured

## Tonight's requests

Run from the repository root with .NET 10.

```sh
dotnet test unity/CoreTests/Aphae.Tests -c Release --filter FullyQualifiedName=Aphae.Tests.CutPacing.DeskChoices --logger "console;verbosity=detailed"
```

Studio, seeds 1 to 100, Warn, no moves. The random rows count all 31,866
legal orders equally. The guided rows count one cut per seed. On the old
desk, take the first secret (otherwise the first non-kind clip) and finish
on the first kind clip. Now take the first matching requested opener and
closer. In both runs prefer a middle with either speaker, then a different
tag from both ends, then desk order. No peeking at grades or recutting.

| Player | Version | Blankets A / B / C / D / F (%) | Keyholes A / B / C / D / F (%) |
|---|---|---|---|
| Random | 02296bd | 2.0 / 14.1 / 34.3 / 29.8 / 19.8 | 6.0 / 18.8 / 33.4 / 28.7 / 13.2 |
| Random | On air | 5.9 / 18.9 / 29.0 / 27.4 / 18.9 | 12.8 / 31.7 / 26.1 / 18.5 / 10.9 |
| Guided | 02296bd | 1 / 20 / 78 / 1 / 0 | 12 / 27 / 58 / 3 / 0 |
| Guided | On air | 24 / 54 / 22 / 0 / 0 | 30 / 46 / 24 / 0 / 0 |

For each seed, take the cut with the highest sum of both raw scores, breaking
ties by desk order. The most common winning tags were gossip / row / kind
on 18 days before and 19 now. Reordering the same three clips changed at
least one letter for 94.4% of trios before and 95.6% now.

The seed ranks the tags on offer. The Blankets ask for kind, laugh or show
at the end (+7). The Keyholes ask for row, gossip or secret first (+4).
The first clip exposing a still-private secret earns another 5 for the
Keyholes. A scoop carries a real trust cost even if someone else tells
the secret overnight. Scores settle once on Air. No new random draws.

`CutPacing.Measure` still runs the longer sweep over every choice, with and
without moves, on seeds 1 to 100 and 1001 to 1100. The table above uses the
smaller fixed comparison so both versions see identical footage.

## What a secret costs

A booth secret that nobody else knows gets out when the cast watches it. This
compares it with airing the tape at 15:00, over seeds 1 to 100. The feeling is
the average size, between every two people, of what comes of memories about
that secret.

| | After 10 minutes | After 7 hours | The owner's trust in the producer |
|---|---|---|---|
| Aired at 15:00 | 1.45 | 0.23 | -25 |
| Out through the cut | 0.43 | 0.11 | -8 |

## The night

After a cut, Keep watching runs the same simulation from 22:00 to 08:00 behind
a card, in the steps the day is made of. Over a hundred seeds on every set with
a booth, nobody ever stood about for more than 25 minutes without deciding
something, which is how long it takes to go round five people. In .NET a night
takes about 15 ms, and about 100 ms at the pool.

A secret the player is warned about can get out by itself before the morning.
Of those 500 nights, 458 had a secret on the desk that was still in at 22:00,
and on 35 of them one was out before 08:00: 8 in the Studio, 7 at Velvet, 7 in
the Arcade, 11 at the Pool and 2 in the Story room. With the first three
moments of the day as the cut, one of the secrets in it was out early on 20
nights of 414. Everyone knows it by the end of the morning all the same.
