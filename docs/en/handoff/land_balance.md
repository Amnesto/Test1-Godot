# Same-era land retest

English version of [docs/handoff/land_balance.md](../../handoff/land_balance.md). If the two differ, the Chinese file is the current one.

This round covers 18 eras. It compares 4,158 duels and 293 same-era battles that have a web version result. Another 38 battles were added by changing the battle seed with fixed army lists on the same set of maps, 331 in total. The added battles have no matching web result. They only check settlement and sample coverage, and are not mixed into the averages. Across eras, only the rules and running were checked. All raw data tables are on this machine, under `shots/handoff/`.

## Duels

Both sides are counted separately in the average losses and rout rate, in percent. Left of the arrow is the web version, right is the local version. A clear gap means the two sides’ losses in the web CSV differ by more than 15 percentage points. Same direction means the side with heavier losses is the same locally. The CSV keeps only two decimal places, so borderline duels may not match the ratio on the console, which uses the unrounded values directly. The total is 3,173 / 3,743. For the modern eras, the fire group, in which both sides wait where they stand, is excluded, as in the existing baseline.

| Era | Duels | Same direction | Average losses | Rout rate |
| --- | ---: | ---: | ---: | ---: |
| bz | 93 | 61/69 | 29.8→30.5 | 33.3→34.4 |
| ia | 118 | 64/76 | 26→25.8 | 25→25 |
| gp | 114 | 76/81 | 29.1→28.2 | 29.9→31.1 |
| rr | 88 | 71/77 | 34.5→31.6 | 39.2→40.3 |
| re | 57 | 41/45 | 28.6→28.2 | 22.8→22.8 |
| em | 74 | 53/57 | 37.2→33.7 | 37.1→37.1 |
| hm | 78 | 43/54 | 33.5→30.2 | 31.4→31.4 |
| lm | 69 | 54/60 | 41.2→35.9 | 39.9→39.9 |
| dis | 151 | 120/129 | 36.5→34.4 | 38.1→37.5 |
| tyw | 101 | 82/87 | 36.3→34.2 | 35.6→35.1 |
| syw | 167 | 129/144 | 40.3→38.1 | 34.8→33.5 |
| nap | 320 | 217/253 | 39.8→37 | 36.1→34.2 |
| in | 147 | 118/129 | 40→38.2 | 36→33 |
| bx | 55 | 47/49 | 37.6→38.7 | 33.6→34.5 |
| ww | 304 | 234/286 | 44.5→51.5 | 47→48.7 |
| w2 | 838 | 654/792 | 44.8→52 | 49.8→47.8 |
| c6 | 592 | 466/578 | 46.8→51 | 48.5→48.8 |
| c8 | 792 | 643/777 | 47.7→50.9 | 47.9→48.2 |

## Battles

Paired by era, map, seed, defending side and starting strength. Duration is in seconds. Losses of winner and loser are counted only for battles with a clear winner. Causes of casualties are in the order guns and arrows, artillery, melee, trampling, other, in percent. Each item is rounded, so the sum may be slightly off.

| Era | Pairs | Added | Duration | Winner’s losses | Loser’s losses | Causes of casualties |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| bz | 6 | 6 | 445.8→401.5 | 51.7→47.3 | 56.7→48.5 | 7/0/93/0/0→8/0/91/1/0 |
| ia | 8 | 4 | 414.4→378.5 | 49.4→46.2 | 61.4→56.9 | 14/0/86/0/0→14/0/85/1/0 |
| gp | 12 | 0 | 536.9→489.2 | 42.7→38.7 | 55→53 | 23/0/76/1/0→29/0/69/3/0 |
| rr | 10 | 2 | 349.8→305.6 | 38.4→32.2 | 48.5→44.2 | 9/0/88/2/0→24/0/73/2/0 |
| re | 10 | 2 | 525.8→516.1 | 41→35.8 | 53.9→48.6 | 30/0/70/0/0→40/0/59/1/0 |
| em | 8 | 4 | 335.9→365.7 | 31.4→35.9 | 41.8→50.6 | 8/0/92/0/0→13/0/85/2/0 |
| hm | 6 | 6 | 599.5→566.4 | 43.2→45.2 | 55.5→61.3 | 24/0/76/0/0→34/0/64/3/0 |
| lm | 8 | 4 | 535.6→480.6 | 39.2→40 | 49.8→58.5 | 31/0/69/0/0→32/1/65/2/0 |
| dis | 30 | 0 | 539.1→494.1 | 46.8→43.7 | 54.6→55.9 | 15/8/77/0/0→14/9/77/0/0 |
| tyw | 16 | 0 | 466.8→471.6 | 50.3→54.3 | 62.6→59.5 | 25/26/48/0/0→37/25/37/1/0 |
| syw | 4 | 8 | 386.5→358.2 | 50→54 | 61.8→57 | 33/27/40/0/0→35/30/34/1/0 |
| nap | 26 | 0 | 452.1→427.7 | 50.7→50.5 | 59.9→56.5 | 30/24/47/0/0→38/27/34/1/0 |
| in | 22 | 0 | 483.9→441.1 | 50.7→42.5 | 62.7→60.7 | 31/30/40/0/0→32/30/37/0/0 |
| bx | 10 | 2 | 342.2→284.2 | 47.6→33.5 | 60.6→58.6 | 37/29/34/0/0→44/28/28/0/0 |
| ww | 36 | 0 | 286.5→196.6 | 55.6→48.7 | 65.4→64.9 | 38/48/15/0/0→40/55/4/0/2 |
| w2 | 42 | 0 | 565.1→328.5 | 54.1→49.5 | 69.5→66 | 47/47/6/0/0→49/45/2/0/4 |
| c6 | 21 | 0 | 417.9→292.8 | 42.3→54.8 | 64.1→70.5 | 31/67/2/0/0→53/42/1/0/4 |
| c8 | 18 | 0 | 682.6→550.7 | 44.1→54 | 64.3→67.3 | 27/70/3/0/0→48/44/0/0/7 |

