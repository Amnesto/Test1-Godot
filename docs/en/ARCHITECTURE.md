# Warfront, Godot version: architecture and conventions

English version of [docs/ARCHITECTURE.md](../ARCHITECTURE.md). If the two differ, the Chinese file is the current one.

Goal: remake the web version (three.js, at the time 18 eras of land and naval battles) in Godot 4.8 + C#. All eras share one set of physics. Battles within an era play much like the web version. There is also a free-for-all: 2 to 8 sides, 1v1 by default, teams possible, each side from any nation of any era, with no attention to balance between eras. Both the land and the naval part are finished and now have 20 eras each.

The specs are in `docs/spec/` (read out of the web version's source code, in English). **Read `review.md` first**: it lists the 17 places where the specs are wrong (W1–W17) and the rulings where they contradict each other (C1–C21); it takes precedence. The web version's source code is in `game/js` of the GitHub repository Amnesto/Test1, read-only. When in doubt, check the source.

## 1. Directories

| Directory | Contents |
|---|---|
| `sim/` | The simulation, a pure C# class library that does not reference Godot. Namespace `Era.Sim`; file reading and writing is `Era.Io` |
| `src/` | Godot view, interface and sound. `src/View` view parts, `src/Ui` interface, `src/Dev` small development scenes |
| `shaders/` | Shaders |
| `bench/` | Command-line tools and tests. `Bench.dll name arguments…` calls `Era.Bench.name.Run(string[])` |
| `data/` | Packed data. Code finds it through `Paths.Data` and reads it with System.IO. It does not go through the Godot import |
| `sim/Sea` `src/View/Sea` `src/Ui/Sea` | Simulation, view and interface of naval battles; the data is in `data/sea` and `phys/sea`, the baking and export scripts are in `tools/sea` |

Interface files (the contract): `sim/Core/*.cs`, `sim/Phys/PhysTypes.cs`, `sim/Phys/Phys.cs`, `sim/Data/GameDb.cs`, `sim/Data/PhysDb.cs`, `sim/Setup/Skirmish.cs`, `src/View/Stage.cs`, `src/View/Parts.cs`, `src/Main.cs`. Each module adds its implementation in its own new files with `partial`. **Do not change the contract files.** If a field really has to be added, only add and never change, and say so when handing over the work.

## 2. Units and coordinates

- Metres, seconds, kilograms, joules, radians. x east, z south, y up. The map is centred on the origin. If any side comes from the 2000s or the 2020s the battlefield is 1920×1920 m, otherwise 1200×1200 m. For the edge of the battlefield use `LandData.Radius` of the current battle; index grids by the size of the instance concerned.
- Heading `dir`: forward is `(sin dir, cos dir)`. In local coordinates +x is the **left-hand side**, +y up, +z forward (`p:[x,y,z]` in the JSON as well). Models face +Z. When placing them, only rotate by `dir` about Y; do not use `LookAt`.
- The front face of a mesh is counter-clockwise in the files; Godot wants clockwise. When building a mesh, swap the last two indices of every triangle (`Assets.Mesh` has an example).
- The web version runs 10 ticks per second, here it is 20 ticks per second (`C.DT=.05`). Use `M0.P20` for a chance per tick, and take the square root of a decay factor per tick. Counter-style `%n` has to be converted.
- Vertex colours and material colours are in linear space, unless the description of the file says they are square-root encoded.

## 3. Simulation

`Battle.Step()` is the whole of one tick; see the code for the order. Rules:

1. In the **parallel phase** (`Brain.Men`, `Brain.Act`) the task of a unit writes only the data of its own unit and its own soldiers. Of others, read only `Px/Py/Pz/Pdir` (the previous tick) and columns that nobody changes in this phase. To hurt someone, make a sound or send an event, put it into `U.Out`.
2. The **serial phase** (`Think`, the steps of `ISystem`, the settling in `Phys`, `Commander`) goes in order of unit number and may change shared data.
3. Random numbers come only from `B.Rng(number, purpose)`. `System.Random`, the time and thread numbers are not allowed. On the same machine the same seed must give exactly the same result every time, whatever the number of threads (`Battle.Serial=true` and the parallel result must be identical, and the tests must compare them).
4. No memory allocation per tick: no LINQ, no closures created in loops, lists are reused.
5. There is only one entry point for hurting people, `Battle.Hurt`. `Outcome.Disabled` and `Dead` both count as "dead" in the sense of the web version.
6. Unit brains: infantry, cavalry, guns, elephants and chariots before 1914 use the formation brain (`Form`); modern infantry and gun crews use the squad brain (`Squad`); vehicles and aircraft have one each. The brain is chosen by **unit type**, not by the era of the battle, so they can fight each other in any mix. Code that says "the other side must follow the same kind of rules" is not allowed.
7. There are N factions. `1-side` or "the north side and the south side" must not appear. For "forward" use the unit's heading or `Faction.HomeDir`. Routed men run to their own edge (`HomeX/HomeZ`); if enemies block the way, they go to the nearest safe edge instead.

## 4. Physics (one set for all eras)

See `docs/spec/physics.md`. No names of eras, nations or unit types may appear in `sim/Phys`.

- Physical data (mass, speed, diameter, armour thickness) uses real values, which **must not be changed for balance**. Balance comes only from human factors: aiming error `Sa`, the share of shots that are really aimed `Pa`, loading time, melee skill `SkA/SkD`, morale factors. These are in `KindPhys` and are adjusted by unit type.
- A projectile hits whoever it hits, friends included. Exception: men of the same unit within 4 m of the shooter do not block direct fire (the front ranks clear the muzzles).
- Woods: shells, rockets and vehicles hit real tree trunks; bullets and arrows hit trees with a chance of .013 per metre. Houses, walls, field works and terrain are all real geometry. The ground code `COV` applies only to cover without geometry, such as 2 bushes, 10 rocky ground, 11 yards and 13 paddy fields, and multiplies the exposed area. Do not count it twice.
- For the resistance of masonry to small calibres, use only the size effect of the physics spec; no longer multiply by the web version's .3/.7.
- `Range` is only the upper limit for command and aiming. The projectile itself flies until it stops.

## 5. View

`Stage` updates once per frame: it advances the simulation, interpolates, releases the events that are due, then calls `Frame` of each part in turn. Parts only read the public data of `Stage` and do not call each other's internals.

- `Stage.Ground` is the view's own copy of the terrain state, kept in step with the simulation by events. **Do not read anything in `Battle` that changes** (the simulation runs on another thread). Of `Stage.Units[i]` read only the fixed fields; the changing ones are in `Stage.B.U[i]`.
- To ask the simulation something (routes, whether a target can be hit), use `Host.Ask`; to give orders, use `Host.Post(b => b.Cmd(...))`.
- For things in bulk use `RenderingServer` and `MultiMesh`, not one node per man. Instance data is written straight to video memory in the manner of `Batch` (Troops.cs).
- Draw only what is in the camera (`Stage.Sees`), choose the mesh level by distance, and use separate low-level meshes for shadows.
- `Unload` must release every Rid and node the part created.
- Global shader parameters are created and updated by `SkyPart` (`src/View/Globals.cs`): `g_time g_wind g_sun g_suncol g_night g_wet g_snow g_noise g_soil g_dust`.
- Picture target: the same as the web version or better. At 2560×1440 on an RTX 5070 Ti, a scene with ten thousand men runs at no less than 60 frames per second.

### What happened before the view opened

The view may open later than the battle (the `t=` run-ahead, the battle behind the menu, a change of quality). The rules:

- `SimHost.Past` holds the events from before the takeover. `Stage.Open` updates `Ground` from them, picks the ones that leave traces for `Stage.Past` (craters, scorch marks, fires, flares, arrows stuck in the ground, blood), and puts those that gave off smoke in the last 36 seconds into `Stage.Fresh`. The parts fill these in during `Load` and **do not play them as new events** (no sound, no flash).
- Changing quality: `Stage.Old` is the one being replaced. It is still alive during `Load`, so its textures can be copied (this is how the wear of the grass is carried over). Before the change, wait for `Host.Quiet`; in the frame of the change, `Follow(old)` takes over the events not yet played.
- There are only these places where parts read each other directly: `HousePart.Smokes` (chimneys and camp fires; no smoke if `On` is false) and `HousePart.Puffs` (the dust thrown up by collapses in this frame, `C` is the colour) for `FxPart`; `RigPart.Seats` for `TroopPart` (so the order is House → Rig → Troop → Fx); `SkyPart.Lamp` is the sun's light; `TroopPart.Muzzle(man)` is for effects and sound.
- Where men who sit in vehicles, in aircraft or on gun-team horses are drawn is decided by `RigPart.Seats`: the brain must set their `M.St` to `Do.Off`, otherwise they are drawn twice.

Several views can be alive at the same time (the old one not yet cleared away while the new one is already loading), so shared things are released by counting their users: models `RigLib.Open/Close`, plant meshes `Trees.Open/Close`, unit types `Assets.Hold/Release`. Always get shaders with `Assets.Gd("file name")` or `Assets.Code(code)`; they are built only once, and nobody may `Dispose` them. When the main thread waits for a background task, use `Assets.Join` (it clears the render queue while waiting; a plain `Wait` deadlocks).

### Event table

See `sim/Core/Events.cs` for the field names. `P` is the place (world coordinates, always to be filled in unless it says "not needed"), `V` is speed or direction. If there is no A, B or C, fill in −1; **do not leave 0** (0 is unit 0, man 0, ammunition type 0).

**Already sent by someone** (physics, terrain, rules):

| Event | Sent by | Fields | View | Sound |
|---|---|---|---|---|
| Impact | Phys.Settle | A what was hit: 1 ground 2 water 3 wall 4 trunk 5 stone 6 low wall, sandbags 8 vehicle hull; B projectile number C ammunition type V speed F remaining energy J; G 0 stopped 1 went through | Fx; stuck arrows | yes |
| Ricochet | Phys.Settle | A 1 ground 2 water (or a hard object) C F, V speed after bouncing off | Fx | yes |
| Splash | Phys.Settle | C F, G calibre | Fx, Water | yes |
| HitMan, HitShield | Phys.Settle, Phys.Melee | A unit B man C ammunition type (−1 is a melee weapon) V F, G part of the body (HitShield: 1 went through) | Fx (blood, stuck arrows), Troop | yes |
| Clash | Phys.Melee | A unit B man (−1 when hacking at a vehicle) | Fx | yes |
| Fall | Battle.Hurt | A unit B man | Fx, Troop | yes |
| Neigh | Bodies.Hit | A unit B man | none | yes |
| Boom | Phys.Blast | A ammunition type (−1 none) B number in `Bursts` C 0 ground 1 air 2 indoors 3 in water 4 buried; F equivalent in kg G crater radius | Fx, plants, men duck | yes |
| Airburst | Phys.Settle | A unit C ammunition type F kg G number of balls V | Fx, men duck | yes |
| Fire | Phys.Blast (Heat) | A unit F radius G burns for how many seconds; V longer than 2 is one jet of a flamethrower, which lands at P+V | Fx, plants | yes |
| FireOut, Ignite, WallHit, PanelFall, RoofFall, Raze, Core, Crater, WireCut, PillHit, FortWall, WallCut, TreeFall | LandState | See Events.cs; `LandState.Apply` carries them out | Ground, plants, houses, Fx | yes (not Crater; the explosion has already been heard) |
| Flare | Sight.Look | A unit P where it opens (95 m up) V drift speed F burns for how many seconds | Fx | yes |
| Capture, Over, Msg | Rules | See Events.cs | Interface | Capture and Over: yes |
| Goal | Rules/Goals.cs | See Events.cs. The circle drawn by the interface reads `Goals` in the snapshot directly and does not depend on it | none | none |

**Not sent by anyone yet; whoever writes the brains must send them** (view, sound and interface are already connected; fill in the fields as given here):

| Event | When | Fields |
|---|---|---|
| Shot | One man fires a shot or an arrow (in his own `U.Out`); also used for every round of vehicle machine guns and aircraft guns | A unit B man (−1 for weapons on vehicles and aircraft) C ammunition type P muzzle V direction out of the muzzle (any length) |
| Gun | A gun or a tank's main gun fires once | A unit B which gun C ammunition type P muzzle V direction; canister S="can" F=number of balls |
| Launch | A rocket launcher, missile, mortar, rifle grenade or aircraft rocket is launched | A unit B man (−1 if none) C ammunition type P V. If you send this, do not send Shot as well |
| Throw | A javelin, stone or hand grenade leaves the hand | A unit B man C ammunition type P V. One burst of a flamethrower: S="flame" F=range in metres V=direction, and also call `Phys.Heat` |
| Volley | The officer calls a volley, once at that moment | A unit P centre of the unit |
| Arrow | The single sound of an archer unit's volley, not one per arrow (send Shot for each arrow) | A unit B any one of the archers C ammunition type P V |
| HullHit | Hit on a vehicle hull without penetration | A the unit hit C ammunition type F calibre in mm P point of impact V incoming speed |
| HullPen | Penetration | Same as HullHit; the hole is also recorded in `VehRec.Holes` (hull coordinates), from which a view opened later fills it in |
| HullDead | The vehicle is finished, once | A unit P |
| Cookoff | The ammunition explodes and the turret is blown off | A unit P. Also call `Phys.Explode` |
| TrackOff | A track or wheel is broken | A unit P V outwards |
| Bail | The crew abandons the vehicle | A unit P hatch. After this, put the survivors outside the vehicle |
| AirHit | An aircraft is hit | A unit B which aircraft P V F calibre in mm |
| AirDead | An aircraft is shot down and starts to fall, once per aircraft | A unit B which aircraft P V speed at that moment |
| Bomb | A bomb is released | A unit B which aircraft C ammunition type P V |
| Eject | Parachute jump or ejection | A unit P |
| Break, Rally | Morale breaks; the unit forms up again | A unit P centre of the unit (if left out, the unit's position is used) |
| General | A general or company commander falls | A unit P |
| Charge | The moment a charge begins | A unit P |
| Horn | An order by horn or drum | A unit |
| Cheer | Cheering after a victory | A unit |
| Scream | A man who is wounded but not dead cries out | A unit B man P |
| Trumpet | An elephant trumpets when frightened or charging | A unit B any one of the men on the elephant (−1 means the first elephant) P |
| Door | A door is broken or blown open | A house P doorway V inwards |
| Kick | One kick at a door (it did not open) | A unit B man P doorway V inwards |
| Chip | An order cannot be carried out and the player must be told why | A unit C=(int)Why, or S=text. P is not needed |

Every projectile must have a matching Shot, Gun, Launch or Throw, otherwise it appears out of thin air. The other way round, whoever sends the event must really call `Phys.Fire`.

## 6. Command line

```
. D:\Claude\tools\env.ps1                                       # needed at the start of every PowerShell command
dotnet build <project>\bench\Bench.csproj -c Release -v q --nologo
dotnet <project>\bench\bin\Release\net10.0\Bench.dll landtest <project>\data
& D:\Claude\tools\g.ps1 -Dir <project> -Build -Res 1600x900 map=m095 side=wb:ww,wd:ww 'cam=0,60,200' 'look=0,0,0' 'shot=D:\...\a.png'
```

`g.ps1` compiles (`-Build`), runs, filters the output and stops on a timeout. At most 3 Godot processes run at the same time; `-Solo` runs alone (for measuring the frame rate). Arguments after Godot has started:

| Argument | Meaning |
|---|---|
| `dev=class name` | Run only the small scene from `src/Dev` |
| `map=m000` or a place name | Start a battle directly. The map table is in `data/land/maps.json`; maps with `ww` equal to 1 are modern maps |
| `side=nation:era[:funds],…` | The sides, 2 to 8, eras may differ. Example: `fr:nap,wd:ww` |
| `story=waterloo` or `story=trafalgar` | A historical battle; `side` is not needed. On land add `map=滑铁卢 hour=14 sky=Dull` (滑铁卢 = Waterloo), at sea add `sea=nap_2` |
| `cam=x,y,z look=x,y,z` | Fixed camera |
| `shot=path` | Draw up to frame `wait` (default 45), save an image and exit |
| `bench=seconds` | Measure the frame rate, then exit |
| `t=seconds` | First advance the battle by this many seconds in the background |
| `parts=Sky,Terrain` | Use only these parts |
| `q=0..3` `qfar=0.25..4` `hour=0..24` `sky=Sun/Clear/Dull/Mist/Rain/Snow` `seed=` `pause` `fog` `speed=` | Quality, multiplier for the fixed detail distances on land, time of day, weather, seed, pause, fog of war on, speed |
| `sea=chart key` (`sea=1` is the first) | Start a naval battle directly. `side=nation:era[:funds][/team number][=ship type*number+…],…`, example: `side=xj:w2=xj_yam*2+s_dd*4,xb:w2/2`; a mistake gives an error and exits. Also `min=` time limit in minutes, `sep=` opening distance in metres, `wind=` wind speed in knots |
| `ship=ship number,distance,bearing,depression` | Naval camera pointed at one ship (bearing in radians, depression in degrees) |
| `stub=name,…` `vstub=1` `parts=` `viewport=2560x1440` | Which of the naval systems use stubs; the view uses stubs; use only these parts; the size to draw at when measuring the frame rate (`bench=`) |

## 7. Free-for-all rules

- 2 to 8 sides; the number is chosen before the start, 2 sides (1v1) by default. Each side is "nation + era", chosen freely from all land eras, and repeats are allowed. `vs/not` is ignored; only `eras` counts.
- Teams are possible (the same `Team` means one team, -1 is a side on its own): 1v1, 2v2, 3v3, 4v4, one against several, or every side for itself. Members of a team share vision, do not attack each other, and win or lose together.
- Exactly two teams (1v1, 2v2, 1v3…): an ordinary battle between two armies, with the same deployment, objectives and victory rules as a skirmish within one era. Both the meeting engagement and attack and defence can be chosen (`Rule.Meet`, `Rule.Hold`). The sides of one team are placed next to each other in their own half.
- Three teams or more (`Rule.Brawl`): spread at equal angles around the centre, 430 m from the centre, facing the centre of the battlefield, members of a team next to each other. At deployment the whole circle is turned, and the angle is picked at which the sides see least of each other and fewest men stand in water. There is one objective in the middle: weight of presence = the unit's cost × the share remaining ÷ its own side's total value at the start of the battle. If one team's weight is more than 1.7 times the sum of the others and it holds for a full 90 seconds, it wins. A complete ranking is given.
- Default funds: 10000 for 2–3 sides, 8000 for 4–5 sides, 6000 for 6–8 sides; each side can be changed separately. The unit limit follows each side's own era (16 or 26). With more than 12000 men on the whole field, the sizes of the units from before 1914 are scaled down in proportion. Any map can be chosen.
- Deployment: each side uses the manner of its own era (formed up in ranks before 1914, spread out later). In a battle of two teams, if only one side is modern, the deployment zones of both use the modern distances.
- Fighting strength is "value now ÷ own value at the start of the battle", so no prices have to be compared between eras; a team's strength is the average of the sides in it. Each side breaks at the threshold of its own era (.34 before 1914, .30 after); once it breaks, its remaining units rout. The battle ends when only one team is left; when time runs out, the one with the higher strength wins.
- No protection at the start, no shortened weapon ranges, no extra funds by era. That battles between eras are unfair is intentional.

## 8. Coding style

- The same as the existing code: compact, short names, short comments in Chinese that only say "why" and give units. Leave no TODOs, placeholders, fake data or commented-out code.
- Errors must not be swallowed silently: if data is missing, throw an exception or print it clearly while loading.
- Write tests as `bench` commands: return a non-zero value on failure, finish within one minute, and print numbers that can be understood.
- Interface text is in Chinese, in plain words. The English translation is kept separately, see section 10.

## 9. Naval battles

The rules, the division of work, the thread rules and the tables of events and orders are all in `docs/spec/naval/teams.md`; where there is a contradiction, `docs/spec/naval/decisions.md` takes precedence. This section only says how it is separated from the land part.

- **Two simulations, one set of physics.** `SeaBattle` (`sim/Sea/Core/SeaBattle.cs`) and `Battle` do not reference each other. They share `Drag`, `Terminal`, the ammunition table, `Rand`, and the types for events and weather. These files may only be added to, and the results on land must not change (the three hashes of `phystest same`).
- **Different time steps.** Naval `SeaC.DT = .1` seconds, land `C.DT = .05` seconds. Naval speeds are 1, 5, 10, 20 and 30, default 10. If the computer cannot keep up, `SeaHost` slows down by itself; `Actual` is the speed really reached.
- **The same rules as on land**: identical results in serial and parallel, no memory allocation per step, random numbers only from `Rng`, only one entry point for damage (`SeaOut.Hurt`). One more: damage within a step is collected first and settled once per ship at the end of the step, so ships with low numbers gain no advantage.
- **The nine systems can be replaced one by one**: `SeaParts` is first filled with stubs; each group implements the matching `partial … Reg` in its own directory to put in the real one. `stub=guns` puts the stub back for one of them, to tell whose fault something is.
- **Waves are a pure function** (`sim/Sea/Waves.cs`). Simulation, view and shader (`shaders/sea_wave.gdshaderinc`) use the same formula and follow battle time. The heave, pitch and roll of the ships are computed by the simulation; the view only interpolates.
- **The view has two Stages**: `Stage` (land) and `SeaStage` (naval) both implement `IScene`. Sky, particles and lights know only `IScene`; sound uses `Ear`. When changing these shared parts, check both. `SeaStage` moves the far clipping plane out when it opens (`Lens`) and puts it back when it closes.
- **The interface has one Shell**: `Shell.Now` is the battle being fought (`IPlay`), `Shell.OnSea` says that this page is a naval one. `Shell.Play` means only the land kind. The naval half is in `src/Ui/Sea/ShellSea.cs`.
- **The coordinates are the same as on land** (x east, z south, y up, forward is `(sin, cos)`), with the origin at the centre of the battlefield and the mean water surface at y = 0. In ship coordinates +x is port and +z is the bow, with the origin amidships at the design waterline. Ship mass is in tonnes.
- **Self-checks**: `seatest` (the contract, run at every merge), `searun side=fr:nap,gb:nap say=1` (watch the course of a battle), `dev=SeaUiTest out=directory` (opens the view and goes through the interface once).

## 10. Interface language

- Code, data, events and saves are always in Chinese; **do not write English branches**. Text is translated only when it is shown: `Lang` (`sim/Text/Lang.cs`, pure C#) looks it up, and `Tongue` (`src/Ui/Tongue.cs`) connects it to Godot's translation system, so `Label`, `Button` and tooltips change by themselves.
- Godot does not translate text you draw yourself with `DrawString`. Write it as `Lang.T("…")`, and measure the translated text too. Use `Tongue.Short` for unit names on cards, `Tongue.Has` for searches (it finds both Chinese and English), and `Tongue.Wrap` for long tooltips that need line breaks.
- Compare, save and look things up only with the Chinese original, never with the translation.
- The translations are in `data/lang/en/*.json`, as `"中文": "English"`. Changing parts are written `{0}`; the syntax is at the top of `Lang.cs` and in `docs/en/TRANSLATING.md`, which also has the terms. If a whole sentence has no translation, it is split at the punctuation and translated piece by piece; whatever cannot be translated is shown in Chinese.
- Finding gaps: `Bench.dll langtest` checks the rules and the data. `dotnet run --project tools/lang -c Release -- check` also checks the text in the code, `missing table.tsv` lists what is missing, `merge table.tsv translation.tsv file.json` takes the translations in, and `try en 'a sentence'` shows how something is translated. An interface self-test with `lang=en` reports missing translations when it exits, and `words=file` writes out every sentence shown with its translation.
- On the command line, `lang=en` or `lang=zh` applies to that run only and does not change the user's settings. On this machine `data/` is excluded from git, so new language files need `git add -f data/lang`.
- To add another language: create `data/lang/<code>/`, add a line to `Lang.All`, and fill it in as described above. The buttons in the settings and the main menu are written for Chinese and English only and would have to become a list.

## 11. Map corrections

`data/land/mNNN.land` and `.view` were baked from the web version. **Do not change the files**; they are corrected in memory after loading. The order is in `LandData.Mend()` (`sim/Land/LandData.Mend.cs`): move things that are in the wrong place → line bridges up with the river and the road → smooth the roads → add houses and city walls (`LandData.Fill.cs`) → shape terraces → pave the bridgeheads → move houses off roads, water and bridges → even out slopes → work out the ground codes again → build the wall tops (`LandData.Wall.cs`) → clear trees that stand in houses, roads or walls. The simulation and the view both use this one copy, so they always agree; the layers that are only for drawing (trodden ground, road surface) are worked out on the spot by `LandData.Tread` and `LandData.Roads`.

- **Bridges**: the deck is lined up with the road and the river, both ends rest on the banks, and the bridgeheads meet the road at the same height. Boats under a bridge mean a pontoon bridge: they carry the deck.
- **City walls**: men can stand on top. A wall whose `House.Top` is not null can be manned: the walkway, parapet, stairs and gatehouse are all in `WallTop`, and the pieces of one wall are strung together in a `WallRun`. A man belongs to one piece (`M.In`) and may walk onto the other pieces of the same wall; `M.Fl` is always measured from the base of the piece he belongs to. Walking, firing places and ladders are in `Walls.cs`, the orders for attack and defence in `Chief.Wall.cs`. When a piece is shot down, the men on it fall and the walkway is cut there.
- **Houses**: the look for each era and region is chosen in `LandData.Local.cs` (`House.Look`). The meshes are built when the battle starts (`src/View/House/Homes*.cs`, `Roofs.cs`, `Ramparts.cs`, `Ladders.cs`) and are not in the data packs. To add a look: recognise it in `LookOf` and add a builder in `Homes`.
- **Plan pictures**: the map menu uses `data/land/plan/mNNN.webp` and falls back on the old picture in `.view`. After changing a map, take the picture again: `dev=MapShow maps=m000,m001 views=plan hour=11 sky=Sun out=<folder>` with a 1240×1240 window, then copy the results into `data/land/plan`.

Checks to pass after changing a map: `Bench.dll mapcheck` (159 maps: bridges, roads, houses, walls and trees do not overlap, and doors can be reached), `walltest` (holding a wall, ladders, breaches), `navtest`, `landtest`, `roomtest`, `presstest`. To look into one map use `mappeek m001`, `mapascii m001`, `wallpeek m038`, `gatepeek m046`, `housepeek m071 105`, `deploypeek m001 t=180`; to photograph it use `dev=MapShow maps=m001 views=all,bridge,gate,wall,stair,town,house,look out=<folder>`.
