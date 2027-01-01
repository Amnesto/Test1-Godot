# Warfront handover (2026-12-30)

English version of [docs/handoff/HANDOFF.md](../../handoff/HANDOFF.md). If the two differ, the Chinese file is the current one.

## 2027-01-01 unified version

[France and Iraq](modern-extra.md) have been added to the 1960s Cold War (France), and to the 1980s Cold War and the 2000s (both). There are 98 new purchasable unit cards, 5 command groups, [34 vehicles, guns and aircraft](modern-extra-vehicles.md), and [9 ship types and 6 carrier aircraft](naval-extra.md). Six hypothetical battles were added on land and three at sea. [Uniforms since World War I](uniforms.md) cover the soldiers and aircrew of 39 armies, and deck crews. There are now 20 eras, 145 land nation records, 159 land maps, 173 historical land battles, 134 sea charts and 757 ship types.

## Earlier unified versions

2027-01-01: the interface can now be switched to English, from the main menu or the settings, even in the middle of a battle. Code and data are still written in Chinese only; the translation is in `data/lang/en`, and the rules are in section 10 of [ARCHITECTURE](../ARCHITECTURE.md). English documents are in [docs/en](../README.md). `langtest` checks for missing translations and `dev=UiTest scene=speak` checks the switch. The hard and easy AI are almost equally strong: `aitest skill` gives a gap of only 0% to 5% whichever army lists are used, so that check passes and fails by turns. The difficulty levels do not yet really differ.

2027-01-01: [the Thirty Years’ War, Seven Years’ War and Napoleonic Wars](powder.md) gained Poland–Lithuania, the Qing dynasty, the Ming dynasty, Russia, Spain, the Ottoman Empire and India (Maratha). In all there are 54 new unit cards, 7 general unit types, [six land maps and a fix for contact between all-cavalry forces](powder-maps.md), and [seven fleets, 27 ship types and three sea charts](powder-sea.md). [The soldier model and interface retest](powder-art.md) records the look of lances, single wings and weapons. There are now 20 eras, 140 land nation records, 153 land maps, 167 historical land battles, 131 sea charts and 748 ship types.

2027-01-01: fixed [vegetation flashing white when the camera zooms out in land battles](foliage.md). In a 96-frame retest of farmland, wetland and tree crowns, abnormal frames fell from 22 to 0; another 240 frames on four maps were spot-checked.

2027-01-01: [six medieval nations](medieval.md) were added: Byzantium, Göktürks, Jurchen Jin, Kamakura Japan, the Timurid Empire and Venice, with 34 land unit cards, 6 generals and 5 land maps in all. See also [the soldier model and interface retest](medieval-art.md). [The navies of Byzantium, Jurchen Jin, Kamakura Japan and Venice](medieval-sea.md) add 14 kinds of ship and the Gallipoli sea chart. The Göktürks and the Timurids take part only in land battles. In total there are 147 land maps, 161 historical land battles, 128 sea charts and 721 kinds of ship. Overlapping hatches and bridge windows on [the Burke Flight I of both eras](re-sea.md) were also fixed.

2027-01-01: [the Roman Empire](re.md) gained legionary cavalry and Wei, Shu and Wu, plus Yiling, Jieting and two [hypothetical river charts](re-sea.md). The whole game has 142 land maps, 156 historical land battles, 127 sea charts and 707 ship types.

2027-01-01: “Rise of Rome” gained [Western Chu and Han](rr.md), for 140 land maps and 694 ship types. Each of the two armies has seven purchasable land units and four types of [river boat](rr-sea.md). “Roman Empire” keeps the era key `re`. The three cavalry generals of Athens, Sparta and Thebes now have [helmet crests by city-state](gp-art.md). The [contact and formation tests](contact.md) count density by soldier position.

2027-01-01: the main menu gained “[Historical battles](history.md)”: Waterloo and Trafalgar, ported from the web version and separate from the skirmish.

