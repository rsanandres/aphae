# How fast secrets get out

Measured 2026-12-15 at commit dd84de5, for comparing after tuning.

**Setup.** All five characters in the default office with one confession
booth at (140, 48), the normal brain, sixty steps a second, 20 game days a
run, 30 runs a row. To confide takes trust above 40, to pass on takes trust
above 60, and three people besides the owner expose a secret.

**Reading it.** Times are game days since the start at 08:00 on day 1, as
median (earliest to latest). Game day 2 or 3 is 0.67 to 2.67. Every run had
a confide and an admission, all the admissions on day 1. "No exposure" is
runs with none in 20 days; the medians are of the runs that had one.

| Setup | Seeds | First confide | First admission | First exposure | No exposure | Exposure on day 2 or 3 | Exposures a day |
|---|---|---|---|---|---|---|---|
| starting trust, rate 1 | 1 to 30 | 0.03 (0.03 to 0.40) | 0.04 (0.03 to 0.11) | 1.70 (0.68 to 2.57) | 0 of 30 | 30 of 30 | 1.19 |
| starting trust, rate 1 | 101 to 130 | 0.03 (0.03 to 0.36) | 0.04 (0.03 to 0.09) | 1.45 (0.52 to 3.34) | 0 of 30 | 24 of 30 | 1.23 |
| starting trust, rate 1 | 201 to 230 | 0.03 (0.03 to 0.20) | 0.04 (0.03 to 0.16) | 1.26 (0.44 to 4.04) | 0 of 30 | 25 of 30 | 1.19 |
| no starting trust, rate 1 | 1 to 30 | 9.54 (6.20 to 13.19) | 0.04 (0.03 to 0.13) | 16.69 (13.20 to 19.49) | 3 of 30 | 0 of 30 | 0.09 |
| no starting trust, rate 1 | 101 to 130 | 10.10 (7.17 to 13.22) | 0.04 (0.03 to 0.13) | 16.78 (13.98 to 19.65) | 1 of 30 | 0 of 30 | 0.13 |
| no starting trust, rate 1 | 201 to 230 | 10.40 (7.34 to 13.10) | 0.04 (0.03 to 0.31) | 17.16 (14.23 to 19.62) | 0 of 30 | 0 of 30 | 0.11 |

Starting trust is `Assets/Aphae/Resources/Data/relationships.json`. Without
it, trust begins at zero and grows 1.5 per finished talk.

## Turning it down

`telling_rate` in `Assets/Aphae/Resources/Data/secrets.json` scales the
chance of confiding and of passing on after each talk. It changes neither
the trust limits nor the three people. The default is 1.

| Setup | Seeds | First confide | First admission | First exposure | No exposure | Exposure on day 2 or 3 | Exposures a day |
|---|---|---|---|---|---|---|---|
| starting trust, rate 1 | 1 to 30 | 0.03 (0.03 to 0.40) | 0.04 (0.03 to 0.11) | 1.70 (0.68 to 2.57) | 0 of 30 | 30 of 30 | 1.19 |
| starting trust, rate 0.75 | 1 to 30 | 0.03 (0.03 to 0.42) | 0.04 (0.03 to 0.11) | 1.94 (0.54 to 4.14) | 0 of 30 | 25 of 30 | 0.90 |
| starting trust, rate 0.5 | 1 to 30 | 0.06 (0.03 to 1.12) | 0.04 (0.03 to 0.11) | 2.95 (0.54 to 4.72) | 0 of 30 | 10 of 30 | 0.65 |
| starting trust, rate 0.25 | 1 to 30 | 0.37 (0.03 to 2.51) | 0.04 (0.03 to 0.11) | 3.76 (1.70 to 9.54) | 0 of 30 | 7 of 30 | 0.34 |

Fewer get out, and the first one comes later: below about 0.75 it is no
longer usually on day 2 or 3.

## Before and after the private booth

Measured 2026-12-15 with the same setups and seeds. Before is main at
commit 4cc9075, which has moved on since the tables above. After is the same
with the private booth (`Core/BoothPrivacy.cs`) and nothing else. No rate or
limit was changed.

