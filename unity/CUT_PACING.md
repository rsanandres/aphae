# Cutting the episode: what was measured

From `CutPacing` in the Edit Mode tests, which is run by name. Every day is
played with each of the three choices at 15:00, and every possible cut of its
footage is graded: three moments out of those on offer, in every order.

The numbers in `Resources/Data/cut.json` were tuned on all four rows together.

| Days | Offered: lowest, middle, highest | The Blankets: A, B, C, D, F | The Keyholes: A, B, C, D, F |
|---|---|---|---|
| Seeds 1 to 100, no moves | 6, 8, 9 | 6.6, 18.2, 30.6, 27.5, 17.1% | 6.1, 20.5, 33.2, 25.7, 14.5% |
| Seeds 1 to 100, two moves | 6, 9, 9 | 5.8, 18.0, 29.6, 29.0, 17.7% | 6.2, 17.6, 30.3, 27.4, 18.5% |
| Seeds 1001 to 1100, no moves | 6, 8, 9 | 6.2, 17.6, 31.2, 27.6, 17.6% | 6.6, 20.9, 33.1, 25.5, 13.9% |
| Seeds 1001 to 1100, two moves | 6, 9, 9 | 5.4, 17.8, 29.6, 28.4, 18.9% | 5.6, 17.1, 30.6, 27.9, 18.8% |

- No day of the 1,200 had fewer than six moments. 42 to 72 are written down in
  a day, and the desk offers the best mix of them.
- On no day was more than half of the offer from one person, of one kind or
  with one tag. Nobody's hello or last word was needed to fill it up either.
  Those are for a day on which nothing else happens, which `CutTests` builds.
- An A from both: 0.2 to 0.3% of all cuts. Some cut gets it on 17% of days
  without moves and 27 to 28% with two.
- A B or better from both: 5 to 7% of cuts, and it can be had on 93 to 95% of days.
- The order alone changes a grade for 93 to 96% of threes.
- No recipe always wins. Taking the same tags in the same order every day, the
  best one for The Blankets (row, kind, kind) gets an A on 37 to 42% of days,
  and the best one for The Keyholes (secret, gossip, row) on 46 to 52%. The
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