2027-01-01: added the ordinary land map [Waterloo](waterloo.md). There are now 138 land maps and 152 historical battles. Both land and naval skirmishes allow the same nation to be chosen more than once, and [groups are filled in](teams.md) for battles of several nations against one.

2027-01-01: updated [skirmish coalitions and army selection](teams.md). Ordinary land and naval battles both support 2 to 8 nations of the same era in two teams. Historical battles are grouped by nation, and the army selection list no longer changes with the battle’s year or the opponent.

2027-01-01: [City-States & Warring States](gp.md) splits up the Greek coalition and adds Warring States Chu, Wei and Qi and the Mauryan Empire. The era has 12 armies, 10 fleets, 12 land maps and 7 sea charts in all. The whole game has 137 land maps and 686 ship types. Warring States Chu and Qi have separate IDs from the nations of the same name in the previous period.

2027-01-01: “Assyria & Spring and Autumn” gained [Wu, Qi and the Neo-Babylonian Empire](ia-three.md), for 131 land maps and 662 kinds of ship. On the same day the detours of routing troops were fixed. After the maps were enlarged, the cell centres in the rout direction map were still calculated from the old origin, so the danger area was marked 392 m off, and routing infantry, cavalry and chariots no longer avoided the enemy lines. The origin is now written in one place only, `FormField.Org`.

Read [2020s naval battles](naval-m2.md), [2000s naval battles](naval-m0.md) and [modern land battles and the FPV retest](modern20.md) first. 2001–2010 has four nations and the 2020s have six. In the unified Windows version, land and naval battles have 20 eras each. [The first record of the four-nation land battles](modern.md) and the sections below are kept as they were for their versions.

## Delivery checks of the early land version

Read [the land version checks and how to run it](land_delivery.md) and [the same-era retest of 18 eras](land_balance.md) first. The new records cover casualty motion after explosions, the comparison of 96 graphics items, sound, real play-throughs, frame rates of full battles and ten-thousand-man battles, stability, and the Windows x64 standalone package. Gaps remain in World War II duration, Cold War causes of casualties, some graphics and occasional stutters. Naval battles are outside this round.