| Setup | Seeds | First exposure, before | First exposure, after | On day 2 or 3 | No exposure | Exposures a day |
|---|---|---|---|---|---|---|
| starting trust, rate 1 | 1 to 30 | 1.49 (0.39 to 2.99) | 1.61 (0.13 to 2.58) | 26, then 28 | 0, then 0 | 1.14, then 1.21 |
| starting trust, rate 1 | 101 to 130 | 1.80 (0.43 to 3.49) | 1.43 (0.30 to 3.13) | 24, then 24 | 0, then 0 | 1.20, then 1.27 |
| starting trust, rate 1 | 201 to 230 | 1.68 (0.49 to 3.15) | 1.66 (0.51 to 2.76) | 25, then 25 | 0, then 0 | 1.23, then 1.25 |
| no starting trust, rate 1 | 1 to 30 | 16.45 (14.48 to 19.90) | 16.71 (14.32 to 19.38) | 0, then 0 | 2, then 0 | 0.11, then 0.12 |
| no starting trust, rate 1 | 101 to 130 | 17.07 (12.43 to 19.64) | 17.12 (13.54 to 18.57) | 0, then 0 | 2, then 1 | 0.12, then 0.12 |
| no starting trust, rate 1 | 201 to 230 | 16.53 (14.56 to 19.49) | 16.75 (13.72 to 18.72) | 0, then 0 | 1, then 1 | 0.12, then 0.13 |
| starting trust, rate 0.75 | 1 to 30 | 1.90 (0.39 to 4.41) | 2.11 (0.39 to 4.41) | 22, then 19 | 0, then 0 | 0.94, then 0.90 |
| starting trust, rate 0.5 | 1 to 30 | 2.56 (1.06 to 5.80) | 3.15 (0.62 to 6.12) | 16, then 10 | 0, then 0 | 0.62, then 0.65 |
| starting trust, rate 0.25 | 1 to 30 | 6.04 (1.44 to 9.73) | 5.00 (2.12 to 9.04) | 2, then 3 | 0, then 0 | 0.34, then 0.36 |

Counts are out of 30 runs. At the default rate the first exposure is still
usually on day 2 or 3, and exposures a day rise by 2 to 6 percent. At rate
0.5 the first one now comes later, with the median on day 4. The first
confide and the first admission keep the same medians with starting trust,
except that the first confide at rate 0.25 goes from 0.32 to 0.14.

## The playable sets

The Studio and Velvet from their own data, starting trust, rate 1. Measured
2026-12-15 on top of commit f1ab69d, so with the private booth. Runs had a confide and an admission
every time here too.

| Set | Seeds | First confide | First admission | First exposure | No exposure | Exposure on day 2 or 3 | Exposures a day |
|---|---|---|---|---|---|---|---|
| Studio | 1 to 30 | 0.03 (0.02 to 0.41) | 0.05 (0.03 to 0.12) | 1.40 (0.36 to 3.10) | 0 of 30 | 25 of 30 | 1.19 |
| Studio | 101 to 130 | 0.03 (0.02 to 1.27) | 0.04 (0.03 to 0.13) | 1.73 (0.49 to 4.68) | 0 of 30 | 23 of 30 | 1.24 |
| Studio | 201 to 230 | 0.02 (0.02 to 0.92) | 0.04 (0.03 to 0.27) | 1.43 (0.29 to 2.62) | 0 of 30 | 26 of 30 | 1.27 |
| Velvet | 1 to 30 | 0.03 (0.02 to 0.29) | 0.05 (0.03 to 0.14) | 1.73 (0.38 to 4.20) | 0 of 30 | 23 of 30 | 1.21 |
| Velvet | 101 to 130 | 0.03 (0.02 to 0.44) | 0.04 (0.03 to 0.09) | 1.62 (0.58 to 4.01) | 0 of 30 | 21 of 30 | 1.15 |
| Velvet | 201 to 230 | 0.03 (0.02 to 0.63) | 0.04 (0.03 to 0.13) | 2.13 (0.57 to 3.26) | 0 of 30 | 22 of 30 | 1.23 |

## Run it again

From the repository root, with the .NET 10 SDK (takes a few seconds):

    dotnet test unity/CoreTests/Aphae.Tests -c Release --filter "FullyQualifiedName~SecretPacing" --logger "console;verbosity=detailed"

It prints one row per setup, with more columns than here: after each of the
three times, how many runs had none and how many had it on day 2 or 3. The
code is `Assets/Aphae/Tests/EditMode/SecretPacing.cs`; ordinary test runs
skip it.
