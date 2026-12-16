# Cutting the episode: what was measured

From `CutPacing` in the Edit Mode tests, which is run by name. Every day is
played with each of the three choices at 15:00, and every possible cut of its
footage is graded: three moments out of those on offer, in every order.

The numbers in `Resources/Data/cut.json` were tuned on all four rows together.

| Days | Offered: lowest, middle, highest | The Blankets: A, B, C, D, F | The Keyholes: A, B, C, D, F |
|---|---|---|---|
| Seeds 1 to 100, no moves | 6, 8, 9 | 6.7, 18.2, 30.7, 27.4, 17.0% | 6.3, 20.8, 34.6, 26.2, 12.2% |
| Seeds 1 to 100, two moves | 6, 9, 9 | 5.8, 17.9, 29.6, 29.0, 17.8% | 6.4, 17.8, 32.2, 28.3, 15.3% |
| Seeds 1001 to 1100, no moves | 6, 8, 9 | 6.2, 17.6, 31.2, 27.5, 17.5% | 6.8, 21.2, 34.5, 26.0, 11.5% |
| Seeds 1001 to 1100, two moves | 6, 9, 9 | 5.4, 17.8, 29.5, 28.3, 19.0% | 5.8, 17.5, 32.7, 28.6, 15.4% |

All four rows together, lowest and highest:

| | A | B | C | D | F |
|---|---|---|---|---|---|
| The Blankets | 5.4 to 6.7% | 17.6 to 18.2% | 29.5 to 31.2% | 27.4 to 29.0% | 17.0 to 19.0% |
| The Keyholes | 5.8 to 6.8% | 17.5 to 21.2% | 32.2 to 34.6% | 26.0 to 28.6% | 11.5 to 15.4% |

- No day of the 1,200 had fewer than six moments. 42 to 72 are written down in
  a day, and the desk offers the best mix of them.
- On no day was more than half of the offer from one person, of one kind or
  with one tag. Nobody's hello or last word was needed to fill it up either.
  Those are for a day on which nothing else happens, which `CutTests` builds.
- An A from both: 0.2 to 0.3% of all cuts. Some cut gets it on 17% of days
  without moves and 27 to 28% with two.
- A B or better from both: 4.6 to 6.6% of cuts, and it can be had on 93 to 96% of days.
- The comments explain the grade: the biggest reason first, no complaint in an
  A, at least one in a C or worse, and more complaints than praise in an F.
- The order alone changes a grade for 93 to 95% of threes.
- No recipe always wins. Taking the same tags in the same order every day, the
  best one for The Blankets (row, kind, kind) gets an A on 37 to 42% of days,
  and the best one for The Keyholes (secret, gossip, row) on 46 to 53%. The
  best one for an A from both gets it on 6 to 8%. What makes the difference is
  who is in them, and that is another matter every day.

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
