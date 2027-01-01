# Hull destruction and the unified version retest

English version of [docs/handoff/naval_structure.md](../../handoff/naval_structure.md). If the two differ, the Chinese file is the current one.

## This unified version, 2026-12-31

### Ironclads closing with the enemy and loading

The comparison is with release package `2f6cc07`. Both sides were commanded automatically by the game, seeds 1 to 32, one ship each. Each cell is the median of 32 games. Time runs from the start to the beginning of sinking, and hits are the cumulative hits scored by Warrior, rigging included. Each version ran 192 games, and in all of them the Qing ship was first to start sinking. In the last columns each ship counts as breaking at most once per game. A ship may fill and sink before it breaks.

| Opponent | Starting distance | Old version, seconds | This version, seconds | Old version, hits | This version, hits | Old version, broke in two | This version, broke in two |
|---|---:|---:|---:|---:|---:|---:|---:|
| Hongdan junk | 2,700 m | 852 | 609 | 27 | 11 | 10 | 8 |
| Mi-boat junk | 2,700 m | 812 | 550 | 17 | 5.5 | 4 | 1 |
| Fast crab | 2,700 m | 651 | 457 | 4 | 1 | 7 | 26 |
| Hongdan junk | 700 m | 371 | 193 | 32 | 13.5 | 15 | 7 |
| Mi-boat junk | 700 m | 312 | 195 | 19 | 12 | 6 | 11 |
| Fast crab | 700 m | 266 | 155 | 2.5 | 2 | 18 | 28 |

The web version was loaded directly from the original on this machine: Hampton Roads weather, 2,700 m, 32 games each. Converted back from double-speed timing by the project’s convention, it took about 705 seconds for the hongdan junk, 594 for the mi-boat junk and 386 for the fast crab. The two engines differ in map, deployment, random numbers and hit calculation, so only the order of magnitude is compared. Against the fast crab, the median time to the first hit in the Godot version is about 453 seconds, so closing is still slow. In the web version all 476 hull hits on the hongdan junk were explosive shells, with another 68 hits on the rigging.