The project and run data were pushed with `4e3dc22` to `main` of [the public repository](https://github.com/Amnesto/Test1-Godot), without `data/local` and `data/phys`. The Windows standalone package is kept on this machine. Below is the record from when the work was taken over; the test numbers, plans and judgements of that time are kept so they can be traced.

## State when the work was taken over (history)

The main line `main` (directory `D:\Claude\Test1-Godot`) has the graphics and vehicle branches merged locally, and old-style artillery, war elephants and chariots connected. It has not been pushed. This round fixed blocked lines of fire, vehicle-mounted burst fire, indirect fire correction and emergency anti-aircraft fire. Balance is compared only within an era. Across eras, tactics, orders and running are checked for correct behaviour; win rates are not required to be close. The old working directories are kept. Watch out for the `data` junctions, and read `AGENTS.md` before doing anything.

## Already in the main line

| Part | State |
|---|---|
| Physics data, ballistics, destruction and collision, pathfinding, cover and vision | 530 `phystest` checks pass; the collision and vision retests pass. After the English longbowman parameters were adjusted, all 77,107 `physdbtest` checks pass |
| Sky, terrain, water, vegetation, buildings, gun, vehicle and aircraft models, soldiers, effects and sound | `w3/wire` merged. Old-style guns, gunners and horse teams are drawn in their combat state. Close-ups of the Napoleonic era and of World War II vehicles were viewed. Sound has not been listened to |
| Interface (menus, skirmish, free-for-all, deployment, battle, battle report) | Interface input and menu flow tests with real units pass. The battle report has not yet been gone through by hand |
| Deployment, buying troops, victory and defeat, free-for-all rules | Fixed garrisoning of modern defenders, ranking of routs in the same second, and mismatches between objectives held and the battle report. 82 `setuptest` checks pass |
| AI commanders | Added reinforcement of allies under pressure, fighting for objectives across eras, and entering buildings before the battle starts. `aitest full` ran 24 battles with 111 sides, all settled; also tested 18 same-era duels, 44 cross-era duels and three groups of serial/parallel consistency |
| Formed troops (`w2/form`) | Infantry and cavalry have had a first adjustment using duels. 59 old-style guns and early machine guns, and 16 kinds of war elephant and chariot, are connected. Chariots that are blocked while charging through a formation delay filling gaps, and rout around obstacles. Gunners now check for friendly troops ahead. 91 `guntest` checks pass |
| Modern squads (`w2/squad`) | First shots of 121 types of gun crew and 30 towing or manhandling routes pass. 5 indirect fire observation checks, squad orders and emergency anti-aircraft fire by infantry pass. Full battles are still on the fast side |
| Vehicles and air combat (`w2/veh`) | Fixed blocked rays of vehicle weapons, retargeting and the suppression mark of vehicle machine guns. 136 `vehtest` checks and 158 `airtest` checks pass. Tested 30 aircraft at once, bomb dispersion, strafing, airframe damage and 13 anti-aircraft missiles |

## Checks this round

Langfang was reviewed as a German defence against a Qing attack. The same army lists and deployment were fixed, with 20 different seeds. Before and after the ray checks, the Germans won 19 and 20 games respectively. Running the web script on this machine now gives 6 German wins, and seed 1 did not reproduce the old record. The line-of-fire check is kept; the Germans holding is what the design of this map expects. Who won each game is only used to locate differences. Calibration looks at the engagement duration, causes of casualties and losses on both sides across the whole era, and does not set who must win each game. See [the Langfang review](../../handoff/tempo_retest.md#廊坊固定部署复核) (in Chinese).

For details see [the retest of opening fire, friendly fire and fall-of-shot observation](../../handoff/tempo_retest.md) (in Chinese). All 233 same-era battles in 11 eras settled. In the 117 modern battles, the number whose winner matches the web version rose from 64 to 72, and the mean absolute difference in duration fell from 233.4 to 203.8 seconds. In another 116 battles of older eras it fell from 64 to 59, and the duration error rose from 98.0 to 101.9 seconds. The other 60 battles were not rerun. No physics or personnel factors were changed.

`battletrace 硫磺岛 1 120 1205 events compare` (`硫磺岛` is Iwo Jima) compares the men present and combat strength at the web version’s sampling times, and shows the cumulative knockdowns and the time each local type of group ran out of ammunition. Duels of real troops in 18 eras, 44 cross-era duels, 6 full-battle settlements and three groups of serial/parallel consistency were retested.

## Checks of full-battle actions in the previous round

For details see [the retest of full-battle actions, opening deployment and air combat](../../handoff/full_match_retest.md) (in Chinese). The order and settlement checks of 24 battles with real troops pass, and the real-troop duels of 18 eras and 44 cross-era groups all ended within the time limit. Both sets of automatic interface tests with real units pass. The serial and parallel results of 30 aircraft patrolling and fighting match tick by tick.

117 same-era modern battles were retested. The mean absolute difference per battle in the time of the first casualty fell from 5.6 to 4.4 seconds, the mean absolute difference in full duration rose from 213.1 to 233.4 seconds, and the number whose winner matches the web version fell from 71 to 64. Another 295 chariot duels were compared with 5 seeds. The average losses of Elamite chariots charging lancers fell from 98% to 78%, and the number in the whole group whose direction of losses matches the web version fell from 238 to 236. No physics or personnel values were changed.

## Checks of the round before

1,632 duels before 1914 and 293 same-era battles in 18 eras were retested. Of the 1,310 duels in which the web version’s losses on the two sides differ by more than 15 percentage points, 1,177 matched on which side lost more. Of the 59 with chariots, matches rose from 48 in the previous round to 49. Elamite light chariots now avoid in time, but their losses against lancers are still high.

The AI of the late Qing group (`bx`) used cross-era charges by mistake, and infantry with firearms went past the defenders in front of them straight to the compound. After this was corrected, all three rifle units fired in both Langfang games, and the Qing won seed 2. In the late Qing group the southern side won 9 battles; in the web version it won 6. Langfang seed 1 and both Pyongyang games still end the other way round. Of the 293 battles, those whose winner matches the web version changed from 171 to 170.

For the data, limitations and commands of the previous round, see [the retest of commanders, chariots and air defence](../../handoff/command_air_retest.md) (in Chinese). For earlier records, see [the retest of chariots, artillery and modern squads](../../handoff/balance_retest.md) (in Chinese) and [the comparison report on old-style artillery, war elephants and chariots](classic_battles.md).

## Previous merges and checks

- `8f8e489` merges `w3/wire`. It keeps the main line’s deployment, objective timing, cutaway views inside buildings and quality settings, and connects seats, smoke and dust, fog and event replay. The event table is in `docs/ARCHITECTURE.md`. Returning to the menu releases the camera’s reference to the previous battle.
- `e9de17b` merges `w2/veh`. It removes the squads’ temporary missile code; `sim/Air/Missiles.cs` now handles all missiles and deducts ammunition only after a successful launch. Anti-aircraft guns are first assigned to air targets, and squads only operate idle guns. Crew numbering in firing events is unified, and the shared shader parameters are registered in advance.
- On this machine the Debug build of `Game.csproj` and the Release build of `bench/Bench.csproj` compile. The latter has three existing warnings about unused variables or fields. `setuptest`, `vehtest` and `airtest` were run with the commands in `AGENTS.md`. An eight-unit mixed air and ground battle gives the same results tick by tick in serial and in parallel. In the anti-aircraft gun test, 56 rounds were fired at aircraft, with 0 repeated firing by squads. `squadtest orders` and `crewtest set` output observation records; they do not prove that all behaviour is correct.
- In Godot at 1280×720, `dev=UiTest scene=input real noback` and `dev=UiTest scene=flow real noback` pass. `dev=LifeTest rounds=3 sec=4 back=1` runs three rounds in a row of loading, starting a battle, changing quality and returning to the menu, with matching terrain, 0 orphan nodes and no global shader warnings. Short tests cannot rule out memory growth over a long time or occasional crashes. Test pictures and logs are in `shots/handoff/` on this machine and are not in the repository.

## Previous comparison of full modern battles

Last time, output was written to a separate directory with `calib battle 'era=ww,w2,c6,c8' 'seed=1,2,3' n=4 out=shots/handoff/lateai/dig1`. Battles are paired by era, map and seed, and all 117 settled. Below are the arithmetic means of the exported table, with arrows from the web version to Godot. The original comparison table is `shots/handoff/lateai/dig1/battle.csv` on this machine.

| Era | Battles | Duration (s) | First casualty (s) | Winner’s losses | Loser’s losses |
|---|---:|---:|---:|---:|---:|
| World War I ww | 36 | 286.5 → 181.6 | 7.6 → 5.5 | 55.6% → 47.1% | 65.4% → 63.4% |
| World War II w2 | 42 | 565.1 → 244.9 | 10.5 → 6.7 | 54.1% → 46.9% | 69.5% → 64.7% |
| Cold War c6 | 21 | 417.9 → 262.1 | 5.0 → 4.4 | 42.3% → 54.5% | 64.1% → 70.9% |
| Cold War c8 | 18 | 682.6 → 482.8 | 17.2 → 15.2 | 44.1% → 57.4% | 64.3% → 64.2% |

All four eras are too fast. In both Cold War groups, the share of artillery casualties fell from 67% and 70% in the web version to about 46% and 45%. The latest data is in [the opening-fire retest](../../handoff/tempo_retest.md) (in Chinese).

## Original handover list (before this round’s checks)

1. **Finish the action logic**. The task briefs are in `brains_briefs.txt`.
   - form: after the line-of-fire fix, the German battery in Langfang seed 2 is knocked down by its own side less often, and it is reasonable for it to keep firing. Next, check by engagement distance how exposed the attackers are, their dispersion and the artillery fire; also look at the melee in Pyongyang and the losses and duration in tyw and in.
   - squad: on Iwo Jima 1, three US mortar units ran out of ammunition before about 218 seconds, and from 300 seconds the numbers on both sides no longer change. Check the anti-tank guns’ field of fire and the early exposure of the attacking infantry. In Berlin 3 the Soviets retreat at 371 seconds. Use `battletrace 柏林 3 60 1205 events compare` (`柏林` is Berlin) to check the firing of German unit 40.
   - veh: 30 aircraft at once, belt changes for machine guns firing at aircraft, and the mutual exclusion of infantry firing the same weapon at air and ground targets have been verified. Continue splitting hits and suppression between main gun and vehicle machine gun, and compare the same-era samples of World War II and the Cold War.
   - ai: full-battle orders, reinforcement and fighting for objectives have been tested. In an eight-sided battle the longest stretch without new casualties is 126 seconds; a second-by-second rerun confirmed that the two armies closed from 284.5 m to 10 m, with 56 firing events in that time. Balance across eras is not adjusted.
2. **Fix graphics differences**: `view_defects.md` has 96 items (16 very obvious, 46 visible, 34 minor), with camera positions and, for most, the cause. Fix them in three groups: sky, terrain and water / vegetation and buildings / soldiers, vehicles and effects. None has been fixed yet. The task briefs are in `view_briefs.txt`. After each fix, compare at least three maps of different styles with `cmp.ps1`.
3. **Calibrate balance**. Run at least 12 `calib battle` battles per era and compare winner’s losses, loser’s losses, duration and causes of casualties with `docs/spec/baseline.md`. Look at duels first (`calib duel`), then full battles. Change only the human factors in `phys/kinds.json`, then rerun `physdbtest fit`. The canister, mortar and explosive shell data in `docs/API.md` comes from early dedicated tests. The average losses in duels with guns are still 4 percentage points higher than in the web version. Some eras have fewer than 12 battle samples, especially `syw` with only 4.
4. **Measure frame rate**: full battles, 2560×1440, quality 2, target above 144 frames; also test 8 sides and ten thousand men. Measured separately before: ten thousand soldiers 6.8 ms, effects .5 ms, 200 vehicles .9 ms.
5. **Play through as a human**: menu → skirmish → deployment → giving orders → battle report; free-for-all 1v1 (different eras), 2v2 and 8 sides. Nobody has ever listened to the sound.
6. **Export and push**: the export templates are installed. `docs/ARCHITECTURE.md` lists the file types to include in the export. `/data` is currently excluded by `.git/info/exclude`. Before pushing, commit it (except `data/local` and `data/phys`) in several parts: less than 2 GB per push and less than 100 MB per file. `phys/` is already in the repository. After pushing, check whether the repository contains any personal information.

Old problems not yet explained: three hangs on exit and two native engine crashes, none of which came back in several dozen later runs. Only three rounds of clean-up checks have been done; long retests are still needed.

## Files in this directory

(“This directory” is `docs/handoff/`. The files below are in Chinese only.)

- `brains_step1_reports.md`: reports on the first step of the four action logic lines (interfaces, what was tested, what is missing)
- `brains_briefs.txt`: task briefs and rules for the action logic (the “four engineers” and “do not touch other people’s files” in it were only for dividing the work at the time)
- `view_reports.md`: reports on seven graphics modules
- `view_defects.md`: graphics differences from the web version in 18 eras
- `view_briefs.txt`: task brief for graphics integration

The web version’s comparison data is in `data/local` (not in the repository): `ref` holds 100 reference images and camera positions, and `stat` holds records of 293 full battles, 381 openings and 4158 duels.
