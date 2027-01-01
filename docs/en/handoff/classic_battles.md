# Guns, war elephants and chariots before 1914

English version of [docs/handoff/classic_battles.md](../../handoff/classic_battles.md). If the two differ, the Chinese file is the current one.

2026-12-30, checked locally on the main line. The action logic is in `6d8bf3f`, the battle visuals in `02aec37`, and the correction of the starting conditions of the vision test in `3e3e2e2`. The comparison program is `751b465`. The original physics values in the repository were not changed.

## What is implemented

- `sim/Form/Battery*.cs` groups six men to a gun; the last group may have fewer. Gunners killed, stunned, tired, suppressed or in melee all affect the work of the gun. Machine guns use ammunition by the burst and fire round by round. Loading, muzzles, wheels, recoil, limbering up, limber axles and the survival of draught horses are all simulated.
- Round shot, common shell, shrapnel, canister and HE use the same physics. The gunners take into account the ammunition carried with the unit, distance, target, cover and expected effect. Ground, houses and courtyard walls can be targeted. The new `Shot.Dud` only marks that one round as a dud; the shell still flies, bounces and penetrates with its original mass and speed. The ballistics test is in `bench/GunTest.Dud.cs`.
- In `phys/kinds.json`, `canPa`, the aimed-fire factor for close-range defence with canister, is set to 0.45. Hurried fire uses the unaimed error of the weapon table. The first version of the firing logic always aimed carefully, and only 74/136 gun duels agreed with the web version. This round also fixed self-defence by the gunners, the aim point of shrapnel and other problems, and 109/136 agreed in the end. The number, speed and single-ball mass of canister and its muzzle spread were not changed.
- Towing follows the parsed `resolved.tow`. `SquadBrain.Curve` was made available inside the assembly, so old guns and modern guns share the turning-path algorithm. 55 kinds have a team to tow them; the other 4 are pushed by men. Marches include limbering up, queuing at a bridge, braking, unhooking, deploying and losses of draught horses. When a gun crew routs or is wiped out, the weapon stays behind, and enemy infantry reaching the gun count it as captured once. Captured guns are not yet re-crewed and used. In a turn, the picture estimates the position of each row of draught horses from the position and facing of the limber.
- `sim/Form/Big*.cs` handles war elephants, ordinary chariots and scythed chariots. Shooting by the crew, charging into a formation, turning back, panicked elephants leaving the unit, and the mahout stopping them are all simulated. Trampling and scythe kills are left to the collision system, and the web version’s fixed vehicle damage for each man hit is not used. The injury callback does not give the direction of attack, so a panicked elephant for now estimates where to run from nearby enemies and its own army. Wagon forts on the map still use fixed field works.
- Only the current unit lists are covered. They have no separate stone-throwers, ballistae, old-style rocket launchers or mobile wagon forts, and no invented types were added.

## Dedicated tests

All 73 `guntest` checks passed. `guntest gun`, `guntest move`, `guntest big` and `guntest same` can be run separately. `guntest kinds` only lists data. All 59 kinds of old gun and early machine gun were tested firing at a given place, and all 16 kinds of elephant and chariot were tested changing formation and moving forward. Eight mixed units fired 25 rounds in 35 seconds. Serial and parallel runs were compared tick by tick for events, projectiles, men’s positions, life and death, morale and ammunition, and no difference was found.

The table below is for French 12-pounders on the El Alamein map, 4 guns, seed 23, against a target unit of 216 men standing still and not shooting back. Each cell gives shots fired, hits and men knocked down per gun per minute. One round of canister holds many balls, and round shot can hit several men.

| Distance | Line | Column |
|---|---|---|
| 150 m | 3.75 / 18 / 10 | 3.75 / 34.5 / 16.75 |
| 300 m | 3.75 / 1.75 / 1.75 | 3.75 / 10.25 / 10 |
| 600 m | 3.75 / 2 / 2 | 3.75 / 6 / 6 |
| 900, 1,200, 1,500 m | 0 / 0 / 0 | 0 / 0 / 0 |