- Steam ships whose main armament is on the broadside turn early, according to speed, turning radius and rudder lag. Lead ships and single ships that have left the formation can both use this rule. Against small craft they have identified, they close in according to freeboard and aiming error. In the long-range hongdan junk group, the median time for Warrior to fire its tenth shot moved from about 590 seconds to 409.
- The 68-pounder smoothbore and the 110- and 40-pounder Armstrong guns are loaded with shell by default. A first round already in the gun still has to be fired before ammunition is chosen by order and target. Automatic choice estimates the work left in both sides of the ship from plank thickness, angle and penetration of wood. Real hits are still resolved layer by layer.
- The original 68-pounder hollow shell used a general template that burst 1.5 seconds after going through a plank, and it often flew out of the far side. It is now modelled as a British naval spherical shell with a percussion fuze, based on [British Smooth-Bore Artillery, fig. 227](https://www.scribd.com/document/291071872/British-Smooth-Bore-Artillery) and the [history of fuzes in the Text Book of Ammunition](https://rnzaoc.com/wp-content/uploads/2018/08/textbook-of-ammunition-1936.pdf#page=376). The reaction time borrows the project’s estimate for percussion shells of the same period. The bursting charge, round shot and the templates of other hollow shells are unchanged. No damage was added by ship name, era or side.

### Carrier aircraft and markers

Attack aircraft that flew inside minimum range used to break away. Now they open the distance, form up and come in again, and check the target’s state once more before launch. When no target has been found at long range, scouts are no longer held back by the minimum size for a whole strike. A flight with nothing to attack waits in orbit round its carrier. A missile is visible to its own side from the first frame after it leaves the rail. Real contact and a suitable anti-ship load are still needed, and missiles can fail or miss.

Starting at 5 km, Nimitz, Kitty Hawk, Invincible and Ark Royal used to fire no missiles at all at a pentekonter; in the retest they fired 8, 8, 4 and 8. For the Invincible class starting at 48 km, the target was found at 261 seconds and fired on at 345, and 2 of 4 missiles hit. Manual launches, retasking in the air, stale contact reports, submerging, striking colours and change of ownership were also tested.

The main naval view marks air-to-air and anti-ship missiles launched by carrier aircraft, following the visibility of each missile. Ship-launched anti-air missiles keep their original rules. Land battles cover all 28 guided missile types, and markers on enemy missiles follow the visibility of the unit that fired them. Unguided rockets are not marked. The interface check used paused snapshots: 28, 29 and 0 markers on land, 4 and 2 at sea. The cover preview now uses the real standing positions, so altitude is no longer added twice. Ten standing positions each were tested in a wood on high ground, in a trench and on the first floor of a building.

### Dragon II and vehicle feedback in land battles

As the player asked, the mechanised infantry squad and the separate missile team carry Dragon II in the whole 1981–1989 period, including the earlier scenarios. The key drg is kept, matching KIND, ARM and MSL in data/db/game.json. If the tables are generated again from the web version, this difference has to be kept. Re-equipping everyone at once is this game’s choice of period. The [US Government Accountability Office’s account of the programme’s history](https://www.gao.gov/assets/nsiad-92-170.pdf) records that the US Army adopted the improved version in 1985. The size of the improvement in the [model data](https://man.fas.org/dod-101/sys/land/docs/m47-dragon.htm) is used for the game estimate; figures for the later extended-range version are not used.

Earlier local damage is used only when the part, point of impact and direction coincide. Each vehicle keeps up to 14 places, and they turn with the turret. External fittings can also be damaged without penetration. A bug where the appearance code took the part number for an ammunition type was fixed. For a selected friendly vehicle, recent hits, penetrations and equipment damage are shown. In 12 in-game tests against a stationary T-72, 16 of 35 rounds hit the front and 8 penetrated; 9 vehicles had damaged external fittings and 7 left the fight. Leaving the fight includes outcomes such as being disabled and must not be counted as magazine explosions.

### Distant view in land battles

- For turned earth, field ridges and trampling marks, texture levels are now chosen by the area of ground each pixel covers. Ridge lines fade by continuous derivatives of the ground coordinates. Land colour grading uses a fixed screen dither, limited to one grey level. Shadows have about 8% of overlap at the cascade boundaries. Naval colour grading keeps its original logic.
- The Windows export packages from before and after the fix were run on the same machine. Each set had 4 camera positions with 12 frames each, and the first two frames did not count. They were taken in sequence with the main program’s tour and gap=2. The mean absolute difference between neighbouring JPEGs was taken on (R+2G+B)/4 of the 8-bit channels, with 150 pixels cut from the left and right edges each, 100 from the top and 60 from the bottom. Moving pictures differ anyway, so this value is only for comparing before and after.
- m059, 1280×720, paused, four overhead distances: with the camera still, the frame difference in the sampled area fell from 1.24–1.32 to 0. m100, 1600×900, default scroll-wheel angle, at 390, 495, 550 and 620 m: from 1.13–1.16 to 0–0.0024. m059, 1600×900, fixed 60-frame time step, battle running: at 620 m with the camera still, from 1.285 to 0.187; while panning, from 1.608 to 1.216. Not every combination of map, graphics card and quality level was covered.

### Wrecks in land battles

Wrecks are not removed after a time limit. Before, an enemy vehicle that had left the fight no longer entered reconnaissance and disappeared when its four-second memory ran out. Now the first sighting still has to pass the distance and line-of-sight checks. A wreck that has been found is shared with allies and kept until the end of the game. Wrecks do not take part in the fighting, take up no place among the surviving vehicles and do not enter the AI’s list of contacts. They still block vehicles and trajectories and give cover to infantry.

- A vehicle snapshot keeps the moments of burning and of the turret being thrown off. Burning, blackened after the fire and turret thrown are shown separately, and an ordinary abandoned vehicle with no fire no longer sets off an explosion effect. The mesh bounds include a turret that landed away from the hull.
- `vehtest wreck` covers four vehicles leaving the fight, shared allied vision, wrecks that stay after the view turns away, delayed magazine explosions and fires going out, and 256 abandoned T-34s in two batches. The latter ran for 36,000 simulation steps, and after 30 minutes each of the 256 wrecks had its own record. There is also a test in which live rounds destroy a column of vehicles.
- The picture was rechecked with `dev=RigDrive map=m000 q=2 nomen=1 act=t72/ru8:stop,t72/ru8:dead,t72/ru8:cool,t72/ru8:toss h=.75 at=3600 step=.025 wait=36 cols=4 gap=11 cam=1,11,35 look=0,1,0`. It builds a snapshot one game hour later directly, and checks that the wrecks are restored when the vehicles are seen for the first time.

### Commands for this retest

```powershell
dotnet build bench/Bench.csproj -c Release
$bench = 'bench/bin/Release/net10.0/Bench.dll'
foreach ($ship in 'qb_hon','qb_mi','qb_kua') {
    foreach ($d in 2700,700) {
        dotnet $bench seaharmtest duel "side=bc:in=bc_war*1,qb:in=$ship*1" "sep=$d" n=32
    }
}
dotnet $bench seaharmtest wood oak impact roof iron steel
dotnet $bench seagunstest shell
dotnet $bench seaairtest surface heli wing cmd rule
dotnet $bench physdbtest
dotnet $bench vehtest armor msl pen same wreck
dotnet $bench sighttest
```

The development scenes are `dev=SeaUiTest scene=missiles`, `dev=UiTest scene=missiles real=1` and `dev=UiTest scene=cover real=1`. Each can take `out=现有截图目录` (an existing screenshot directory).

## Comparison with the early version

The early version used `af83460` for comparison. The game keeps the existing data for shells, bursting charges, plate thickness, displacement and sea state. The physical models are engineering approximations. No damage factor was added to ships by nation, era or result.

## What happens after a hit

- Round shot and AP shells that have not burst go through plating along their trajectory. For wooden ships the remaining strength is worked out from plank thickness, joints, frames, continuous decks and the keel at the point of impact. Round shot stuck in the planking damages it; if it did not go through, no water comes in directly.
- Several hits on one section and hits spread over the ship have different effects. When the load-bearing parts between both sides are all broken, the ship can break into several sections in one step, with at most three breaks. Breaks are decided by comparing the bending moments from waves and flooding with the strength left at each section.
- For explosive shells, the forces on the two sides are worked out separately from fuze, point of burst and distance, and an explosion outside the hull no longer directly sets off the magazine inside. Explosions outside, inside, on deck and under water are resolved separately. Long holes are divided among the compartments affected, and the parts above and below the water let water in separately.
- Iron hulls, steel hulls and composite construction record local losses in the load-bearing sections. Each section is checked separately for a break, so heavy damage at the ends of a ship no longer hides a failure amidships. The sides and bottom keep up to 48 clear through-holes, and later shells passing through an old hole still have to be checked against the compartment and the far side. Nearly round holes only have the area taken off when one is wholly inside another; partly overlapping holes are not merged exactly.
- Breaking, foundering and floating are told apart. A wooden ship that is nearly full, short of reserve buoyancy or whose freeboard stays close to zero loses its fighting power, but the wreck can go on floating. In glancing collisions the contact impulse is worked out from longitudinal and transverse inverse mass, and tangential friction uses its own lever arm.
- When fire control estimates that several kinds of ammunition all reach the maximum effect, the effective charge that bursts directly on impact is preferred. Manual choice of ammunition, rounds already in the gun and the time needed to change are kept.
- The distant view still draws each section at its real break, and the smoke outlet moves with a supported funnel. When a funnel loses its support, the casing and outlet fall together. Superstructure on screen follows its damaged state; debris has no collision simulation of its own.

## How to retest

Build `bench/Bench.csproj` in the repository root and run with the data of each working directory itself.

```powershell
dotnet build bench/Bench.csproj -c Release
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench seaharmtest audit out=impact.tsv
dotnet $bench seaharmtest impact wood roof iron steel
dotnet $bench seagunstest shell
dotnet $bench seaharmtest raid 'side=bc:in=bc_war*1,qb:in=qb_kua*1' seed=3 sep=400 min=15 hour=12
dotnet $bench seaharmtest raid 'side=wb:ww=wb_qe*1,my:bz=my_tri*1' seed=1 sep=400 min=15 hour=12
dotnet $bench guntest mg
dotnet $bench airtest area
```

There were 8,574 test firings. The full ship table has 293 wooden ship types, 3 reed boats, 11 iron-hulled, 1 composite and 270 steel. For each type six kinds of shell, one aircraft bomb and one underwater explosion were tested. In addition, for each material one type of middling displacement was tested with 695 ammunition types and 95 underwater weapons. This includes 655 ammunition types used by 316 naval guns; rocket-assisted torpedoes are resolved as the torpedoes they really carry. Each test used a new ship and recorded, for the first second, collisions, holes, explosions resolved inside or close to the hull, broken planks, breaks, hole area and flooding. The tests check whether events happen and whether the values are valid; they do not run every combination of every ammunition type and every ship.

Below are the numbers of ship types that broke after one blow at a fixed target point; the total is 578 in every case. The target point of each type changes with length, freeboard and beam, and neither penetration nor bursting was forced. These numbers must not be taken as the chance of breaking in battle.

| Test | Old version | This version |
|---|---:|---:|
| 24-pounder round shot | 1 | 2 |
| 68-pounder round shot | 3 | 28 |
| 110-pounder round shot | 1 | 22 |
| 110-pounder explosive shell | 43 | 53 |
| 12-inch AP | 83 | 129 |
| 15-inch HE | 193 | 218 |
| Aircraft bomb bm_250j | 37 | 43 |
| Explosion under the keel | 280 | 311 |

After three 68-pounder shot in the same section, the weakest section of the fast crab kept 17.7% of its strength; after three shot spread over the ship, 45.9%. A thick-planked third rate still kept 78.0% after three in the same section. In one test of HE inside the hull, a pentekonter had three breaks in the same step.

## Observations in battle

With free-for-all deployment and automatic fire control, default distances, seeds 1 to 8, each game at most 1,800 seconds. The table counts only games in which the opponent’s first ship really broke, and a game with three breaks counts once. The bronze group has three ship types each from Egypt, Mycenae and the Hittites.

| Match | Games | Old version, broke in two | This version, broke in two | This version, games won by the attacker |
|---|---:|---:|---:|---:|
| Warrior class against fast crab | 8 | 7 | 1 | 8 |
| Warrior class against mi-boat junk | 8 | 0 | 1 | 8 |
| Warrior class against hongdan junk | 8 | 0 | 2 | 8 |
| Warrior class against merchant-funded steamer | 8 | 0 | 0 | 7 |
| Dreadnought type against nine Bronze Age ships | 72 | 21 | 41 | 72 |
| Queen Elizabeth class against the same group | 72 | 40 | 54 | 72 |

The fast crab used to fight on after filling with water, until more shells broke it. Total hits in this group fell from 99 to 27, and seven ships foundered first. In the old version, hongdan junks took 552 hits and all eight games still ran out of time; in this version, with 208 hits, all eight ships went into the sinking state. One type was also picked from each of all 18 eras, with both attacking ships run for four seeds each, 144 games in all. In the first 12 eras, games in which Warrior class broke the opponent went from 2/48 to 12/48, and for the Dreadnought type from 11/48 to 24/48.

## Land battles and the picture

Machine guns in land battles have unlimited spare belts, while belt changes, firing intervals, crew action and damage are kept. The Bofors gun and two automatic grenade launchers, which share the burst-fire code, still have a limit on total ammunition. Fixed-wing aircraft can attack empty ground by clicking on it or by pressing B and dragging a circle; V is still for patrol. Searching for enemies inside the circle and the real points of impact are different things, and flight manoeuvres and dispersion can still take an aircraft off the dragged direction or put bombs outside the circle. The area order for carrier aircraft in naval battles is unchanged. Blood on soldiers, sailors, the ground and hit particles was removed; mud, footprints, scorch marks, casualties and trajectories are kept.

## Friendly ships give way early

The comparison is with `42f734e`. The pilot routine used to run every two seconds and look up to four minutes ahead, but when following the formation it lowered the weight of distant friendly ships all round. When both were hurrying to their places in the formation, who should give way first no longer counted. Another error was that the heading of a friendly ship was estimated from its ordered rudder, which underestimated the time from an engine order or counter-rudder to the ship’s response.

- When following the formation, the order of giving way is now also decided by relative bearing, displacement and ability to manoeuvre. Each ship type is limited as usual by wind, waves, power and damage. At close range everyone has to avoid; boarding and ramming attacks are kept.
- Up to 16 nearby ships from the whole naval battle are projected, and a friendly ship’s heading is interpolated at the time of closest approach. When a powered ship meets a friendly ship, current revolutions, rudder angle, power, drag and drift are used to estimate how both will turn and slow down, and the distance they will still close before the next decision is added. The projection step is at most four seconds; real sailing still uses the original step and forces. Oared and sailing ships, and friendly ships going astern or out of action, keep the simple projection.
- The opening position of the flagship’s escorts and the following order use the same axes. When following, stopping comes before catching up. The experiment did not change the collision impulse, damage, trigger speed or test limits.
- In the test scene a carrier at 24 kn and a destroyer at 28 kn were set to meet after 60 seconds. The original version collided in both directions. In the new version, from both directions, avoiding action starts within the first 30 seconds and the two ships pass within 150 seconds. In the World War II scene, the distance between the centres of a Dunkerque-class and an Algérie-type ship at 60 seconds went from 82 m to 302 m. In the Cold War scene, the distance between an Audacious-class and a Tiger-class ship at 104 seconds went from 134 m to 360 m.

The test restores each ship’s side at the moment of collision from the record of captures at every step. The old method looked back from the final sides; it counted enemy ships captured later as friendly and could miss friendly ships of earlier on. Both versions were retested with the same test program. Each ship ran for ten minutes, and a heavy collision means a relative normal speed above 2 m/s. Contacts are counted as events, so the same pair of ships can count several times.

| Count | Original version, friendly collisions | New version, friendly collisions | Original version, heavy collisions | New version, heavy collisions |
|---|---:|---:|---:|---:|
| 1,424 ships, at the moment of collision | 62 | 15 | 21 | 0 |
| 1,424 ships, looked back from the end | 74 | 34 | 23 | 4 |
| Three sets of seeds, 4,272 ships, at the moment of collision | 209 | 40 | 76 | 0 |
| Three sets of seeds, 4,272 ships, looked back from the end | 243 | 88 | 79 | 8 |

Over the three sets of seeds there were also 5 collisions between crippled drifting friendly ships and 4 cases of drifting onto shallows. 7,648 sailing checks passed in all. The default group’s 34, looked back from the end, is still above the limit of 28. In the separate channel test of 720 ships there was still one collision. In battle, ships may still collide because of sharp turns, damage or narrow channels.

```powershell
dotnet $bench seamovetest
dotnet $bench seamovetest fleet seeds=3
dotnet $bench seamovetest fleet 'pair=w2,w2_0,29,36,33,90,10'
dotnet $bench seamovetest fleet 'pair=c6,c6_0,20,33,35,140,10'
```

## Clearing the list in a skirmish

When a column is cleared in a land battle, the new list is written back to the skirmish settings first and then the screen is refreshed. The naval chart preview keeps empty fleets. Both tell a first opening apart from a list the player cleared on purpose, so swapping places, saving and opening the same settings again no longer fill it up. Clearing one side does not affect the other, and choosing a preset again fills the force. Changing era, choosing a different nation for your side or using historical sides still redistributes forces by the original rules.

The interface retest uses `dev=UiTest scene=clear out=截图目录` (截图目录 is the screenshot directory), with saved data kept in memory. It clicks clear, swap sides, start, add one and presets in the left and right columns of both the land and naval pages, and checks that the list and the saved data match after the page is reopened. For the naval preview and empty lists, `dotnet $bench seauitexttest saves` can also be run.

## Side planking of wooden ships and abandoning ship

This round uses the close-up of the hongdan junk at `6d76c0d` for comparison.

- Single-shot holes, internal explosions, neighbouring planks falling in and collisions are reported separately. The extent of cracking includes wood still hanging on the ship. On screen, the gap is drawn smaller to match the effective open area, with dark cracks and short splinters kept along the plank seams. When a whole patch falls away, the centre of gravity of the wood lost this time is used, and the original shot holes are kept.
- A gap in the side cuts only the outer skin of that side and keeps decks, bulkheads and gun carriages. Close up, the broken edge is estimated from the line of sight and the local plank thickness. At medium quality and above, close views add three-dimensional frames and broken stumps, using the real frame spacing and width. The position of broken frames is estimated close by, from the number in the event. Each ship has at most 48 sections, and multi-hulls and ships without frames are not drawn this way. An explosion is still approximated by one weighted centre and area per side, so it cannot restore every fallen plank piece by piece.
- In 8,574 test firings over 578 ship types, after the planking-collapse event was sent separately, 484 firings had 641 new events in all, and the recorded hole area, flooding, breaks and crew losses were all unchanged.
- After abandoning ship or setting a fire ship alight, lifeboats are no longer created or rowed away. Small boats taking part in the battle stay as they are. Men who abandon ship go straight into the water and can still be rescued or captured. Without the protection of a boat, delayed rescue may increase casualties. The number of swimmer models on screen is limited by quality level and load, but every group is still counted in the background.

## Carrier fixed-wing aircraft forming up

Before setting out, the lead aircraft waits near the carrier for the following aircraft to climb. Measured from the formation position, propeller aircraft must be within 160 m horizontally and 75 m in height, and jets within 330 m and 110 m. The flight sets out once several aircraft have met this for three seconds in a row. The lead of an air patrol is not replaced when new aircraft leave the ship or the order of the data changes. On passage the formation first slows down, and if it is badly stretched it orbits on the spot to close up. An aircraft that has been left behind too long returns on its own. If the deck stops launching for a long time, the places of aircraft that have not started their take-off run are withdrawn.

Aircraft of one flight turn into the attack run from the lead’s position, and after entering it each one aims and releases by its own distance to the target, speed and height. On patrol and when turning back low down, the margin for levelling out is considered, and after a dive-bombing attack the aircraft first pulls up on its current heading and then turns. Air combat, breaking away, single-aircraft scouting and returning may split up.

| Fixed case | Old algorithm, aircraft patrolling at departure | New version, aircraft patrolling at departure | Old algorithm, greatest distance | New version, greatest distance |
| --- | ---: | ---: | ---: | ---: |
| Shokaku, 9 attack aircraft | 8 | 9 | 6,458 m | 302 m |
| Nimitz, 6 attack aircraft | 5 | 6 | 5,779 m | 292 m |
| Nimitz, 12 patrol aircraft | 5 | 12 | 42,645 m | 520 m |

Distances are worked out from the three-dimensional positions of the aircraft at the same moment, from the formation’s departure until it enters the attack run or the patrol test ends. In the attack cases the target ship did not fire back or take damage, all 15 aircraft dropped their bombs, and watching went on until 30 seconds after the last aircraft had dropped. A fourth case closed the deck at 225.9 seconds and made the lead drop out with its fuel cut; the other two aircraft set out at 409.8 seconds and reached the patrol area at 554.6. None of the four flew into the sea. These results are measured under fixed conditions and cannot be used as an upper limit on distance in every situation.

```powershell
dotnet $bench seaairtest wing all
dotnet $bench seagunstest water board three prize heart odd
dotnet $bench seaharmtest wood oak impact roof iron steel
```

## Not up to target yet

- Amazon class firing on the Krivak class at 6 km: hit rate 25.63%, against 25.42% in the original version; both are over the test limit of 25%. The test limit and shell data were not changed. (2027-01-01: 22.6% after changing to 16 battles; see `naval.md`.)
- The rendering check of the full ship table covers 24,276 standing positions. Parts left hanging in the air after the superstructure had completely collapsed fell from 12 to 0. 13 ship types still lack enough standing positions at the ship’s side when abandoning ship.
