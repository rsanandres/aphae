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

## Run it again

From the repository root, with the .NET 10 SDK (takes a few seconds):

    dotnet test unity/CoreTests/Aphae.Tests -c Release --filter "FullyQualifiedName~SecretPacing" --logger "console;verbosity=detailed"

It prints one row per setup, with more columns than here: after each of the
three times, how many runs had none and how many had it on day 2 or 3. The
code is `Assets/Aphae/Tests/EditMode/SecretPacing.cs`; ordinary test runs
skip it.
