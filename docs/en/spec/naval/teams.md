# Naval battles: work of the ten groups and interface contract

English version of [docs/spec/naval/teams.md](../../../spec/naval/teams.md). If the two differ, the Chinese file is the current one.

Read [`decisions.md`](decisions.md) (the common rulings) first, then this document, then the spec of your own group. This document says **who writes which files, who may read and write what at which time, and what each group delivers**. For the types in the code, `sim/Sea/Core/` is what counts, with comments next to the fields. Signatures are not copied here; only the conventions that cannot be seen in the code are written down.

The state now: `sim/Sea/Stub/`, `src/View/Sea/Stub/` and `src/Ui/Sea/SeaPage.cs` are stubs. They can set up a naval battle with many sides, advance it, produce snapshots and compare hashes; in Godot you can see box ships moving on real waves and go through a whole battle from the menu. The numbers of the stubs do not count. Each group replaces its own few items with the real ones and leaves the rest alone, so from the first day every group can run and test on its own.

## 1. Who owns which files

Only one group may change a file. Create your own directories where they do not exist yet (git does not record empty directories).

| Group | Code it alone owns | Data and tools it alone owns | Self-check (`bench/`) |
|---|---|---|---|
| 1 data | `sim/Sea/Data/` | `phys/sea/*.json` (except `people.json fit.json`), `data/sea/db.json maps.json text.json` (descriptions of ship types and charts), `tools/sea/export/` | `SeaDataTest.cs` |
| 2 hull | `sim/Sea/Hull/` | `data/sea/ship/ air/ tex/`, `tools/sea/bake/` | `SeaHullTest.cs` |
| 3 damage | `sim/Sea/Harm/` | `phys/sea/fit.json` (numbers fitted to trials, see section 2) | `SeaHarmTest.cs` |
| 4 move | `sim/Sea/Move/` | — | `SeaMoveTest.cs` |
| 5 guns | `sim/Sea/Guns/` | — | `SeaGunsTest.cs` |
| 6 under | `sim/Sea/Under/` | — | `SeaUnderTest.cs` |
| 7 air | `sim/Sea/Air/` | — | `SeaAirTest.cs` |
| 8 mind | `sim/Sea/Mind/` | `phys/sea/people.json` (the human factors; the first version is exported by group 1, and after merging it belongs to group 8) | `SeaMindTest.cs`, `SeaCalib.cs` |
| 9 view | `src/View/Sea/` (except `Stub/`), `src/View/Audio/`, `src/Dev/Sea*View*.cs` | `shaders/sea_*` (except `sea_wave.gdshaderinc`, `sea_mark_*`, `sea_stub_*`) | `dev=SeaViewTest` |
| 10 ui | `src/Ui/`, `src/Dev/SeaUiTest.cs`, `sim/Sea/Ui/` (the half that does not touch Godot: how text is put together, which setting a button should show, how the battle report is worked out) | `data/sea/text_ui.json`, `tools/sea/text/`, `shaders/sea_mark_*` | `SeaUiTextTest.cs`, `dev=SeaUiTest` |

Group 9 is further split into three teams, all connected through `src/View/Sea/Reg.cs` (none of them changes it): **viewsea** looks after `src/View/Sea/Water/`, `SeaStage.cs SeaCam.cs SeaSky.cs`, `shaders/sea_water* sea_coast* sea_deep* sea_foam*` (Sky Water Coast Deep Wake); **viewship** looks after `src/View/Sea/Ships/`, `shaders/sea_ship* sea_sail* sea_oar* sea_crew* sea_plane*` (Ships Wreck Crew Planes); **viewfx** looks after `src/View/Sea/Fx/`, `src/View/Audio/`, `shaders/sea_fx* sea_smoke* sea_spout*` (Fx Sound).

`bench` references only `sim/` and cannot reach `src/`: everything that group 10 wants to self-check on the command line is written in `sim/Sea/Ui/`, and the view only lays it out.

**Nobody may change these; if a change is needed, go to the person who does the merging**: `sim/Sea/Core/`, `sim/Sea/Waves.cs`, `shaders/sea_wave.gdshaderinc`, which is identical to it term by term (change one side only and the ships no longer sit on the water), `sim/Sea/Stub/`, `src/View/Sea/Stub/`, `tools/export-windows.ps1`, `bench/SeaTest.cs`, `bench/SeaField.cs`, `src/Main.cs`, `src/View/Scene.cs`, all files of the land part (shared files such as `sim/Phys` and `sim/Core` may only be added to, and the person who does the merging adds to them), `docs/ARCHITECTURE.md`, `docs/API.md`, this document. When an interface is missing, first add it in your own partial and say clearly what you need; the person who does the merging moves it into Core.

Data, states, events, the things in the pools, snapshots and the opening setup are all `partial`; add fields directly in your own directory. The structs are already marked `[StructLayout(LayoutKind.Auto)]` in the contract; **do not mark them again** in your own part (marked twice, they do not compile). When you split a new struct of your own over several files, mark it in one place only; if it is not marked at all, you get CS0282:

```csharp
namespace Era.Sim.Sea;
public partial struct Msl { public float MyThing; }
public sealed partial class SeaGun { public float MyRate; }
```

`src/View/Sea/SeaStage.cs`, `SeaCam.cs` and `SeaSky.cs` belong to group 9, but public members used by other groups must not be renamed or change their meaning. The behaviour of the land pages in `src/Ui/` must not change.

Note:
- **A naval self-check must not be called `navtest`**: that is the self-check of pathfinding on land. Replace `navtest`, `navuitest`, `NavalData` and `ShipModel` in the specs with the names in the table above.
- `.git/info/exclude` contains `/data`, so new data files need `git add -f data/sea/...`. Before committing, check with `git status --ignored data/sea` that nothing has been left out.
- When a group writes further files of its own, class names start with `Sea` or a word of that group. They must not clash with `Battle Unit Shot Craft…`, which already exist in `Era.Sim`.

## 2. How to connect

The contract files are all `partial`. Each group connects by writing a `Reg.cs` in its own directory, without changing the contract:

```csharp
// sim/Sea/Move/Reg.cs
namespace Era.Sim.Sea;
public sealed partial class SeaParts { static partial void MoveReg(SeaParts p) => p.Motion = new Motion(); }
public sealed partial class SeaShip { public float MyThing; partial void MoreMove() { MyThing = 1; } }        // extra things you need to record
public sealed partial class SeaSnap { public float[] Mine = []; partial void TakeMove(SeaBattle b) { /* copy for the view; reuse the arrays */ } }
```

| Group | Registration | What it puts in | Other partials to implement |
|---|---|---|---|
| 1 | — | — | `SeaDb.Load`, `SeaDb.MakeKit`; `SeaShip.MoreData`, `SeaSnap.TakeData` |
| 2 | `HullReg` | `p.Hulls` | `MoreHull`, `TakeHull` |
| 3 | `HarmReg` | `p.Shots`, `p.Harm` | `MoreHarm`, `TakeHarm` |
| 4 | `MoveReg` | `p.Motion` | `SeaMap.Gen`; `MoreMove`, `TakeMove` |
| 5 | `GunsReg` | `p.Guns` | `MoreGuns`, `TakeGuns` |
| 6 | `UnderReg` | `p.Sense`, `p.Under` | `MoreUnder`, `TakeUnder` |
| 7 | `AirReg` | `p.Air` | `MoreAir`, `TakeAir` |
| 8 | `MindReg` | `p.Mind` | `SeaSkirmish.FillX SpanX UnfitX DeployX ScenarioX`, `SeaOrders.SplitX`; `MoreMind`, `TakeMind` |
| 9 | `SeaViewParts.ViewReg` | `p.Sky Water Coast Deep Ships Wake Wreck Crew Planes Fx Sound` | — |
| 10 | `SeaViewParts.UiReg` | `p.Marks` (lines, rings and tracks drawn on the sea) | — |

