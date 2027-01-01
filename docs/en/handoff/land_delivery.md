# Warfront land version checks (2026-12-30)

English version of [docs/handoff/land_delivery.md](../../handoff/land_delivery.md). If the two differ, the Chinese file is the current one.

This round covers land battles in 18 eras. Naval battles are left for later. Test logs and pictures are kept in `shots/handoff/` on this machine and are referred to below by relative path. The resources needed to run are in `data/` and `phys/` in the repository. The web comparison data, the old physics tables and the test output of this machine are not released with the repository.

## Windows x64 standalone package

From the directory above the project on this machine, start `releases/Warfront-Windows-x64/Warfront.exe`. To move it, unpack the whole `Warfront-Windows-x64.zip` and keep the PCK, resources and runtime in the same directory. The archive is 1,941,132,852 bytes with 2,617 files. Each entry was unpacked and its SHA-256 calculated; all match the release directory. The 2,420 data and physics files in the release directory were compared one by one with the project, and the hashes are identical.

```text
32A455D5864A538C5BA2DAAC1EB0C6C3179AF6F7D627F582BF869B3DE46ADD8B  Warfront-Windows-x64.zip
```

This machine uses Godot 4.8 .NET. Running `--export-release` directly from the editor caused a native crash. The verified [offline export method](../../../README.en.md#offline-export-for-windows) uses the official release templates already on this machine, PCKPacker and the .NET 10.0.16 runtime. The standalone package has been started on this machine. It has not been tested on another computer or on a clean system. The archive described here is kept on this machine; the repository provides the project, resources and build scripts.

## Motion after explosions

- Before, a standing soldier who was briefly stunned played the falling animation, so he looked as if he had been killed by the blast and then got up. Now ducking, crouching or lying prone is chosen according to the animation set, and gun crews also take cover first while stunned. On recovery the motion continues from the current pose.
- In the simulation, only incapacitated or dead infantry are thrown by explosions. While a body is thrown, the falling animation advances with the flight time, and after a hard landing it holds the last frame of the fall. No lethality was added, and the blast impulse, casualty probability and ammunition parameters were not changed.
- In `phystest`, 8 `blast` checks and 16 `blastman` checks pass. They re-check a second hit after stunning, tracking for 7 seconds after incapacitation, repeated impulses and friendly-fire counting. `dev=FallTest` passes 11 groups of motions and 87,803 checks in both the standalone package and the development version, with different poses, speeds and directions. See `standalone_fall/game.log`.

## Interface, controls and sound

In the standalone window, a World War II El Alamein skirmish was entered directly from the main menu. After deployment the battle was started, the 3rd Sqd, 2nd Pl, Durham Light Infantry was selected, a move order was given with the right mouse button, and its arrival was confirmed. After switching to 4x speed the battle settled by itself in 18 min 22 s. The battle report shows the Germans falling back all along the line and a British win, with 99 British and 106 German casualties. The battle report can return to the main menu.

In the standalone free-for-all screen, the default cross-era 1v1 of the French Army against the Roman Republican army was checked, and a 2v2 of the French and Tang armies against the Roman Republican and British armies. After switching to eight sides, the 66 units and 7,142 men from the army selection page entered Austerlitz. The battle report also counts the command personnel assigned automatically at the start. After the eight-sided battle began, it was handed to the adjutant and settled by itself in 14 min 23 s. The Austrian Army came first, the French Army second and the Tang army third. The battle report lists all eight sides, can go back to the page for changing sides and to the menu, and the game exits normally.

For 1v1 and 2v2 in the standalone version, only army selection and teams were checked; entering battle is covered by the automatic input tests below. No independent evaluation by human players has been done yet.

`playcheck/0.log` records another round of automatic input tests. Selecting units, moving, attacking, orders while paused, three speed-up levels, reviewing the battle report and returning to the main menu all pass. That test triggers a rout on purpose. For the free-for-all, real unit types were also used to test the menus, rules, participating sides and clean-up of a cross-era 1v1, 2v2 teams and an eight-sided battle. After the tests there were 0 orphan nodes on exit. After 5 missing transport helicopter entries were added, the check of unit descriptions covers 1,086 items.

Four 6-second mixes of muskets, tanks, bows and arrows, and barrages were listened to. The checks of 317 sound clips pass, and none of the four mixes clipped. A machine gun played for 6 seconds without gaps, with a peak of 0.90. High-density fire drops some low-priority sound sources. See `testagain/0.log` and `qa/1.log`.

## Graphics and stability

Using `cmp.ps1`, pictures were retaken era by era, covering 100 web reference images from 18 eras. The 96 items of [the original list](../../handoff/view_defects.md) are recorded separately under [sky, terrain and water](../../handoff/view_land.md), [vegetation and buildings](../../handoff/view_town.md), [troops and effects](../../handoff/view_army.md) and [main line and stability](../../handoff/view_main.md) (all in Chinese). The review includes items that were changed, that could not be reproduced and that still differ. Differences remain in close-range weapon clipping and seams in clothing and armour, light and shade in dense woods, some ground textures and moving water ripples. It cannot be concluded from this that every item of the graphics reaches the web version.

Coordinates for coinciding tree centres, tree avoidance at the start and the vegetation survey shots were corrected. After the native crash on changing maps was reproduced, 22 places that upload meshes were brought under a single lock, and the lifetime of the arrays was extended. `dev=LifeTest rounds=10 sec=3 back=1` at 1280×720 passes 10 rounds in a row of starting a battle, switching quality and returning to the menu, with 0 orphan nodes in each round. In 3 rounds the displayed terrain was slightly behind the simulation when paused. There was no further crash in the ten rounds.

The standalone version also ran `dev=LifeTest rounds=10 sec=3 sides=8 back=1`, 10 rounds in a row of an eight-sided battle, artillery fire, switching quality and returning. The results are in `standalone_life8/game.log`. After clean-up in each round there were 32 scene nodes and 0 orphan nodes, and the exit code was 0. In 4 rounds the terrain display was slightly behind when paused. The longest frame during battle was 19 ms, loading took 334 ms and switching quality 154 ms. This was a short stress test of changing maps, and it still cannot rule out occasional problems in long runs.

## Frame rate

RTX 5070 Ti, actual render viewport 2560×1440, quality 2, vertical sync off. Frame times in the table are in milliseconds, and the number of men is taken at the start. The first five rows were measured for 6 seconds each; the last row ran from the start of battle to natural settlement. Only runs whose log shows the correct viewport are used. Frame rates measured from a fixed camera do not represent all maps, cameras and speeds.

| Scene | Men | Average frames/s | Median frame time | P95 | P99 | Log |
| --- | ---: | ---: | ---: | ---: | ---: | --- |
| Austerlitz | 2,892 | 234 | 4.23 | 4.68 | 5.41 | q2/0.log |
| Berlin | 309 | 263 | 3.76 | 4.33 | 6.95 | q2/1.log |
| Austerlitz, eight sides | 5,128 | 246 | 4.05 | 4.46 | 4.89 | q2/2.log |
| Austerlitz, two sides | 4,796 | 228 | 4.34 | 4.82 | 5.27 | q2/3.log |
| Austerlitz, eight sides, ten thousand men | 11,890 | 169 | 5.90 | 6.52 | 7.02 | q2mass/0.log |
| Berlin, full battle | 309 | 210 | 4.79 | 6.17 | 7.06 | q2full/0.log |

The full battle is 267 seconds and 56,008 frames, and the largest frame interval reported by the engine is 128.8 ms. The percentiles in the table come from the measured time between adjacent samples, which is sampled differently from the frame interval passed in by the engine. CPU tests were also running in the background. Every run averages over 144 frames, but there are still occasional stutters. To retest the full battle, run the commands below on this machine.

```powershell
. D:\Claude\tools\env.ps1
& D:\Claude\tools\g.ps1 -Dir D:\Claude\Test1-Godot -Solo -Res 2560x1440 -Sec 1350 map=柏林 'side=xr:w2,xd:w2' 'cam=-30,55,100' 'look=0,3,0' q=2 viewport=2560x1440 wait=1 bench=full
```

(`柏林` is Berlin.)

## Combat, balance and regression

[The same-era duel and battle statistics](land_balance.md) list 4,158 duels, 293 battles paired with the web version and 38 added battles. Each of the 18 eras has at least 12. Only the aiming and reloading of personnel in World War I, World War II and the 1960s Cold War were changed. In both paired Langfang seeds the Germans hold. Across eras only rules and actions were checked. World War II battles are still about 42% shorter than in the web version, the share of artillery casualties in the Cold War is low, and the southern win rate in the late Qing samples is high.

The following tests are detailed in `cal_final/`. The Debug build of the game and the Release build of the command-line tools both compile with 0 warnings and 0 errors.

- 546 physics checks and 77,107 physics data checks pass. After running `physdbtest fit`, the fitted files have no new changes. 11 tree avoidance checks and 22 formation checks pass.
- 76,200 terrain points across 127 maps match. Of 50,800 lines of sight, 181 differ, all on ancient maps whose rules were changed; all 15,600 on trench maps match.
- `presstest` once exceeded its time limit while other jobs ran in parallel. Retested on its own, it passes entirely. A dense collision of 10,032 men on multiple threads takes a median of 1.59 ms per tick, with a P95 of 2.10 ms.
- Tests of deployment, old artillery, the first shots of 121 types of gun crew, fall-of-shot observation, vehicles, aviation, building destruction, pathfinding, cover, entering buildings, vision and data pass. `aitest det real=1` ran three groups of real troops for 5 minutes each, and the serial run and two parallel runs gave the same results.