## How the factors were chosen

Based on the duel and full-battle samples, the aiming error and crew reload time multipliers of 137 unit types in `phys/kinds.json` were changed. No corrections were added by nation, map or expected winner, and the ammunition, explosion, armour and collision data were not changed. `physdbtest fit` was run again and the fitted files did not change; then all 77,107 checks passed.

| Era | Web duration | Duration before | Duration after | Winner’s losses before and after | Loser’s losses before and after |
| --- | ---: | ---: | ---: | ---: | ---: |
| World War I | 286.5 | 183.7 | 196.6 | 46.9→48.7 | 63.6→64.9 |
| World War II | 565.1 | 294.7 | 328.5 | 46.8→49.5 | 65.9→66.0 |
| Cold War, 1960s | 417.9 | 265.2 | 292.8 | 53.8→54.8 | 70.7→70.5 |
| Cold War, 1980s | 682.6 | 550.7 | 550.7 | 54.0→54.0 | 67.3→67.3 |

For World War I, mortars and direct-fire gun crews were adjusted; for World War II and the 1960s, infantry, machine guns and some gun crews. A trial adjustment for the 1980s widened the duration error and was not used. For World War II, a longer reload time and a smaller effect of casualties on morale were also tried, with unstable results. The set whose winner’s losses and causes of casualties were closer to the web version was kept. Average World War II duration is still about 42% below the web version, outside the reference range of about a third. In both Cold War groups the share of artillery is still low. In the ten late Qing battles the southern side won every time; in the web version it won six. The calibration still has gaps.

Langfang keeps the setup of a German defence and a Qing attack. Seeds 1 and 2 were both won by the Germans, in 212 and 227 seconds. This result is kept; no winner is forced in order to match the old web records battle by battle. See also [the Langfang review](../../handoff/tempo_retest.md#廊坊固定部署复核) (in Chinese).

## Reproducing

Run in the project root. The separate local web baseline `data/local/stat` is needed. The calibration scripts write to different directories so that they do not overwrite each other. For the modern duels, the trial with the original values and the first set of candidates are in `assessment/ctrl` and `assessment/adjust`; for the modern battles before adjustment, see `lateai/temposim`. The final CSVs of this round are in `cal_final/early` and `cal_final/modern`. The raw tables of the added battles are in `extend/early`.

```powershell
$bench = 'bench/bin/Release/net10.0/Bench.dll'
$old = 'bz,ia,gp,rr,re,em,hm,lm,dis,tyw,syw,nap,in,bx'
$modern = 'ww,w2,c6,c8'
dotnet $bench calib duel "era=$old" step=1 n=4 out=shots/check/early
dotnet $bench calib duel "era=$modern" step=1 n=6 out=shots/check/modern
dotnet $bench calib battle "era=$old" 'seed=1,2' n=9 out=shots/check/early
dotnet $bench calib battle "era=$modern" 'seed=1,2,3' n=6 out=shots/check/modern
dotnet $bench calib series era=syw map=洛伊滕 setup=1 seed=4 count=4 n=2 out=shots/check/syw
```

(`洛伊滕` is Leuthen.) The added battles are spread over the maps of each era. All use army list group 1, with battle seeds from 4 upwards. The Bronze Age has 2 battles per map, the High Middle Ages 2 per map, and the Seven Years’ War 4 per map. The other eras with fewer than 12 battles pick different maps from the opening table, 1 battle per map.
