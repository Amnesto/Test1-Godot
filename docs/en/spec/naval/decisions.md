# Naval battles: common rulings

English version of [docs/spec/naval/decisions.md](../../../spec/naval/decisions.md). If the two differ, the Chinese file is the current one.

Where the specs contradict each other, or leave a question open, this document decides. The principles are the same as on land: one set of real physics for all eras; real values must not be changed for the sake of balance, only the human factors may be adjusted; results within an era are close to the web version ([`baseline.md`](../../../spec/naval/baseline.md)); balance between eras does not matter, but battles between eras must be playable, must come to an end and must not cause errors.

## 1. General

1. **A separate `SeaBattle`** (`sim/Sea/`), not packed into `Battle`. Pure physics is shared: `Drag`, `Terminal`, the ammunition table, `Rng`. Shared files may only be added to, and the results on land must not change; run `phystest physdbtest` at every merge.
2. **Time step** `SeaC.DT = .1` seconds. Within a step, the intersections of projectiles, missiles and torpedoes are worked out along the continuous path; they must not pass through anything. Captains think once every 2 seconds and fleet commanders once every 10 seconds, staggered by ship number.
3. **All times are real, at 1×.** The `MV`, `GN` and `AV` of the web version are dropped. Speed settings are 1, 5, 10, 20 and 30, default 10. When the computer cannot keep up, the speed drops by itself, and the interface states the speed really reached.
4. When comparing with the web version, multiply its seconds by 2 (its ship speeds and loading are both twice as fast). The time limit options of 40, 60 and 90 minutes become 80, 120 and 180 minutes of real time, default 120.
5. **Each ship has its own era parameters**; an era switch for the whole battle is not allowed. Every item in the web version's `EV`, `S.old` and `E.ww/w2/cw` must be assigned to the gun that fires, the ship that observes, the ship that is hit or the men on board. Without a piece of equipment there is no such ability; default values must not stand in for it.
6. Any number of sides, with teams possible. `1-side` and arrays of length 2 must not appear. To tell friend from foe, ask only `Foe(a,b)`.
7. Determinism, identical results in serial and parallel, no memory allocation per step, only one entry point for damage: as in section 3 of ARCHITECTURE. Settling ships with low numbers first would give them an advantage, so all damage within one step is collected first and then settled together.

## 2. Ships and damage

1. **There are no health bars.** The state of a ship consists of: flooding by compartment, buoyancy and stability, fire, gun mounts, propulsion, rudder, masts, sails and oars, command, magazines, and the men on board. The “Ship status” in the interface is worked out from these. Sinking is caused by flooding, capsizing, breaking up or a magazine explosion, and the time it takes is worked out from the amount of water taken in, without speeding it up.
2. All ships have compartments, displacement and men. Ancient ships have soldiers, rowers and sailors; the crews of modern ships can also fight when boarded. The same formula is used for all: number of men able to take up arms × skill × weapons × morale × difference in freeboard.
3. Armour uses the real thickness plus the type of steel (wrought iron, compound, Harvey, Krupp, homogeneous and so on) and connects to the existing `Terminal`. The “wrought-iron millimetres” of the web version are used only for checking. The wooden hulls of old ships use the real hull thickness and the strength of oak.
4. Real data goes in `phys/sea/*.json`, and every number states its source or is marked “估” (estimate). Public sources may be looked up with a web search; downloading files is not allowed. What cannot be found is estimated from similar ships and marked as such.
5. One obliquity exponent for each type of ammunition. The air model for land does not change; naval trajectories use air that gets thinner with height, through an added optional parameter whose default is the same as before.
6. From the start, gun batteries are split into single mounts, each aimed and damaged separately, with the barrel raised to its real elevation. The numbering of turrets and parts is one set, shared by the rules and the view.

## 3. Weapons and detection

1. Broadside guns, ballistae, bows, main guns and secondary guns all fire real projectiles, and hits are decided by geometry. Human errors (ranging, aiming, correcting fire) depend on the gunners and the fire-control equipment. A large number of small projectiles in one volley (arrows, canister, automatic guns) may be treated as a “bundle”: one trajectory per bundle, with the expected number of hits worked out from the spread and then sampled.
2. For small-calibre anti-aircraft guns and CIWS, hits are worked out from the density of the bundle. Surface-to-air and anti-ship missiles really fly; whether they hit depends on the terminal error and the fuze. Reliability belongs to the weapon; jamming and chaff act on the seeker. The limits on the number of channels stay as they were.
3. Torpedoes really run, with range, speed and depth setting; whether one passes under the keel is decided by the depth setting and the draught. Submarines have depth, diving speed and batteries. Sonar is worked out from noise, distance and water conditions.
4. **One detection system for all eras**: visual, radar, passive electronic surveillance and sonar, each worked out from the equipment, the height of the aerial or masthead, the size of the target, the horizon, the weather and day or night. A team shares what it sees, with a delay that depends on the means of communication (flags, radio, data link).
5. Captains and fleet commanders may use only targets that can be seen, or the position where they were last seen.
6. Aircraft and missiles get separate real naval tables (`phys/sea/air.json`, `missile.json`); the numbers for land are left alone.
7. Ranges are real values. The size of the naval battlefield is taken from the ship in the battle that sees farthest and the one that shoots farthest; see the next section.