The rated range of this gun is 680 m. Other tests covered ceasing fire at 600 m with a sand dune in the way, friendly troops blocking the muzzle, changing target while loading, four guns with only one round left between them, gun positions without men, melee, leaving the map, and stopping fire after a house or a wall was destroyed. At Baliqiao, two guns crossed the bridge in 70.4 seconds and deployed again, never closer than 20.74 m to each other, and neither went into the water. Horse artillery at the trot covered 200 m and was deployed again in 63.5 seconds.

## Duels in 14 eras

The same set of 1,632 battles, with both sides weighted equally and averaged per battle. The three figures are, in order, the web version, before integration, and after integration. Duration and agreement show two figures: before and after integration. The casualty shares come from the exported CSV. Which side lost more is compared only in battles where the web version’s gap between the two sides is strictly more than 15 percentage points. Shares are kept to two decimal places, so borderline battles may differ slightly from the program console, which judges on unrounded numbers. The last three rows are subsets chosen by the unit types taking part, and are not counted again in the total.

| Era | Battles | Mean loss % | Rout % | Duration s | Agreement % | Agreeing / comparable battles after integration |
|---|---:|---|---|---|---|---|
| bz | 93 | 29.7 / 31.8 / 33.4 | 33.3 / 31.7 / 36 | 54 / 51 | 75 / 80 | 55/69 |
| ia | 118 | 26 / 27.8 / 29.7 | 25 / 25.4 / 30.1 | 55 / 54 | 66 / 75 | 57/76 |
| gp | 114 | 29 / 28.2 / 29.1 | 29.8 / 28.5 / 31.1 | 57 / 55 | 93 / 94 | 76/81 |
| rr | 88 | 34.5 / 30.5 / 32.2 | 39.2 / 38.6 / 41.5 | 44 / 42 | 83 / 90 | 69/77 |
| re | 57 | 28.6 / 28.2 / 28.2 | 22.8 / 22.8 / 22.8 | 54 / 54 | 91 / 91 | 41/45 |
| em | 74 | 37.2 / 33.7 / 33.7 | 37.2 / 37.2 / 37.2 | 46 / 46 | 93 / 93 | 53/57 |
| hm | 78 | 33.5 / 30.2 / 30.2 | 31.4 / 31.4 / 31.4 | 50 / 50 | 80 / 80 | 43/54 |
| lm | 69 | 41.2 / 35.3 / 36.1 | 39.9 / 39.9 / 39.9 | 40 / 40 | 87 / 90 | 54/60 |
| dis | 151 | 36.5 / 33.7 / 35.3 | 38.1 / 37.1 / 38.1 | 42 / 42 | 94 / 93 | 120/129 |
| tyw | 101 | 36.3 / 32.7 / 35.3 | 35.6 / 35.1 / 36.1 | 43 / 43 | 94 / 94 | 82/87 |
| syw | 167 | 40.3 / 37.5 / 38.9 | 34.7 / 33.5 / 33.8 | 42 / 43 | 91 / 88 | 126/144 |
| nap | 320 | 39.8 / 35.6 / 37.7 | 36.1 / 34.1 / 34.2 | 41 / 41 | 88 / 85 | 215/253 |
| in | 147 | 40 / 37.5 / 38.6 | 36.1 / 33 / 33 | 43 / 43 | 91 / 89 | 115/129 |
| bx | 55 | 37.6 / 36 / 38.7 | 33.6 / 32.7 / 34.5 | 46 / 46 | 88 / 94 | 46/49 |
| Total | 1632 | 35.9 / 33.4 / 34.9 | 34.3 / 33.2 / 34.4 | 46 / 45 | 88 / 88 | 1152/1310 |
| With guns | 204 | 29.2 / 28.5 / 36.7 | 27.5 / 24 / 26 | 45 / 45 | 91 / 80 | 109/136 |
| With machine guns | 6 | 38.3 / 25 / 40.2 | 33.3 / 25 / 33.3 | 46 / 47 | 17 / 67 | 4/6 |
| With chariots | 98 | 17.6 / 21.7 / 28.2 | 21.9 / 18.9 / 34.2 | 65 / 56 | 29 / 56 | 33/59 |

