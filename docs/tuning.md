# Tuning

The first tuning of `Tuning.Default`, made with two bots. The idle bot never types. The ideal bot answers each alert on the next tick with the right command, using only what a player sees.

## Bot reports

Seeds 1 to 50, one seat, a generated scenario per seed. These numbers repeat exactly:

```
dotnet run --project src/Ktlo.Sim -- bots --seeds 50 --bot idle
dotnet run --project src/Ktlo.Sim -- bots --seeds 50 --bot ideal
```

| Bot | Games | Wins | Average uptime | Lost seeds |
|---|---|---|---|---|
| idle | 50 | 0 | 97.84% | all, listed below |
| ideal | 50 | 50 | 99.94% | none |

With the starting numbers, the idle bot won 0 of 50 (97.62%) and the ideal bot only 19 of 50 (98.91%).

The idle bot's uptime when each shift was lost. Every one was lost by 03:09:

| Seed | Uptime | Seed | Uptime | Seed | Uptime | Seed | Uptime | Seed | Uptime |
|---|---|---|---|---|---|---|---|---|---|
| 1 | 98.58% | 11 | 98.55% | 21 | 98.32% | 31 | 98.69% | 41 | 97.83% |
| 2 | 93.78% | 12 | 98.17% | 22 | 96.27% | 32 | 97.11% | 42 | 98.33% |
| 3 | 98.35% | 13 | 97.57% | 23 | 98.63% | 33 | 97.99% | 43 | 98.85% |
| 4 | 99.01% | 14 | 98.49% | 24 | 98.84% | 34 | 97.11% | 44 | 97.94% |
| 5 | 98.59% | 15 | 98.57% | 25 | 96.19% | 35 | 98.55% | 45 | 98.35% |
| 6 | 98.22% | 16 | 99.03% | 26 | 98.61% | 36 | 98.52% | 46 | 98.51% |
| 7 | 97.10% | 17 | 98.62% | 27 | 98.99% | 37 | 98.95% | 47 | 97.97% |
| 8 | 95.28% | 18 | 98.12% | 28 | 98.32% | 38 | 97.60% | 48 | 96.72% |
| 9 | 98.35% | 19 | 98.31% | 29 | 98.85% | 39 | 97.54% | 49 | 98.57% |
| 10 | 96.71% | 20 | 97.94% | 30 | 97.98% | 40 | 93.63% | 50 | 95.39% |

## What changed

| Number | Was | Now | Why |
|---|---|---|---|
| `ApiTimeoutTicks` | 30 | 9 | A long queue made every served request too slow, so the budget was gone before new instances were up; now only the requests that do not fit fail. |
| `traffic-spike` value | 250 | 165 | At the 120% peak a spike is 198 requests a tick: too many for 3 instances (150), but 4 can serve it (200). |
| `HourShapePercent`, second hour | 80 | 100 | The first fault can start in the second hour, and at 80% traffic 3 instances absorbed a spike there, so doing nothing sometimes won. |

Everything else is as it started. `TestTuning.Fixed` did not change.

## Known limits

- **The bot is much faster than a person.** With the same bot answering late, at normal speed (10 ticks a second), wins out of 50 fall quickly. The delay applies to each command, and a slow database needs two.

  | Delay per command | 0 s | 2 s | 3 s | 4 s | 5 s | 6 s | 8 s |
  |---|---|---|---|---|---|---|---|
  | Wins | 50 | 50 | 40 | 22 | 13 | 4 | 4 |

  If shifts played by hand feel too hard, one option already tried is `BudgetPermille` 10 and a `slow-database` value of 10: the idle bot still wins 0, and the ideal bot wins 50 with a 5 second delay and 32 with 8 seconds. It lowers the uptime target from 99.5% to 99%.
- **The api latency alert no longer fires.** A queue of at most 9 ticks means at most 980 ms, and the alert needs more than 1000 ms. An overloaded api shows up as a high error rate instead.
- **A spike between 02:00 and 05:00 does no harm.** Traffic is low enough then for 3 instances to serve it.
- **No shift has been played by hand with these numbers yet.** Notes on what felt unfair or dull belong here.
