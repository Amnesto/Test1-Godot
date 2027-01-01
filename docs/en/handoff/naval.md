# Naval battles

English version of [docs/handoff/naval.md](../../handoff/naval.md). If the two differ, the Chinese file is the current one.

For this round’s retest of the full ship list, the free-for-all comparison, land battle controls and the items still below target, see [Hull destruction and the unified version retest](naval_structure.md). The test record of the original version is kept below.

31 December 2026. All numbers were measured on a computer with a 16-thread processor and an RTX 5070 Ti.

## What is in it

- 18 eras and 578 ship types. Naval and land battles share one set of physics and one set of free-for-all settings (1v1, 2 to 8 sides, teams, across eras).
- Propulsion by oar, sail, steam and gas turbine; shallows, coasts, harbours, wind and waves; flooding, list, capsizing, fire, magazine explosions, falling masts.
- Bows, stone-throwers, fire pots, broadside guns, turrets, torpedoes, depth charges, mines, missiles, CIWS, carrier aircraft, submarines; ramming, boarding, striking colours, capture.
- All 101 charts of the web version are there, plus free-for-alls that can be put together freely. In a skirmish, choose “Cape Trafalgar” and press “Use historical sides” to edit the British, French and Spanish fleets separately. The old fixed roster is used only for comparison with historical samples.
- The main menu has only “Skirmish” and “Free-for-all”. Land or naval is chosen next to the title after going in, and the era, nation and difficulty carry over when switching.
- Damage to wooden ships is worked out from real planks, frames and keel: see “How wooden ships are destroyed” below.

## Balance

With the same charts and opponents as the web version, four numbers were compared for each era (the losses, sinkings, captures and so on of each side), 72 in all. 63 of them are within 15 percentage points of the web version. The larger differences are:

- Bronze Age and Iron Age: in fights within the era, small boats rarely sink and more are captured. Ships of that time fought each other with bows and boarding. The Bronze Age had no rams, and hulls could not really be broken anyway. Adding real planks did not change this (0% sunk, against 22% to 24% in the web version).
- High and late Middle Ages: the spread of losses differs from the web version.
- Napoleonic era: about 18 percentage points fewer sinkings than in the web version.
- American Civil War: the side with smaller ships is about 18 percentage points too strong.

After real planks were added, old and new were compared with two sets of seeds (the eight eras with wooden ships, from bronze to the industrial age). Relative strength within each era stayed within the margin of error.

All 171 combinations of eras and 360 random mixed battles across eras ran to the end without errors.

## Flight decks, hangars and lifts

The web version uses a fixed time with flying stopped and a fixed share of hangar losses; see [section 10 of the World War II rules](../../spec/naval/rules_ww.md). The Godot version follows the trajectory and checks the flight deck, the hangar floor and the lower horizontal armour in turn. The island, gun mounts and lifts also stop bombs. When a bomb goes off on a lower level, the blast can only travel outward through bulkheads that have been broken open. Holes, clearing time, aircraft lost on deck and compartment fires are recorded separately. Once a deck has split, a bomb can go in again at the same place; once the plates are repaired it stops bombs again.

The test point was 2 m across and 20 m along in hull coordinates, and the same in-game 1000 lb general-purpose bomb was dropped from above. The results only describe this position, bomb type and striking speed, and do not stand for every hit on that ship.

| Ship type | Top layer / hangar floor / inner layer, mm | What happened on deck |
| --- | --- | --- |
| Illustrious class | 76 / 10.5 / 76 | Stopped it; scorch mark left, deck to be cleared |
| Essex class | 12.7 / 64 / 38 | Hole of about 9.9 m, runway blocked |
| Shokaku class | 12.3 / 10.8 / 105 | Hole of about 10 m, runway blocked |
| Nimitz class | 64 / 14.4 / 14.4 | Stopped it; scorch mark left, deck to be cleared |

- Aircraft on deck are checked by position, size with wings folded and the reach of the blast. Aircraft in the hangar are stock, and losses are estimated from the hangar area affected. Holes in the runway are repaired first, and plating work pauses while there is a serious fire. When a hole is near the edge, the part of the deck that is not blocked can still be used.
- The weather deck of an ordinary steel ship can be torn open, and sea water enters the matching compartment according to the position of the hole and the attitude of the ship. In a still-water test of the Fletcher class, a hole high up did not leak. When the waterline was raised to half a metre above the deck, the damaged ship took in about 11 t of water and the intact ship about 2.8 t.
- The lift platforms and runway lines of old ship packages are cut out at load time; the platform, shadow, aircraft and collision use the same travel. Lift wells are chosen by the clear space with wings folded. In the old packages, the eight lifts of four British carrier types have the net model length made up when every well is too short, and the shaft goes through the fixed decks it passes, following the travel in the ship package. The original carrier packages are unchanged. A hole in the deck makes that platform stop moving aircraft.
- Holes and failed seams are both game approximations. A flight deck keeps up to 32 active scars at once, and an ordinary steel ship up to 24 deck holes. On screen the outline has rough edges, while collision is approximated by a round hole. The hangar is a single compartment, so the exact parking place of each waiting aircraft cannot be followed.