After integration, every era agrees in at least 70% of battles. Agreement in gun duels fell from 91% before integration to 80%, and the mean loss is high; the cause still has to be looked for by ammunition type and distance. By unit type, the mean loss in chariot duels counts both the chariots and their opponents. Taken together it is high, and agreement is only 56%. The first thing to check is light archer chariots being surrounded by infantry while charging in and pulling out. There are only 6 battles with old machine guns and no paired samples with elephants, so this table cannot show their overall strength.

## Full battles

The pairing key is era, map and seed. Duration, first casualty, losses, share of casualties from artillery, and the win rate of the southern side are arithmetic means over battles. Each cell gives the web version, then the current Godot version. Winner and loser losses leave out draws. The last column takes seed 1 with the same start in each era and compares the time of the first casualty before and after integration. The data comes from the exported CSV, and percentages may differ from the console by 1 percentage point.

| Era | Battles | Duration s | First casualty s | Winner loss % | Loser loss % | Artillery % | South win rate % | One battle, before → after |
|---|---:|---|---|---|---|---|---|---|
| bz | 6 | 445.8 / 414.1 | 101.1 / 103.5 | 52 / 41 | 57 / 49 | 0 / 0 | 33 / 17 | Kadesh, 99.15 → 45.3 |
| ia | 8 | 414.4 / 347.7 | 79.7 / 92.9 | 49 / 43 | 61 / 53 | 0 / 0 | 25 / 38 | Til Tuba, 91.5 → 83.85 |
| gp | 12 | 536.9 / 488.5 | 77.0 / 62.6 | 43 / 44 | 55 / 55 | 0 / 0 | 75 / 33 | Marathon, 8.65 → 8.65 |
| rr | 10 | 349.8 / 317.6 | 99.0 / 86.3 | 38 / 31 | 49 / 43 | 0 / 0 | 50 / 70 | Telamon, 70.55 → 70.55 |
| re | 10 | 525.8 / 516.1 | 75.5 / 66.6 | 41 / 36 | 54 / 49 | 0 / 0 | 60 / 50 | Battle of Mobei, 54.15 → 54.15 |
| em | 8 | 335.9 / 365.7 | 109.8 / 104.4 | 31 / 36 | 42 / 51 | 0 / 0 | 88 / 75 | Tours, 72.4 → 72.4 |
| hm | 6 | 599.5 / 566.4 | 81.2 / 67.8 | 43 / 45 | 56 / 61 | 0 / 0 | 67 / 50 | Arsuf, 27.3 → 27.3 |
| lm | 8 | 535.6 / 497.1 | 126.3 / 89.5 | 39 / 41 | 50 / 59 | 0 / 0 | 50 / 38 | Agincourt, 123.9 → 123.9 |
| dis | 30 | 539.1 / 497.0 | 102.2 / 95.8 | 47 / 46 | 55 / 57 | 8 / 9 | 60 / 70 | Battle of the Spurs, 119.55 → 7.4 |
| tyw | 16 | 466.8 / 437.4 | 6.7 / 9.8 | 50 / 52 | 63 / 59 | 26 / 25 | 31 / 38 | Breitenfeld, 132.65 → 6.7 |
| syw | 4 | 386.5 / 372.7 | 6.3 / 6.9 | 50 / 53 | 62 / 61 | 27 / 42 | 75 / 50 | Leuthen, 89.3 → 5.6 |
| nap | 26 | 452.1 / 422.2 | 7.2 / 6.7 | 51 / 51 | 60 / 58 | 24 / 25 | 31 / 38 | Austerlitz, 215.56 → 8.65 |
| in | 22 | 483.9 / 407.1 | 30.8 / 21.8 | 51 / 42 | 63 / 62 | 30 / 16 | 64 / 59 | Balaclava, 171.11 → 128.5 |
| bx | 10 | 342.2 / 313.7 | 6.2 / 6.3 | 48 / 21 | 61 / 49 | 29 / 9 | 60 / 100 | Isandlwana, 117.15 → 6.2 |