**Where the numbers come from**: after `SeaDb.Load` (group 1) has read everything, the contract lays four tables over it in the same way for all. Whoever owns the numbers changes them, without having to ask anyone else:

| Table | Owner | How it is written |
|---|---|---|
| `phys/sea/people.json` | 8 | `{"nap":{"*":{"Skill":.6},"gb":{"AimErr":.8}}}`: era → nation (`*` means all, and is applied first) → field name of `Navy` |
| `phys/sea/fit.json` | 3 | `{"ammo":{"ammunition type":{F Nx CosMin Graze TBreak Dive}},"steel":{"steel grade":{S OakA OakB}}}`; no other fields are accepted |
| `data/sea/text.json`, then `text_ui.json` | 1, 10 | key → one piece of text; what is read later covers what was read before |

A wrong key or field gives an error on the spot. While the sample ships are still in use, keys that do not match are skipped, so you can write them before the real data arrives. The resistance coefficients of timber come from `Db.WoodOf(steel grade)`; if nothing is given, it is oak.

**To add a human factor**: write `partial class Navy` in your own directory and add a field (a multiplier, starting at 1). `people.json` can then write it by field name, and the rules read `s.K.N.field`, without asking group 1. These base values that change with the era have already been multiplied by `MakeKit` and put in `ShipKit`: `AimErr` (human aiming error, in radians, added to the gun's own `Disp` as a sum of squares), `OpenFire` (longest distance for opening fire), `Crowd` (how close counts as being surrounded).

When a group has a lot in its part, divide its own system into smaller classes, and let the system call them in order. Do not add new systems to `SeaParts.All`.

Switches for finding faults: `SeaParts.Stubs = "guns,mind"` (on the command line `stub=guns,mind`) puts the stubs back for these items, and `all` puts them all back; `SeaDb.ForceStub` (`seatest stubdb`) forces the sample ships; `sea=… vstub=1` uses stubs in the view. The stub classes are not sealed, so a self-check can inherit from one and change a single method.

## 3. Order within one step

`SeaBattle.Step()`, one step is .1 seconds. Within each phase the order of the nine systems is fixed: Sense, Mind, Air, Under, Guns, Motion, Shots, Harm. **`SeaOut` is gathered only after the parallel phase has finished**, on the main thread, in the order of ship numbers 0, 1, 2…, so the result does not depend on the threads.

| # | Phase | Thread | What it does |
|---|---|---|---|
| 0 | Start | main | `Tick++`, works out the wave phase `Ph`, for each ship `Q = P`, `A0 = A`, rebuilds the coarse grid used by `Near`, carries out orders |
| 1 | `Begin` | serial | Group 4 writes `B.Wind` |
| 2 | `Look` | parallel | Group 6: what this ship has seen, recorded in its own arrays |
| 3 | `Looked` | serial | Group 6: merges it into the contact table `Know` and reports it to the team with the communication delay |
| 4 | `Chief` | serial | Group 8: once every 10 seconds per side, the sides staggered |
| 5 | `Think` | parallel | Group 8: the captain writes `Plan` (once every 2 seconds, using `B.Due`); group 4: the pilot writes `Helm` |
| 6 | `Arm` | parallel | Group 7 first (`Duty`, anti-aircraft, missiles), then group 6 (torpedoes, depth charges, smoke), then group 5 (guns, bows and ballistae, muskets) |
| 7 | `Move` | parallel | Group 4: writes `P Way Vel`; at the end of the phase the main loop works out `A` |
| 8 | `Touch` | serial | Group 5 first (grappling, men crossing, capture), then group 4 (ships hitting ships, ramming, running aground; puts the ships touched into `B.Hits`) |
| 9 | `Fly` | serial | Group 7 (aircraft, missiles), group 6 (torpedoes, mines, depth charges, smoke clouds), group 5 (men in the water), group 3 (projectiles). Each flies its own with `B.Par` and then settles them one by one in order of (time, number) |
| 10 | `Settle` | parallel | Group 3 only: all the damage this ship has taken in this step, settled at once |
| 11 | `After` | parallel | Group 3: flooding, stability, fire, pumping; group 5: loading crews, morale, surrender; the others each look after the recovery of their own part |
| 12 | End | main | Clears from the pools what is gone; `Judge` every 1 second (group 8); every 5 seconds records a point on the fighting strength curve |

Some consequences to remember when writing code:
- In `Touch`, group 5 comes before group 4, so the `B.Hits` it sees is empty (it is cleared only at the start of the phase). When boarding needs to know “who was touched in this step”, look at `B.Hits` in `Fly`.
- Damage caused in `Settle` and `After` (magazine explosions, fire spreading to the next compartment, fire reaching the magazine) goes into the bucket for the next step, so it does not chain recursively within one step.
- Projectiles released in phase 6 already fly in phase 9. Their `Wait` is how many seconds within this step they leave the barrel late; it is used to stagger the dozens of guns of a broadside.
- When a missile or bomb of group 7 gets close to a ship, call `B.Shots.Add(...)` directly in your own `Fly` (`Ammo` = `SeaMsl.Ammo` or `PlaneDef.BombAmmo`, `Arm` = `Weap.Missile` or `Bomb`); within the same step group 3 carries on with the flight and the penetration. Do not write your own penetration.

## 4. Rules for threads and for reading and writing

In the **parallel phases** (one task per ship) only three things may be written: the blocks of this ship that belong to your group, this ship's slot in the arrays of your own system, and the `o` that is passed in. In the **serial phases** you may change any ship as far as your own part goes, and add to or remove from the pools.

| Block | Who writes it | In which phases |
|---|---|---|
| `Plan` (the order to fire torpedoes is in it too) | 8 | `Chief` (the fleet commander may write directly to the ships of its own side), `Think` only for this ship, `Command` |
| `Helm` | 4 | `Think` |
| `P A Vel Way` | 4 | `Move`, `Touch` (after changing `P` you must work out `A` again yourself) |
| `F Comps Masts Parts W Str` | 3 | `Settle`, `After` |
| in `Mnt`: `Port Casemate Pivot Turret Open Ballista`, and `AaGun` with `Duty == 0` | 5 | `Arm`, `After` |
| in `Mnt`: `Rail Vls Sam Ciws` and guns with `Duty == 1`; `Duty` itself | 7 | `Arm` |
| in `Mnt`: `Tube Charge Hedgehog Rocket` | 6 | `Arm` |
| `Men Deck Posts` | 5 | `Arm`, `Fly`, `After` only for this ship; anything across ships (men crossing, prize crews, entering the dead and wounded) only in `Touch` |
| `Links` | 5 | Only in `Touch` |
| `Sub Eye` | 6 | Only in `Move` (or `Looked`). During `Look Think Arm` other threads are reading them, so what you decide in those phases is first recorded in your own arrays |
| `Know` | 6 | Only in `Looked` |
| `Air` | 7 | `Arm`, `Fly` |
| `Own` | 5 | Only in `Touch` (a serial phase), because everyone reads it in the parallel phases |
| `S` | Sunk, scuttled: 3; struck, captured: 5; broken off: 8 | 3 and 5 in `After` or `Touch`, 8 in `Judge`. After changing it, call `B.Leave(s)` (also for a ship that has struck and is still afloat) |
| `Tally` | Whoever causes it records it | In the parallel phases only for your own ship; in the serial phases freely |
| Pool `Shots` | 3 flies and clears | `Fly`; anyone may add to `o.Shot` |
| Pools `Torps Mines Charges Clouds` | 6 | `Fly`; anyone may add to `o` |
| Pools `Msls Planes` | 7 | `Fly` |
| Pool `Rafts` | 5 | `Fly` |
| `Seen` of each item in the pools (which teams have detected it) | 6 | Only in `Looked` |
| `B.Wind` / `SeaFac.Str Out OutAt Place` | 4 / 8 | `Begin` / `Judge` |

Upperworks parts `Parts` (numbered as in `H.Parts`): when `Down` is 1, a radar, rangefinder or director cannot be used; 2 means it has collapsed, `Ray Walk` must skip it, and the view must take it down. Groups 6, 7 and 5 look here before using a sensor or a director; they do not look at the events.

**Crew accounts.** A man is always entered in the `Crew` of the ship he was on at the start, `All = Fit + Hurt + Dead + Sea + Taken + Left + Away`; `Away` are those on someone else's ship (boarders, prize crews). For men who have come from other ships, look at this ship's `Deck.Men[side]`; it has room for any number of sides.
- Jumping across: on the ship they come from `Fit → Away`; on the other side `Deck.Men[side]` goes up and `Link.OnA/OnB` goes up. If the grapples have parted and the men have not come back yet, that `Link` is kept until both numbers are back to zero.
- Dead and wounded on the other ship: in `Settle`, group 3 only lowers `Deck.Men[side]` and raises `Deck.Lost[side]` (other ships must not be written in a parallel phase). In `Touch` of the next step, group 5 uses `Link` and `Deck.From` to enter them on the ship they came from, `Away → Dead Hurt`, and then clears `Lost` to zero.
- Capture: the original men go `Fit → Taken`; the captors stay in `Deck.Men[Own]` and in the `Away` of the ship they came from. When the ship is recaptured, `Taken → Fit` again.
- For the men able to work now, always use `s.Hands` (own crew plus prize crew), not `Men.Fit`.
- At any time the sum of `Away` over the whole field equals the sum of `Deck.Men + Deck.Lost` over the whole field. `seatest book` checks this every step.

**There is only one exception**: only group 3 runs in `Settle`, so it writes all the results of being hit. `S Hurt Crew Barrels` of the mounts, the dead and wounded in `Men`, `Deck`, `Air.Hurt`, `Posts` and the destruction of `Sub` are all changed here, and the `After` of the other groups sees them already changed. At other times these blocks still belong to the group in the table above.

Reading other ships:
- `Q A0` (position and attitude of the previous step), `T H K Set Fac Team`, `Know`: may be read at any time.
- `P A Vel`: in phases 2 to 6 they equal those of the previous step and may be read; in phase 7 (`Move`) those of others **may not be read**; from phase 9 on they may be read.
- Other blocks: see the table above; in the phases in which they are being written, those of others may not be read. If you are not sure, read `Q`, or move the work to a serial phase.
- `S` changes in `After`; in parallel, `Here Alive Fights` of others may be read only in phases 2 to 9.

Other rules:
- Random numbers come only from `B.Rng(number, Use.Sea…, which draw)`. When you need several draws in the same step with the same number and the same purpose, the third argument must differ. In `Use`, each group uses its own entries of the naval section; if they are not enough, ask the person who does the merging to add some at the end.
- Code that runs every step must not allocate memory: do not write lambdas that capture variables (store the delegates in `Start`), do not use LINQ, do not join strings (`Ev.S` is used only in events that happen a few dozen times in a battle), do not `new` arrays. `seatest alloc` checks this.
- To tell friend from foe, ask only `B.Foe`; to find out which team a ship belongs to now, ask `B.TeamOf(s)` (`s.Team` is the one at the start and does not change after capture). `1 - side` and arrays of length 2 must not appear.
- Era keys and nation keys must not be written in the rules; look at the ship's own `K` (`ShipKit`), guns, ammunition and sensors. If a piece of equipment is not there, it is 0 or null; no default value is given. `seatest src` lets through only `sim/Sea/Data/` and files with `Setup`, `Scenario` or `Kit` in their names.
- Static variables that can change are not allowed: two battles would affect each other. Read-only caches use `ConcurrentDictionary`, and the value must not depend on who works it out first.
- When looking at an enemy ship, do not read its `P Under S…` directly, except for physics such as working out projectile hits, collisions and explosions. **Captains, fire control, torpedo solutions and missiles in mid-flight** ask `B.Sys.Sense.Knows(s, enemy ship, out c)`: what the ship sees itself is there at once; what a team-mate sees has to wait until the flag signal or telegram reaches this ship. `Sees(s, enemy ship)` only asks whether the ship sees it itself. **The fleet commander, snapshots and the minimap** look at the summary for the whole team, `B.Of(team, ship)` and `B.Know`.
- Whether guns can be used on a target depends on `c.Sub` and `B.Fresh(c)`: `Sub` means it is known to be under water, where only depth charges and torpedoes can reach it; for the depth use `c.Depth ± c.DepthErr`.
- While carrying out orders (`Command`, `Wing`) you may draw random numbers and use `Due Near Fresh`: when paused, the host first goes to the start of the next step and then carries them out, exactly as in a replay.

## 5. Units, coordinates, numbering

- Metres, seconds, kilograms, joules, radians. **Ship mass and flooding are in tonnes**; pumps are in tonnes per hour. Only the interface converts to knots, cables and kilometres.
- x east, z south, y up, mean water surface y = 0. Forward for heading h is `(sin h, cos h)`; for compass bearings convert with `SeaM.Compass / ToCompass`.
- Ship coordinates: the origin is amidships, at the design waterline, on the centre line; +x port, +y up, +z bow. `Pitch > 0` is bow down, `Roll > 0` is starboard side down. To convert between ship and world coordinates, use only `Axes` (`s.A.World / Local`); do not write your own trigonometry.
- The `Yaw` of a mount is in ship coordinates: bow 0, port positive. `El` is the elevation relative to the deck; when aiming, subtract the motion of the ship.
- Ammunition types and explosions have one set of numbers in the whole program: below `SeaC.AmmoBase` (4096) they belong to the land ammunition table (bows, crossbows and muskets are used directly), from there up they are naval. Always fetch them with `Db.AmmoOf(id)` and `Db.BurstOf(id)`.
- Mount numbers: events and the interface use “which mount on this ship”; `M[]` in the snapshot and `SeaStage.Mount(k)` use the number in the whole battle, `s.MO + mount number on the ship`. For the same mount, the three places `HullDef.Mounts`, `SeaBattle.Mounts` and `Which` in `ShipPack` (= `MountDef.Group`) match.
- The `Id` of things in the pools (shells, torpedoes, aircraft, missiles…) starts at 1 and is never reused; they are kept in ascending order of it and looked up with `Find(id)`. If there is none, it is −1.
- `SeaShot.Ship` is who fired it (−1 if an aircraft did), `Plane` is which aircraft fired it (−1 if it was not an aircraft), `Tgt` is the ship it was aimed at.
- Time: `B.T` is battle seconds. In the view, `SeaStage.T` is the interpolated battle time and `SeaStage.Clock` is the view time. **Projectiles, torpedoes, missiles, aircraft, waves and ships follow `T`; smoke, water columns, flashes and lights follow `Clock`** (at 10× it is only 1.6 times as fast, otherwise they would be gone in a flash).

### Event table

`EvT` from `Broadside` to `SeaEnd`. Numbers that are not filled in are always −1; `Fac` not filled in is 255; `P` is in world coordinates, but **`P V` of `ShipHole`, `HullHit`, `Planks` and `DeckHit` are in ship coordinates** (when the ship has sailed on or the quality has been changed, the hole is still on the ship; the view converts with `S.Where(e)`). `Time` is filled in when events are gathered; fill it in yourself if the order within one step matters. `SeaEnd` is only the marker at the end and is never sent. Events are only for the view, sound and battle report; the rules must not use them to pass messages.

**Events for “something was released” need the real number**: when a thing is put into `o` it has no number yet. Write `o.Go(EvT.TorpGo, PoolK.Torp, …)` directly after it, and whoever gathers the results fills `B` with the real number in the pool. `TorpGo MslGo ChargeGo MineLay CatShot ManOver` are all sent this way; do not fill in `B` yourself.

**Who can see it** (`S.Show(e)` is already written this way; the view, sound and battle report all ask it first and do not look up `Seen[e.A]` themselves, because `A` is not always a ship and would go out of range):

| Judged by | Events |
|---|---|
| Ship `A` is visible (when `A` = −1, judged by the place instead) | All that are not listed below: firing, penetration, catching fire, mast falling, making smoke, sinking… |
| Either of the two ships is visible | `Ram Bump Grapple Ungrapple BoardGo Taken` |
| Only the place: one of our ships is within visibility and the horizon | `Splash Boom Airburst UnderBoom MineBlow ChargeBlow TorpDud MslDead MslMiss Bomb PlaneLost Ditch`. Water columns from enemy ships beyond visual range must be visible |
| The ship is visible, or the place is visible | `TorpHit MslHit` |
| We released it, or the `Seen` of that item has our side's bit | `TorpGo MineLay`; for `MslGo` it is also enough that the ship is visible |
| Only for our side | `Contact Lost` (`C` is our team), `Signal Lock Jam` (our ship), `Msg` (`Fac`) |

| Event | Sent by | A | B | C | F | G | Other |
|---|---|---|---|---|---|---|---|
| `Broadside` a broadside fired together | 5 | ship | +1 port −1 starboard | ammunition type (−1 if mixed) | how many guns fired | | P middle of this side; at most one per side per step |
| `Gun` a single mount fires | 5, 7 | ship | mount number | ammunition type | how many barrels | | P muzzle, V muzzle velocity of the shell, Fac; `Port` guns do not send it, they come under `Broadside` |
| `Volley` `Arrow` a volley of muskets, or of bows and crossbows | 5 | ship | ±1 side | ammunition type | how many weapons | | V direction |
| `Ciws` a burst from CIWS or small anti-aircraft guns | 7 | ship | mount number | ammunition type | how many rounds | how far the target is | V direction; one per burst, not one per round |
| `ShipHole` penetrated / `HullHit` not penetrated | 3 | ship hit | compartment | ammunition type | calibre in mm | explosion in kg of TNT | **P V ship coordinates**, V the direction the shell came from; Fac who fired it. It must be sent for every hole made in the hull, including those made by rams, torpedoes, mines and rocks (ammunition type −1, and the diameter of the hole in mm in place of the calibre), otherwise the view has no hole |
| `DeckHit` impact on the deck and plate repair | 3 | ship hit | compartment below or −1 | hole number or −1 | hole radius (metres) | radius of blackening (metres), negative for a plate repair | P is in ship coordinates. For active holes of the same ship and the same number only the latest shape is kept. With a radius of zero there is only an impact mark. 0–31 belong to the flight deck, 32–55 to ordinary steel decks. |
| `Splash` falls into the water | 3, 7 | ship that fired | ship aimed at | ammunition type | shell weight in kg | | |
| `Boom` `Airburst` explodes on the surface, in the air | 3, 7 | ammunition type | | | kg of TNT | | Same meaning as on land |
| `ShipHurt` an upperworks part is broken | 3 | ship | index in `H.Parts` | 1 broken 2 collapsed | fraction left | | |
| `MountOut` a mount is out of action | 3 | ship | mount number | `MState` | weight of the mount in kg | | With `Gone` the view makes it fly off |
| `Flood` a compartment begins to flood | 3 | ship | compartment | | hole in square metres | | Once per compartment; after it has been plugged and is holed again it may be sent again |
| `List` the list has passed another stage | 3 | ship | which stage, 1–4 | | list in radians | | 10, 20, 30, 40 degrees |
| `MastFall` | 3 | ship | which mast | `MastS.Down` | direction of fall (angle in ship coordinates) | | P the break |
| `SailTear` | 3 | ship | which mast | | fraction torn away | | |
| `OarShear` | 3 | ship | ±1 side | who broke them | fraction broken | | |
| `RudderOut` `EngineOut` | 3 | ship | 0 broken 1 jammed 2 repaired | | fraction left | | |
| `Fire` `FireOut` fire on board, fire put out | 3 | ship | compartment (−1 in the open) | | strength of the fire 0..1 | | |
| `Magazine` the magazine has exploded | 3 | ship | compartment | who fired | kg of TNT | | |
| `Breakup` broken in two | 3 | ship | who fired | | where along the length it broke, −1..1 | | |
| `Sinking` begins to sink / `Sunk` is gone | 3 | ship | who fired | `Fate` | `Sunk`: number of men who did not get off | | |
| `Ram` ram / `Bump` scrape | 4 | ship ramming | ship rammed | | relative speed | hole in square metres | V points from A to B |
| `Aground` / `Afloat` | 4 | ship | | | speed at that moment | | |
| `Grapple` / `Ungrapple` | 5 | ship | ship | | | | |
| `BoardGo` boarding | 5 | ship the men come from | ship boarded | | how many men cross | | |
| `Taken` captured | 5 | ship | ship that took it | which side it was before | | | Fac new owner |
| `Strike` strikes her colours / `Scuttle` scuttles | 5 / 3 | ship | to whom | | | | |
| `Withdrew` breaks off | 8 | ship | | | | | |
| `TorpGo` | 6, 7 | ship | torpedo number | model | | | V; if dropped by an aircraft A = −1 |
| `TorpHit` / `TorpDud` | 6 | ship hit | torpedo number | model | kg of TNT | how many metres from the hull | When a `TorpDud` has run out and sinks, A = −1 |
| `MineLay` / `MineBlow` | 6 | ship that laid it / ship that struck it | mine number | model | kg of TNT | | |
| `ChargeGo` | 6 | ship | number | model | how many at a time | | V |
| `ChargeBlow` / `UnderBoom` | 6 / 3 | ship | number | model | kg of TNT | how deep | `UnderBoom`: near misses and other underwater explosions |
| `Dive` / `Surface` | 6 | ship | | | depth to go to | | |
| `Smoke` starts and stops making smoke | 6 | ship | 1 start 0 stop | | | | |
| `Ping` one sonar ping | 6 | ship | ship found | number of the aircraft with dipping sonar | how loud | | |
| `Contact` first detected / `Lost` lost | 6 | ship seen | ship that sees it | which team | | | Fac the side that owns the ship seen |
| `MslGo` | 7 | ship | missile number | model | 1 anti-aircraft 0 anti-ship | | V; if fired by an aircraft A = −1 |
| `MslHit` | 7 | ship hit | missile number | model | kg of TNT | number of the aircraft or missile hit | A = −1 when the target is in the air |
| `MslDead` shot down / `MslMiss` missed | 7 | who shot it down / the original target | missile number | model | | | Every anti-ship missile has exactly one outcome |
| `Lock` `Jam` | 7 | ship | missile number | | | | |
| `Chaff` | 7 | ship | | | | | |
| `CatShot` / `Trap` | 7 | carrier | aircraft number | model | 0 catapult 1 rolling take-off 2 vertical / 0 good 1 crashed | | |
| `Bomb` bomb dropped | 7 | target ship | aircraft number | ammunition type | kg | | |
| `PlaneLost` / `Ditch` | 7 | who shot it down | aircraft number | model | how many men aboard | | V; Fac who owns the aircraft |
| `ManOver` / `Rescue` | 5 | ship | `Raft` number | | how many men | | |
| `Signal` flag signal or other signal | 8 | flagship | | | | | S text |
| `Msg` only for the interface | anyone | ship | | | | | S text, Fac who sees it |
| `Over` | `B.End` | winning team (−1 draw) | | | | | S why |

### Order table

`SeaOrder.C < Launch` is carried out by `SeaMind.Command` (group 8), those above it by `SeaAir.Wing` (group 7). `Ship` is who it is for, `Fac` is who gave it; whoever carries it out must check that the ship still belongs to that side. When the fleet commander gives orders itself, it calls these two methods directly and does not go through `B.Order` (that would be recorded in the replay).

| Order | Fields used |
|---|---|
| `Free` hand back to the captain `Stop` `Flee` | — |
| `Go` | `X Z`, `HasDir Dir` which way to face on arrival, `Arg` formation `SeaForm` (looked at only when the order is split) |
| `Follow` `Attack` `Board` `Ram` | `Tgt` ship number |
| `Pace` `Fire` `Shell` `Aim` `Msl` | `Arg` is `SpeedP FireP ShellP AimP MslP`; with `Msl = Named`, look at `Tgt` |
| `Torp` | `Arg` 0 fire now, `Tgt` −1 picks its own target; 1 fire when it seems right; 2 save them and fire only on order; 3 fire none |
| `Mine` `Smoke` `Fly` `Radar` `Sonar` `Auto` | `Arg` 0 / 1; `Auto` hands the whole side over to the second-in-command and does not look at `Ship` |
| `Dive` | `Arg` 0 surface 1 periscope depth 2 deep |
| `Group` | `Arg` new group number |
| `Launch` | `Ship` the carrier, `Wing` which kind (same as `Craft.Role`), `Arg` how many aircraft, `Tgt` whom to attack, or −1 to patrol at `X Z` |
| `Recall` | `Ship` the carrier; all its aircraft come back |
| `WingHit` `WingGuard` `WingAir` | `Wing` which flight, `Tgt` ship number; for `WingAir` it is the aircraft number |
| `WingPatrol` | `Wing`, `X Z` |
| `WingHold` `WingFree` `WingHome` | `Wing` |

## 6. What each group delivers and whose work it uses

“Uses” lists only what needs special mention. Everyone uses `B.Db B.Map B.Env B.Near B.Of B.Rng B.Par`.

### 1 data
- Delivers: `tools/sea/export/` reads the tables of the web version offline with the Node that comes with VS Code and writes `data/sea/db.json maps.json text.json`; `sim/Sea/Data/` reads them into the arrays of `SeaDb`; `MakeKit` combines ship type equipment, nation and era into one `ShipKit` per ship. `phys/sea/` is kept in separate files: `steel.json gun.json ammo.json torp.json mine.json charge.json missile.json air.json sensor.json ship.json` (real displacement, deck armour, steel grade) `people.json`. Every entry has a `src`: the source, or “估：按什么估” (estimate: what it is based on).
- Uses: public sources may be looked up online; downloading files is not allowed. The “wrought-iron millimetres” and the halved costs of the web version are only for checking.
- **Deliver first**: the four tables `gun ammo steel ship`, and the ship types and nations of `db.json`. The first commit should already make `SeaDb.Real` true; the numbers may still be estimates, but no field may be left empty without saying so.
- `text.json` holds only the descriptions of ship types, charts and nations; the interface text belongs to `text_ui.json` of group 10, so there is no need to wait for anyone to ask for keys.
- Write the number of channels for surface-to-air missiles in `Store.Channels` (`seatest sys` checks it and does not pass without it), the torpedo reload in `ShipType.TorpReload` (seconds, 0 means it cannot be reloaded at sea; about 130 for submarines, 10 for fast boats, 20 for destroyers), and depth charges, Hedgehog bombs and anti-submarine rockets in `ChargeDef.Reload Min`.
- Mark ships used only by a scenario (s136 s112 s100 s80 s74 s64) with `ShipType.Scenario`; they need not have a nation or a cost.
- The `Vis` of a chart is always the visibility by day: for charts of night battles it is converted back to daytime during export, and group 6 works out how much is left at night.
- Wrong numbers are reported on loading: an ammunition type used by a gun must be in the table, and the `Burst` of naval ammunition may use only the naval explosion table (from `AmmoBase` up).
- Acceptance: all of section 12 of [`data.md`](../../../spec/naval/data.md); `seatest sys hull`; every number has a `src`.

### 2 hull
- Delivers: `tools/sea/bake/` bakes `data/sea/ship/<key>.prc`, `data/sea/air/<Look>.prc` and `data/sea/tex/`; **the format is fixed in `sim/Sea/Core/ShipPack.cs`**. `Hulls.Of` reads `HullDef` from the package, and uses `StubHulls.Box` if the package is missing; `Ray Walk CompAt`.
- Mounts are always single; `MountDef.P` is the **gun trunnion point**, and `Group` matches `Which` in the mesh. Radars and launchers must have numbers of their own too. Integrate the hydrostatic table with `HullDef.Hydro()`; if the mesh is too full, scale the underwater part to the real displacement so that the full-load draught equals the draught of the ship type.
- `Ray Walk` runs thousands of times per step in the parallel phases: no memory allocation, boxes first and then triangles, and no more than 2 microseconds per `Ray` on average.
- Carriers must provide `HullDef.Fly` (`DeckDef`): deck edge, superstructure in the way, lifts, catapults, touchdown point, arrestor wires and front edge of the parking area, all in ship coordinates. Group 7 for take-off and landing and group 9 for drawing aircraft look only at this; what `StubHulls` gives now is a rectangle. `seatest hull` checks that the order along the deck is right.
- **Deliver first**: the complete packages of the four sample ships `b100 xj_yam za_nim my_tri` (mesh reduction is also tried on these four first), then bake all of them. Group 9 starts work with these four. Their keys, nations, eras, main dimensions and gun positions are already in the sample ship data (`side=gb:nap=b100,…`, `xj:w2=xj_yam`, `za:c8=za_nim`, `my:bz=my_tri`), so there is no need to wait for group 1.
- Acceptance: section 14 of [`models.md`](../../../spec/naval/models.md); `seatest hull`. Single file ≤ 1 MB, all together ≤ 90 MB.

### 3 damage
- Delivers: `Shots` (flight of projectiles, range tables, `Aim Range At Effect`, entering the water and ricochet, bundles `N > 1`) and `Harm` (settling, flooding, stability, fire, magazines, propulsion, rudder, masts, breaking up, sinking, `Condition`, `Str`).
- Uses: `Drag.Step(…, ro, sn)` plus `Drag.Air` (air that gets thinner with height), `Terminal` for penetration (oak uses `Terminal.Oak`, and each ammunition type its own `Nx CosMin Graze FuzeT FuzeMm Dive`), `Hulls.Walk`. Writing a separate penetration formula is not allowed; `seatest src` checks this.
- The `v` of `Aim` is the muzzle velocity **relative to the own ship** (length = `v0`); inside, the flight uses `v + vs` and includes `B.Wind`; the round that is released gets `V = v + s.Vel`. `seatest aim` has both ships moving, adds no spread, and really flies it; it may be off by no more than 10 metres.
- When a part breaks, write `Parts` and then send `ShipHurt`; send `ShipHole` for every hole in the hull (see the event table).
- The numbers to be tuned (`S` of steel, `OakA OakB` of timber, `F Nx CosMin…` of ammunition) are written in `phys/sea/fit.json`; do not change the tables of group 1.
- In `HarmK`, only a fire that is already burning is written as `Arm = Fire`. At the moment when a fire pot or fire ship sets something alight, write the weapon that did it: “nobody has hurt anyone for fifteen minutes” (`B.LastHarm`) counts only what the enemy did.
- Call `Burst` and `Under` only in the serial phases; all explosions caused by groups 5, 6 and 7 are handed to them.
- For sinking, write `F.Why` and `F.SinkAt`, then change `S` and call `B.Leave`. How the men leave the ship belongs to group 5.
- **Deliver first**: `Aim Range At`; the aiming of the other groups and the distances of the captains depend on them.
- Acceptance: 9.2 and 9.3 of [`reuse.md`](../../../spec/naval/reuse.md); B in 16 of [`rules_sail.md`](../../../spec/naval/rules_sail.md).

### 4 move
- Delivers: `Motion` (sail, oar, steam, turbine; turning, leeway; heave and roll in waves; the pilot's `Think`; collision, ramming, grounding), `SeaMap.Gen` (the height field of 5.3 in [`ai_scen.md`](../../../spec/naval/ai_scen.md)), small swings of `B.Wind`.
- `SeaMap.DepthX`: asks only how deep it is at one or two points, with the same formula as `Gen`, without building the whole chart. Judging “too shallow” for the hundred-odd charts on the chart page depends entirely on it; until it is written, a whole chart is simply built each time. Always fetch a whole chart with `SeaMap.Get(def, r)`; a few of those already used are kept.
- Uses: `Env.Waves.Ride`, the hydrostatic table of `HullDef`, `F W Masts` written by group 3 (flooding, broken masts and broken oars all slow the ship down), `Links` of group 5 (grappled ships move together).
- The results of a ramming are handed to group 3 with `B.Main.Hurt(…, HarmK.Hole / Shock / Oars …)`.
- Captains call `Top Path TurnR` every time they think; `Path` must be cheap (cache the paths already taken, no memory allocation).
- **Deliver first**: `SeaMap.Gen`; both placing the ships and the view of the coasts need it.
- Acceptance: the chart part of 14 in [`ai_scen.md`](../../../spec/naval/ai_scen.md) (depth difference ≤ .02 metres); B in 16 of [`rules_sail.md`](../../../spec/naval/rules_sail.md); roll period `.8·B/√GM` (coefficient .75–.85), coming to rest upright after ten minutes.

### 5 guns
- Delivers: aiming, ranging and correction, loading and choice of ammunition for all guns and ballistae; bows, crossbows and muskets (bundles); boarding, fire attack, fire ships; the men on board, posts, morale, striking colours, abandoning ship; men in the water and lifeboats.
- Uses: `Sense.RangeErr`, `Shots.Aim / Effect`, the firing orders in `Plan`, the `Duty` already written by `Air`. Gun smoke uses `o.Cloud` (`K` = 1).
- Before deciding whom to fire at, ask `Sense.Knows(s, target, out c)`: guns must not be used on a contact that is not fresh (`B.Fresh(c)`) or has `c.Sub`. Pass `s.Vel` to `Aim`.
- The crew accounts follow section 4 and must add up at every step. When three or more sides are on one ship, `Deck.Men` is kept separately for each, and `Deck.Top` says who has the upper hand.
- One formula for boarding: men able to take up arms × skill × weapons × morale × difference in freeboard. When three or more sides are tangled together, work it all out at once in `Touch` and then decide who gets the ship. Members of one team do not capture each other's ships.
- Acceptance: A and B (guns and boarding) in 16 of [`rules_sail.md`](../../../spec/naval/rules_sail.md), C in 13 of [`rules_ww.md`](../../../spec/naval/rules_ww.md) (hit rate 2–5% at 12–16 kilometres); conservation is checked every 100 steps.

### 6 under
- Delivers: `Sense` (one system for visual, radar, electronic surveillance and sonar; the delay in sharing within a team; last seen position and error), `Under` (torpedoes, mines, depth charges, anti-submarine rockets, submarines, smoke screens, `Cover`).
- This group advances `Clouds` and makes them fade; group 5 adds gun smoke, group 3 the black smoke of ship fires, group 7 chaff.
- Every entry of `Know` must have `At First By Known Err` filled in; `EyeAt` is updated only for what is seen by eye or through optics (being seen from an aircraft counts too); when it is known to be under water, write `Sub Depth DepthErr`. **What is known only from sonar, electronic surveillance or over-the-horizon radar does not update `EyeAt`**, so the view does not draw the real ship. After a contact is lost, its position is extrapolated from course and speed and `Err` grows; looking secretly at the real position is not allowed.
- 200 ships in 8 teams make 1600 contacts; to find out who sees whom, go through `B.Near` and distance first, then check `Map.Hit` and `Cover`; each ship scans only once per second (`LookEvery`).
- In the parallel phases `Knows` and `Sees` are called a great deal by groups 5, 7 and 8 and by this group: they only look up tables and do not scan. What the ship sees itself is immediate; what a team-mate sees needs `K.CommT` to pass and communication to be possible (`K.CommR`), and the position is the one at the moment of the report.
- For firing torpedoes, look at `Plan.Torp TorpAt TorpTgt`: group 8 writes the order into them, group 6 remembers the `TorpAt` it has already dealt with and fires only when it sees a larger one; if it cannot fire within twenty seconds the order lapses. Nobody has to write a block of another group.
- **Deliver first**: `Look / Looked / Knows / Sees`; without them no other group can aim.
- Acceptance: 13 of [`rules_ww.md`](../../../spec/naval/rules_ww.md) (sonar 2875 / 1751 metres, torpedoes, depth charges), items 4, 5, 9 and 15 in 16 of [`rules_cold.md`](../../../spec/naval/rules_cold.md); torpedo displacement error per step < 1 millimetre.

### 7 air
- Delivers: `Air`: decks, take-off and landing, flights, dive-bombing and torpedo attacks, air combat, anti-aircraft guns and CIWS (by bundle density), surface-to-air and anti-ship missiles, jamming and chaff, helicopters.
- **Sending out aircraft automatically belongs entirely to this group**: patrols, strike waves, alternating launch and recovery, whom to attack and when to come back are all decided in `Air.Arm` from `Plan.Fly`, `Plan.Tgt` and `Know`. Group 8 only writes `Plan.Fly` (whether flying is allowed) and how the carrier moves (how far from the enemy, when to turn into the wind); it does not give `Launch` or `Wing…` orders.
- For aircraft standing on the deck, `DeckP DeckDir` are in ship coordinates; `P` is still in world coordinates and is worked out from the carrier every step.
- Where a missile is flying to in mid-flight is written in `Msl.Aim`, and the mount it was fired from in `Msl.Mount`; giving the channel back depends on it.
- Torpedoes dropped by aircraft are `o.Torp.Add`, and belong to group 6 from then on; for the final stage of bombs and missiles see the last item in section 3.
- The channels of every launching system must all be given back in the course of a battle; every anti-ship missile has exactly one outcome event.
- Acceptance: air combat and anti-aircraft guns in 13 of [`rules_ww.md`](../../../spec/naval/rules_ww.md), items 1–3, 6–8, 10–14 and 17 in 16 of [`rules_cold.md`](../../../spec/naval/rules_cold.md).

### 8 mind
- Delivers: captains, fleet commanders, player orders, `SeaOrders.SplitX`, victory and withdrawal, fleet selection, opening distance, the reasons for “too shallow”, formations, Trafalgar; `seacalib` for batch runs compared with [`baseline.md`](../../../spec/naval/baseline.md).
- Uses: the queries of the systems (`Reach Bears BoardOdds Top TorpReach MslReach Condition See`). Captains ask `Sense.Knows`, fleet commanders look at `B.Of`; neither looks at the real position of enemy ships.
- Formation: `SeaFac.Form` is the one chosen at the start (if the player chose automatic, `DeployX` writes the one it worked out back to `SeaFleet.Form`), and the fleet commander arranges the ships by it.
- For judging “too shallow”, use `SeaMap.DepthAt`; do not build the whole chart.
- When comparing, multiply the seconds of the web version by 2. Only the human factors in `phys/sea/people.json` may be tuned.
- Opening distance: the table in 10.2 of [`ui.md`](../../../spec/naval/ui.md) is that of the web version; from World War I on it must grow with the real ranges, checked against the time of the first casualties. For mixed eras take the geometric mean, and the largest radius.
- Acceptance: 14 of [`ai_scen.md`](../../../spec/naval/ai_scen.md); in `seacalib`, for every era, the loss ratio of the two sides and the shares sunk and captured are within 15 percentage points of the baseline; all 171 pairings of eras, with 2 seeds each, come to an end.

### 9 view
- Delivers: the eleven parts in the table of section 2, the camera, sound (adding the 12 naval sounds in `src/View/Audio/`), shaders.
- Data comes only from `S.A S.B` (snapshots), `S.At S.Vel S.Seen S.Mount()` and `S.Events S.Past`. **Do not read anything in `S.Host.Battle` that can change** (the background thread is writing it); `Ships Map Env Hulls` do not change once they are built and may be read.
- Of enemy ships that cannot be seen (`!S.Seen[i]`) nothing at all may show: ship, wake, smoke, shadow, sound, reflection. For events, ask `S.Show(e)` first; for things in the pools, look at our bit of `Seen`. `Seen` means **seen with our own eyes within these three seconds**: what is known only by sonar, electronic surveillance or over-the-horizon radar does not count, and group 10 draws marks and error circles for it from `By Known Err` of `B.Know`.
- For the place of an event use `S.Where(e)`. The shell holes in `S.Past` are stored in ship coordinates; apply them directly. When there are too many, drop only the small shell holes and nothing else.
- Draw upperworks parts by `S.B.Parts[S.B.PartAt[ship] + index]`: blackened when broken, taken down when collapsed.
- For aircraft on deck (`Deck`, `Taxi`) use `S.At[Home]` times `DeckP DeckDir`; do not interpolate `P`, otherwise they slide as soon as the ship rolls.
- The signatures and the most basic movements of `Dive Rise Under FollowPlane Plane` in `SeaCam` are already there, and group 10 connects the keys to them; what can be seen under water and how the camera moves is written further by this group.
- The water surface shader has `#include "res://shaders/sea_wave.gdshaderinc"`; `wa wd ws` are set once at the start, `wp mid` every frame (see `StubWater.Tick` for an example). Coordinates are relative to `mid`, otherwise the picture shakes far from the origin. For the water height beside a ship use `S.WaterY`.
- When the quality is changed or the view is opened late, it must be possible to fill in the existing holes, broken masts and wreckage from `S.Past` and the snapshot.
- Sky, particles and lights go through `IScene`; land uses them too, and their behaviour must not change. Sound uses `Ear`.
- Acceptance: section 20 of [`view.md`](../../../spec/naval/view.md); at 2560×1440 and quality 2: a whole battle within one era ≥ 144 frames per second, 8 sides with 200 ships ≥ 60 frames per second, worst frame ≤ 25 ms. The stubs now take 1.4 ms per frame; that is the floor.

### 10 ui
- Delivers: the naval skirmish page (replacing `SeaPage`), the “Land / naval” switch at the top of the free-for-all page, the battle controls, minimap, ship status, flights, battle report, How to play; the `Marks` part; saves such as `brawl_sea`.
- The entry points are already connected: `Shell.SeaSetup(brawl)`, `Shell.BeginSea(SeaMatch)`, `Shell.Now` (the battle going on now, land or sea alike), `SeaPlay`, `SeaLoader`. `Shell.Play` is still only the land kind, `St` gets no new states, and `OnSea` says whether this page is a naval one.
- Order settings, destinations and groups are read from the snapshot: `S.B.S[i].Plan Grp`, `S.B.Auto Form`. Orders given while paused arrive within a frame or two, and time, position and attitude do not move. `Plan Grp` in `Ships[i]` is being changed in the background and must not be read.
- Ammunition left: `Torps Ssm Sam Charges` are kept separately. For how many men of each side are on a deck, look at `Deck.Men[side]`; `FoeDeck` is the total of the hostile sides.
- When `Seen` is false but the contact in `S.B.Know` is still fresh, draw a mark and an error circle, not the real ship, and it cannot be clicked either.
- `Options.WindKt Sky Hour` and `Side.Form Preset` are already connected to the battle; `Preset` uses `bal big lite`. For a line-up written as one line of text, use `SeaSkirmish.Parse`.
- To ask the simulation something during a battle, use `S.Host.Ask(b => …, r => …)`: whether guns can reach, torpedo solutions and details of the battle report are all asked this way, and the answer comes back in the next frame or later. Give orders with `SeaPlay.Give`; it calls `SeaOrders.Split`.
- The curves in the battle report use `SeaFac.Curve`, the details use `SeaShip.Tally`. The speed shown must be `Host.Actual`.
- Acceptance: section 13 of [`ui.md`](../../../spec/naval/ui.md) (items 1 to 11 as `bench SeaUiTextTest`, those that open the view in `dev=SeaUiTest`); on land, `dev=UiTest scene=flow` and `scene=input` still pass.

## 7. Time per step

Target: 8 sides with 200 ships, several thousand projectiles and about a hundred aircraft, each step < 2.5 ms on average and the slowest 1% < 8 ms (at 20× there are 200 steps per second, and half must be left for the view). Now, with stubs everywhere, it is .2 ms. The share of each group, to be checked with `seatest speed` plus your own timing:

| Group | 3 damage | 4 move | 5 guns | 6 under | 7 air | 8 mind | Main loop |
|---|---|---|---|---|---|---|---|
| ms | .7 | .4 | .4 | .4 | .4 | .15 | .1 |

Some constraints on data: what is touched every step uses arrays and structs, not lists of objects; comparisons of pairs go through `B.Near` first; mounts turn only when they have a target or are returning to centre; for ships without fire or flooding, `After` returns at once; the contact table is refreshed by the second, not by the step.

## 8. Acceptance commands

```powershell
. D:\Claude\tools\env.ps1
dotnet build <directory>\bench\Bench.csproj -c Release -v q --nologo      # 0 warnings 0 errors
dotnet build <directory>\Game.csproj -c Debug -v q --nologo               # 0 warnings 0 errors
& D:\Claude\tools\tests.ps1 -Dir <directory> -Max 4 -Sec 100 seatest 'phystest same' physdbtest your-own-self-check
```

| Command | Who runs it | Requirement |
|---|---|---|
| `seatest` | Every group, at every commit | 0 items wrong |
| `seatest stub=all stubdb` | When the contract is broken | 0 items wrong; used to tell whether the contract or your own part is broken |
| `searun side=fr:nap,gb:nap say=1` | At any time | To watch the course of a battle; `stub=` puts stubs back |
| `phystest same` | Anyone who has touched shared files | The hashes are still `9c0f579533640efc`, `d4928ff73d120558`, `9f9e26e2cd80c5d5` |
| `physdbtest` | Same as above | 87651 items (this will grow with the data), 0 wrong |
| `phystest setuptest navtest guntest 'aitest one'` | The person who does the merging | All pass |
| `dev=SeaUiTest out=directory` | 9, 10 | “海战界面自检通过” (naval interface self-check passed) |
| `& D:\Claude\tools\g.ps1 -Dir <directory> -Solo sea=1 'side=fr:nap,gb:nap' t=200 speed=10 bench=8 viewport=2560x1440` | 9 | For frame times see group 9 |

`side=` is written the same way everywhere (`SeaSkirmish.Parse`: `seatest`, `searun`, `sea=1`): `nation:era[:funds][/team number][=ship type*number+…]`; a mistake gives an error on the spot.

The parts of `seatest`: `sys` everything can be put in, the data can be looked up, the tables can be laid over it, mistakes are reported; `nats` goes through setting up a battle and the test cases with the real table of nations and eras (98 entries, only four nations in the Cold War); `waves axes air` waves, coordinates, air; `aim` aiming matches the real flight; `hull` hull, flight deck; `src` ways of writing that are not allowed in the source code; `same` the hashes of single-threaded and multi-threaded runs are the same; `order` replay; `pack` splitting of orders, ship packages, curves, numbers in the snapshot, numbers in events, wind and weather; `book` crew accounts; `alloc` no allocation per step; `speed` time per step; `host` speed and pause.

## 9. Order of merging

Data goes first, the rules are ordered by how much others depend on them, and the view and the interface come last. Before merging, each group first merges in the latest main branch and runs the commands of section 8.

1. **data** (`SeaDb.Real` becomes true; everything after that uses real data)
2. **hull** (merge once with the four sample ships, and again when all are baked)
3. **move** (`SeaMap.Gen` can be merged on its own first)
4. `Sense` of **under**
5. **damage**
6. **guns**
7. The rest of **under**, and **air**
8. **mind**; after merging it, run `seacalib` and start tuning the human factors
9. **view**, **ui**: they do not hold anyone up; merge each piece when it is done
10. **Release**: the person who does the merging runs `tools/export-windows.ps1`. It includes `data/sea` and `phys/sea`, and stops if the ship type table, the charts, the guns or the package of any ship is missing; if both directories are missing it only warns. In the release version `SeaDb.NeedReal` is true: without real data, entering the naval page reports “没有海战资料” (no naval data) and does not quietly start a battle with the sample ships. After exporting, start a naval battle and have a look

The rules groups may merge early: what has not been merged is still a stub, and `seatest` must pass all the same. Only the hash of `same` changes with every group merged; just record the new one. The requirement is that single-threaded and multi-threaded runs are equal.

## 10. Where each ruling is carried out

| Ruling | Interface | Owner |
|---|---|---|
| 1.1 Separate `SeaBattle`, shared physics only added to | `SeaBattle`; `Drag.Air`, `Terminal`, new fields of `AmmoDef` | Contract |
| 1.2 Time step .1, continuous intersection; thinking every 2 and 10 seconds | `SeaC.DT`; `Shots.Fly` uses `WorldAt`; `CaptainEvery ChiefEvery`, `B.Due` | 3, 6, 7; 8 |
| 1.3 Real time, speed settings, automatic slowing down | `SeaC.Speeds Speed0`; `SeaHost.Actual Slow` | Contract, 10 |
| 1.4 Seconds of the web version times 2, time limits 80/120/180 | `SeaC.Limits`, `Options.Minutes`; `seacalib` | 8, 10 |
| 1.5 Each ship has its own era parameters | `ShipKit`, `Navy`, `SeaDb.MakeKit`; `seatest src` checks for era keys | 1 |
| 1.6 Many sides, teams | `SeaFac.Team`, `B.Foe`, `B.TeamOf`; `seatest src` checks for two-sided code | All |
| 1.7 Deterministic, no allocation, one entry point for damage, collect first and settle afterwards | `B.Rng`, `SeaOut.Hurt`, `Collect`, `Settle`; `seatest same alloc` | Contract, 3 |
| 2.1 No health bars, sinking by flooding | `Float Comp Works Cond`, `Fate`, `F.Sink` | 3 |
| 2.2 All ships have compartments, displacement, men; one formula for boarding | `HullDef.Comps`, `ShipType.Disp`, `Crew`, `Guns.BoardOdds` | 2, 1, 5 |
| 2.3 Real armour plus type of steel, oak | `SteelDef Plate`, `Terminal.Oak` | 1, 3 |
| 2.4 Data states its source | the `Src` fields; checked by `seatest sys` | 1 |
| 2.5 One obliquity exponent per ammunition type, thinning air | `AmmoDef.Nx CosMin Graze`, `Drag.Step(…, ro, sn)` | 3 |
| 2.6 Single mounts, real elevation, shared numbering | `MountDef`, `Mnt.El ElWant`, `ShipPack.Which` | 2, 5, 9 |
| 3.1 Real projectiles, bundles | `SeaShot.N Spread`, `Shots.Aim` | 3, 5 |
| 3.2 CIWS by density, missiles really fly, reliability, decoys, channels | `Msl`, `SeaMsl.Reli Decoy Pk`, `Navy.MslOk` | 7 |
| 3.3 Torpedoes really run, submarine depth and battery, sonar | `Torp.Run Depth`, `SubS`, `SensorDef` | 6 |
| 3.4 One detection system, shared within a team with a delay | `SeaSense.Knows Sees`, `Contact.By Err EyeAt Sub`, `ShipKit.CommR CommT Radio Link` | 6 |
| 3.5 Attack only what is visible or the last position | `Sense.Knows`, `B.Fresh`, the last item of section 4 | All |
| 3.6 Separate aircraft and missile tables for naval battles | `phys/sea/air.json missile.json` | 1 |
| 3.7 Real ranges, battlefield set by the farthest | `SeaSkirmish.SpanX` | 8 |
| 4.1 No deployment, orders given while paused | `SeaPlay.Paused` is true at the start; `SeaHost` carries out orders while paused | 10 |
| 4.2 Opening distance, too shallow | `SpanX`, `UnfitX` | 8 |
| 4.3 Funds, 24 groups, 56 ships, 200 ships | `SeaSkirmish.Funds`, `SeaC.Groups PerFac MaxShips`, `Cap` | 8 |
| 4.4 Withdrawal, neither can hurt the other, time limit | `SeaMind.Judge`, `B.LastHarm`, `SState.Fled` | 8 |
| 4.5 Boarding with many sides, recapture possible, no capture within a team | `Link`, `Boarders.Men[side]`, `Crew.Away Taken`, `SeaShip.Own Hands` | 5 |
| 4.6 Surrender depends on the ship itself; scuttling from World War I on | `SState.Struck Scuttled`, `ShipKit.Scuttles` | 5, 3 |
| 4.7 Fix the faults of the web version | “What looks like a fault” in each spec | Every group |
| 4.8 Structure left for coastal guns, no landings | `ShipType.Fixed`, `Hull0.Stone` | Not done |
| 4.9 Trafalgar among the historical battles | `Options.Scenario`, `ScenarioX`, `SeaSetup.Scenario` | 8, 10 |
| 5.1 `data/sea/`, single file ≤ 100 MB | Section 1 | 1, 2 |
| 5.2 Baked offline with the Node of VS Code, `Decim` tried on 4 ships first | `tools/sea/`, the four levels of `ShipPack` | 2 |
| 5.3 Trunnion points, turret numbers, pivots for radars and launchers | `MountDef.P Group`, `ShipPack.Kind` | 2 |
| 5.4 Real full-load displacement, still-water draught | `ShipType.Disp`, `HullDef.Hydro DraftOf` | 1, 2 |
| 6.1 Waves are a pure function | `sim/Sea/Waves.cs`, `sea_wave.gdshaderinc` | Contract |
| 6.2 Its own `SeaStage`, small interface shared by both | `SeaStage`, `IScene`, `Ear` | Contract, 9 |
| 6.3 How far one can see is set by this battle | `SeaStage.Far Show`, `SeaLight`, `Know`, `Contact.EyeAt` | 9, 10 |
| 6.4 Newly drawn things, men in the water conserved | the slots of `SeaViewParts`, `Raft`, `Crew` | 9, 5 |
| 6.5 144 and 60 frames per second | Section 6, group 9 | 9 |
| 7.1 Switch between land and naval, shared settings | `Shell.SeaSetup`, `SeaMatch` | 10 |
| 7.2 Naval keys, written in How to play | `SeaPlay.Input`, `SeaDb.Text` (`text_ui.json`), `SeaCam.Dive FollowPlane` | 10 |