`seaharmtest carrier roof` checks the layers, repeated hits, duds, parked aircraft, real launches after plating, lift platform rays and water coming in through the deck. The 40 lifts of 16 ship types were each tested at 9 points, flush, half way and at the bottom, 1080 rays in all. Use `dev=SeaShipView find=deckhit side=xu:w2=xu_ess,xj:w2=xj_sho pics=deck,2.6,57,38 more=2 pause=1` to look at the deck, and `dev=SeaLiftTest side=xu:w2=xu_ess,xj:w2=xj_sho out=shots/lift.png` to photograph the bottom of the well, half way and flush.

## How wooden ships are destroyed

When heavy round shot goes through a wooden ship, broken planks, broken frames and seam damage are worked out separately for the place hit. After a break, surviving crew, fires and smoke drift with their own sections of the ship. The Passaic class also got back the 11-inch gun that was missing from the original ship table. Its two guns share the turret and its training, and each has its own crew, ammunition, loading and elevation. Use `dev=SeaShipView find=broken side=bc:in=bc_war*1,my:bz=my_pen*1 max=500 seed=76 sep=400 more=14 pause=1 pics=it,-1.31,25,36` to watch a Warrior break a pentekonter in two in battle.

Each wooden ship is divided into eight strakes of planking on each side and up to forty sections, with plank thickness, frame spacing and joints set by the building methods of the time. A piece broken by a shell, a ram or an explosion no longer carries load. The hull is worked out as one beam; where it can no longer hold, it breaks, into at most four pieces. Wood floats, so pieces that have broken off or filled with water drift on the surface. The specification is in [wood.md](../../spec/naval/wood.md). Measured:

| Attack | Result |
| --- | --- |
| 24-pounder shot at a fifty-oared warship, one every 15 seconds | Out of action after a median of 14 |
| 24-pounder shot at a fifty-oared warship, one every 0.4 seconds | Median 34; broke in all twelve runs |
| 32-pounder shot at an Egyptian great lion-prow ship, one every 0.4 seconds | Median 55; broke in all twelve runs |
| 40 shots at a 74-gun ship of the Napoleonic era | Does not break; 99% of the hull is left |
| Two 100-gun ships against eight great lion-prow ships, from 400 m | All filled in 14 minutes, each after 19 to 66 hits |
| A trireme rams another trireme head-on at 8 kn | A hole of 0.95 m², filled in under a minute |
| A destroyer at 30 kn hits a trireme | Cut in two |

`seaharmtest wood` is the check for this group; `seaharmtest volley / timber / ram / raid` are the tools for measuring the numbers, with their parameters in `bench/SeaHarmTest.Wood.cs`. To look at it on screen use `dev=SeaShipView find=torn|broken [snap=第几条船,断在哪] pics=hole:0,…` (the `snap` values are the number of the ship and where it breaks).

## Speed

At 2560×1421 and quality level 2:

| Scene | Per frame | Frame rate |
| --- | --- | --- |
| World War II, 23 ships on both sides | 3.1 ms | 322 |
| Eight sides from eight eras, 73 ships | 2.7 ms | 370 |

With eight sides and 73 ships, running at 5, 10 and 30 times speed (the naval speed steps are 1, 5, 10, 20 and 30) stays at about 350 frames per second, and the slowest frame took 6.8 ms. When the camera jumps from ship to ship without a break in the test scene, a frame of 20 to 48 ms turns up now and then. Part of that is garbage collection; the cause of the rest was not found.

## Not finished yet

- Modern fleets crowd together when they withdraw. Running 1424 ships for 10 minutes each, this retest counted 66 collisions between friendly ships, 20 of them heavy. The old version on the same machine had 81 and 27.
- Hit rate of the Amazon-class frigate’s 4.5-inch gun at 6 km: 25.4% to 25.6% over only 3 battles, 22.6% over 16. Going over the 25% limit before only came from too few battles. Since 2027-01-01 the check runs 16 battles; the shell data and the limit have not been changed.
- When a small gunboat rolls heavily, its heavy pivot gun has to wait a long time before it can fire.
- Dive-bombers hit a carrier steaming straight 33% of the time; historically it was 20% to 30%.
- Ships that have sunk to the sea bed are very dark and hard to see.
- The picture has not been compared side by side with the web version.

## Checks

```powershell
dotnet build bench/Bench.csproj -c Release
dotnet bench/bin/Release/net10.0/Bench.dll seatest
```

In this run, 2869 checks in `seaharmtest`, 337 in `seaairtest` and 316064 in `seahulltest` all passed. In the standalone version, the Essex-class lifts, the holes after bombing and the Warrior class firing on a wooden ship were also photographed in the game. Not every aircraft type was photographed.

The naval checks are `seatest`, `seahulltest`, `seaharmtest`, `seamovetest`, `seagunstest`, `seaundertest`, `seaairtest`, `seadatatest`, `seauitexttest` and `seamindtest`. All passed in the retest of 2027-01-01. When a Nimitz-class carrier spreads an aircraft’s wings before launch, it now checks the next track again, and the overlap case that failed before has passed. Balance is measured with `seacalib`.