All 176 battles reached a result. Borodino with seed 2 was a draw. Two battles at Carrhae were decided only at 1,200 seconds. In the same 26 Napoleonic battles, the mean time of the first casualty moved from 158.8 seconds before integration to 6.7 seconds; the web version has 7.2 seconds. The share of casualties from artillery rose from 0% to 25%, against 24% in the web version.

The balance is still off. The Seven Years’ War has only four battles, and its artillery share went from 27% in the web version to 42%. The artillery share of `in` is low. In `bx`, the southern win rate went from 60% to 100%, the winner’s loss from 48% to 21%, and the artillery share from 29% to 9%. This group has Isandlwana, Pyongyang, Langfang, Tianjin and Yangcun, two battles on each map. Next, check map by map the fields of fire, the number of guns firing, how machine-gun casualties are counted, and when the AI gives orders. Win rates by faction are also off in other eras, especially `gp`.

## Checks and reproduction

- The game’s Debug build and the Bench Release build both compile. Bench has three older warnings about unused fields or variables. All 530 `phystest` checks passed, and so did `setuptest`, `sighttest`, `presstest`, `vehtest` and `airtest`. When many battles were first run at once, the collision speed check went over its limit; run again on its own, the whole group passed. With 10,032 men packed together, the multi-threaded median was 1.80 ms per tick. This figure measures collision only.
- Two starting conditions of the vision test were corrected. An observer outside had been deployed automatically into a nearby building, and a fixed-wing aircraft was still waiting off the map. After the fix, mutual sight through windows is 41/41, inner rooms were spotted 0 times, and by day fixed-wing aircraft and ground squads see each other. The original samples and assertions were kept.
- `physdbtest fit` passed, and the generated `fit.json` is unchanged byte for byte. `physdbtest` has 77,107 checks, and the only failure, `en_long`, was there in the old version as well: its mean kills against unarmoured targets are 1.38 times the web version, where less than 1.25 times is required. Its aimed-fire factor was tried in memory at 1.40, 1.23 and 1.18, 69 battles each. In the 17 battles involving this unit type, the mean absolute error of both sides’ losses was 12.1, 13.4 and 13.4 percentage points in that order. Clear results agreed in 13, 12 and 12 battles, out of 14 each. 1.40 was kept. In future, compare unarmoured and armoured targets separately, and first look at the real casualties after armour is penetrated.
- Godot battle scene `dev=WireTest map=m000 side=fr:nap,ru:nap seed=1 scene=none late=1 until=18`, with 2,892 men, 28 units and 16 guns. At tick 360 the simulation matched the terrain check of the picture, with 16 shots fired and 39 ricochets. Close views of gun positions and horse teams were inspected. `dev=UiTest scene=input real noback` passed. Sound and the full battle report have not been checked by hand yet.

First load the environment and compile, following `AGENTS.md` in the root folder. The calibration commands write to the shared `data/local/calib`. This round’s comparison tables were saved separately in the local `shots/handoff`, and the two original CSV files were then restored. The main records are `base-gun-duel.csv`, `before-gun-battle.csv`, `prior-nap-battle.csv`, `gun-final-duel.csv` and `gun-final-battle.csv`.

```powershell
$bench = 'bench/bin/Release/net10.0/Bench.dll'
$eras = 'era=bz,ia,gp,rr,re,em,hm,lm,dis,tyw,syw,nap,in,bx'
dotnet $bench guntest
dotnet $bench calib duel $eras step=1 n=6
dotnet $bench calib battle $eras 'seed=1,2' n=10
```