## 4. Opening, rules, AI

1. There is no deployment phase: choose a formation; the battle starts paused, and orders can be given first.
2. Opening distance: within an era, by the chart and the era table (once real ranges are used and have become longer, the opening distances from World War I on must grow with them; the group for fleet selection and AI sets them and checks them against the time of the first casualties in the baseline). For mixed eras, take the geometric mean of the distances of the sides. The battlefield radius is the largest of all sides. When a chart is not deep enough for the ship with the deepest draught, mark that chart as “too shallow” and give the reason.
3. Funds: 6000 for 2 to 3 sides, 4000 for 4 to 5 sides, 3000 for 6 to 8 sides. At most 24 groups and 56 ships per side; at most 200 ships on the whole field, and anything above that is shared out equally between the sides.
4. Withdrawal: within an era, by the loss ratios of the web version; mixed battles follow the rules of the land free-for-all. Ships that withdraw count as having broken off, not as sunk. When neither can hurt the other: if for 15 minutes neither side has caused damage although both are within range, it is ruled that they break off, and the winner is decided by the remaining cost. There is also an overall time limit.
5. Boarding: when three or more sides are tangled together, everything is settled at once in each step, and the ship goes to the side that controls the deck at the end; it can be recaptured. Members of one team do not capture each other's ships.
6. Surrender depends on the ship itself: it strikes only when it has no means of fighting back, its morale has broken and an enemy is able to come and take it over. Ships from World War I on that have no means of fighting back are abandoned and scuttled.
7. All the faults of the web version are to be fixed: only a quarter of the ships pick a new target, boarding does not reduce the gun crews, fire ships stop working after they are lit, ships see too far at night after the weather is changed, the “Starboard column” is on the left. After fixing them, use the human factors to bring the results back close to the baseline.
8. Coastal guns are not done in this stage, but the structure is left ready for them (treated as ships that do not move). Landings are not done.
9. Trafalgar goes among the historical battles on the skirmish page.

## 5. Data and models

1. Packed data goes in `data/sea/` (`db.json` ship types and nations, `maps.json` charts, `text.json` text, `ship/` meshes, `tex/` stern images and flags). It is published with the repository, and no single file is larger than 100 MB. `data/` (except `data/local` and `data/phys`) is already in the repository; every working directory has its own copy and changes its own, and they are brought together by merging commits. The comparison data for this machine is only in `data/local` of the main working directory; read it by absolute path.
2. Ship meshes are baked offline with the Node that comes with VS Code on this machine, without opening a browser. The generator reads the source code of the web version, and not one byte of the web version may be changed. The baking scripts and the notes needed for them go in `tools/sea/` of the project. The two middle levels are reduced with `Decim`; try it on 4 ships first. Stern images use a base image, with the name written on at run time.
3. The meshes must have trunnion points (for raising the barrels), a separate number for each turret, and pivots for radars and missile launchers.
4. Mass is the real full-load displacement, with a column of its own; the still-water draught equals the draught of the ship type.

## 6. View and sound

1. **Waves are a pure function**, `sim/Sea/Waves.cs`. Simulation and view both use it, and the waves follow simulation time. Roll, pitch and heave are worked out by the simulation.
2. Naval battles have their own `SeaStage`, snapshots and event table. For the sky, particles, lights, sound and quality settings, a small interface layer is drawn out and shared by both; the behaviour on land must not change.
3. The farthest visible distance is set by the ship that sees farthest in this battle, and the fog and the far clipping plane follow it. Targets beyond visual range are drawn on the minimap and on the labels according to the source of detection.
4. To be written from scratch: the sea surface, under water, wakes, water columns, the shader for ships (shell holes, scorch marks, wetness), wreckage and broken ships, men in the water and lifeboats (the number of men matches the simulation and is conserved; rescues are written into the battle report), coasts.
5. 2560×1440, quality 2: a whole battle within one era at no less than 144 frames per second, 8 sides with 200 ships at no less than 60 frames per second.

## 7. Interface

1. At the top of the free-for-all page there is a switch “Land / naval”; the number of sides, the teams, you or the AI, and the difficulty are all shared. The default is 1v1. The naval skirmish has a page of its own, and its flow follows the web version.
2. Keys in naval battles follow the web version (Y smoke screen, H dive and surface, number keys select groups). Where they differ from land, this is written in “How to play”.

## 8. To-do items carried over from land

- In indirect fire at short range, howitzers elevate too steeply (the 25-pdr gun is close to vertical; the real gun goes to about 45 degrees at most). Deal with it in the calibration step: when the elevation exceeds the limit of the real gun, switch to the low trajectory or a smaller charge; after the change, rerun the modern duels and the comparison of full battles.
- The models of the Stokes mortar and of the Russian and Austro-Hungarian mortars have no stand; add it when the models are baked.
