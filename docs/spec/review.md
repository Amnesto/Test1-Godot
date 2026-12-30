# Review of the nine specs (completeness critic)

Scope: data, sim_core, sim_modern, vehicles_air, ai_ui, land, assets, visuals_godot, physics. All nine were read in full.
Source root: `D:\Claude\Test1-main\game\js\`. Spec references are `file.md:line`, source references `file.js:line`.
Method: source lines were opened and compared by eye with the spec text. **No code was run**: no browser, no battle, no Godot.
Result: 63 claim groups compared (one table row = one group, most hold several numbers). 46 agree with the source (section 2), 17 contain an error in at least one spec (section 1). The four sim specs are accurate on formulas; the errors are mostly conventions (axes, tick, names), margins and export lists.

---

## 1. Wrong claims, with the correct value

| # | Spec | Claim | Correct | Source |
|---|---|---|---|---|
| W1 | assets.md:24 | web sim tick is 20 Hz, `DT=0.05` | **DT = 0.1 s, 10 Hz**. 20 Hz is only the port target. The clock formula `now=s.t-DT+al*DT` is right | sim.js:5, w1_tow.js:3, main.js:63, view.js:95 |
| W2 | data.md:478 | weapon position `p` = [right, up, forward] | **[left, up, forward]**. The source comment "右,上,前" (w1_arms.js:32) is itself wrong; the maths is `X=x+cos*p0+sin*p2`, i.e. +x is the left hand | w1_geo.js:2, w1_vsim.js:40 |
| W3 | sim_modern.md:209 | squad crew offsets are [right, forward] | **[left, forward]** (`gx+c*p0+s*p1`, same transform as formation slots) | w1_sim.js:55-56 |
| W4 | vehicles_air.md:21 | codes 3/5 "mud or paddy", 10 "tall crop", 13 "rubble/rock", 14 "no helicopter landing" | 3 浅水, 5 沼泽, **10 乱石坡, 13 水田, 14 疏林**. Full list: 0 空地 1 树林 2 灌木 3 浅水 4 深水 5 沼泽 6 道路 7 桥 8 房屋 9 矮墙 10 乱石坡 11 院落 12 冰面 13 水田 14 疏林 15 工事 | tac.js:5 |
| W5 | vehicles_air.md:154 | nav speed table: code 8 blocked | the row is zero but is overridden to **1** for every class; houses block through their boxes | w1_nav.js:6, 14 |
| W6 | vehicles_air.md:155 | building box INF, within 3.4 m +3 / +.6 | cell centre within **2.6 m** of an intact box: INF for all classes; 2.6 to **3.8 m**: +.6 man, +3 others. sim_modern is right | w1_nav.js:13, 16; w1_land.js:76 |
| W7 | land.md:325 | inside a box INF, margin .4: man +.6, others +3 | same as W6 (`e=.4`, tests are `2.6` and `e+3.4`). Wreck margin is .8 | w1_nav.js:8, 13, 16 |
| W8 | land.md:293 | push-out body radius infantry .42, horse .8, elephant/chariot 1.9 | **foot .36, horse .75, gun 1.1, elephant 1.7, chariot 1.9** (sim_core.md:692 is right). Trunk factor .75 is right | sim.js:218, 274; big.js:74 |
| W9 | data.md:485, 834 | no roof or belly armour exists, turret/hull split missing, roof must be written by hand | a rule exists: **top/bottom = .45*rear, track = 1.05*side**, then `*(.90+.24r)/max(.28,cos)^.85`; hull, track and turret boxes are separate in `BOX`. Only separate turret *thickness* is missing | w1_dmg.js:71; w1_box.js |
| W10 | physics.md:984 | "blast and round shot already hit both sides in the web game" | true **only for 1914+** `boom` (own side x.85). Pre-1914 ball, shell, HE, shrapnel and canister all skip the own side | sim.js:283, 285, 289, 293, 296, 300; w1_sim.js:288, 300 |
| W11 | physics.md:961 | web ranges are not compressed for bullets | they are compressed: L7 machine gun 540 m, Tiger tank gun 1000 m, TOW-2 1500 m. data.md:895 is right | w3_arms.js:18, 51; w2_arms.js:63 |
| W12 | physics.md:623, 703 | rank target has lateral fill .72; test line has .6 m spacing, 1.0 m depth | formations stand at **.78 x 1.05 m**; a .48 m man gives fill **.62**. All pa/sa fits for formation weapons used a target about 17 % too dense per rank: refit | sim.js:44; physics.md:178 |
| W13 | sim_core.md:714 | a collapsed house changes ground code 8 to 10 | dead code: `codes()` never writes 8, so the loop does nothing. land.md:424 is right. The port must write rubble (10) itself | ruin.js:71, land.js:75-87 |
| W14 | physics.md:649 | morale per casualty is sim.js:188 | it is sim.js:**189** (values are right) | sim.js:189 |
| W15 | visuals_godot.md:625 | export weapon meshes "for k in GUN8" | `GUN8=Object.keys(F)` is evaluated when w1_gun.js loads, before w2_gun/w3_gun/w2_mount add their guns: it holds **WW1 guns only**. Import all of them, then use `Object.keys(F)` (assets.md:542 is right). Following visuals silently loses every WW2 and Cold War hand weapon | w1_gun.js, `export const GUN8` |
| W16 | visuals_godot.md:628 | `BQ` (bevel level) is in w1_geo.js | it is exported by **bevel.js** (assets.md:478 is right) | bevel.js, `export const BQ` |
| W17 | physics.md:650 | blast suppression "heavy .8*kg^.33 style, table sim_modern 20.2" | **`clamp(7*kg^.42, 6, 46)*(1-d/(1.9R))`** (sim_modern.md:310 is right) | w1_sim.js:289 |

Size units: data.md:222 "599 MB" and visuals_godot.md:622 "571 MB" are the same 599,168,751 bytes (571.4 MiB).

---

## 2. Claims checked and found right

| Topic | Values confirmed | Source |
|---|---|---|
| Projectile speeds | bolt 62, jav 21, stone 38, bola 19, arrow 46, pilum 21 | sim.js:20, 178, 186 |
| March speeds, fatigue | foot 1.75/3.4/3.9, horse 2.6/5.6/8.6; .0088/.007/.0045 | sim.js:103, 143 |
| Charge shock | 17 cavalry, 12 foot, flank 1.5, rear 1.9 | sim.js:162 |
| Fire odds | `.36e^(-d/38)+.012`, `.17e^(-d/95)+.02` (range>150), `.30e^(-d/52)+.012` | sim.js:178 |
| Pilum | `.40e^(-d/34)*parr^.45`, 42 m, .62 rear rank | sim.js:186 |
| Casualty morale, rout | 1.25/1.55, 1.45/1.75; 14 (garrison 5) | sim.js:189, 194 |
| Melee | `.15*at/df`, 1.35+.7r, .55 galloping, all factors | sim.js:229 |
| Crowd | .265, capsule .40 x .80 | sim.js:265 |
| Guns | canister 40/14, .085/.05, `.42e^(-d/200)`; spread .0095/.030; energy 7, -1.5 per man, x.965 | sim.js:292-300 |
| Shrapnel, MG | slope .17/.25, L 34/25; `.17e^(-d/120)+.018` | sim.js:279, 288 |
| Formation victory | point 1.7x and >30 for 20 s, hold 60 s; Waterloo .34, 80 s | sim.js:306-319 |
| TV, COV | all 16 rows | tac.js:7, 9 |
| 8 m nav | 176, -704, margins 3.2/3/1.5, x1.35 | tac.js:16, 35-43 |
| Shot table `PH` | S12, bw_how, fz_art, uz_art and others | ruin.js:7-13 |
| Poncelet, drag | formula, Cd .38/.8 | ruin.js:15, 17 |
| `FT`, `WMAT` | all rows | ruin.js:26, ruinmat.js:5-14 |
| guns.js `ARM` | bw_how, fz_art, br_art, uz_art | guns.js:13-39 |
| Squad speeds, posture | 1.55/2.7/4.1/2.0/.62; 1/.56/.30 | w1_sim.js:8-9 |
| Squad fire | `(q+p e^(-d/L))*(.045+.44e^(-d/38))`, exposure rules | w1_sim.js:212-217 |
| Suppression | 1.15, .36/.5/1.05/1.5, decay 3.6, th 34+.42 morale | w1_sim.js:105, 219 |
| Squad melee, morale | .34, 1.15+.6r; 54/n0 (1.25/1.2/1.8), rear 1.35 | w1_sim.js:240, 244 |
| MG beam | `.007+.050 acc e^(-d/250)` | w1_sim.js:268-270 |
| Blast, crater, pillbox | .36/.66, 1.25R, ^1.1; .60kg^.34; 46/17/8/5 | w1_sim.js:288, 292, 309 |
| Squad victory | .30; point 1.6x and >5 for 20 s, hold 60 s | w1_sim.js:311-314 |
| Cover `KD`, `VT` rows | all rows except code 8 (W5) | w1_cov.js:6-12, w1_nav.js:6 |
| LOS | woods 44 m (Land, +10 m) / 38 m (WLand, +9 m), sparse 130 m | land.js:140, w1_land.js:73 |
| Trench | 1.95 / 1.02 | w1_land.js:6 |
| Tank guns | `GP`, pierce, HE 9+2.6kg, sd values | w1_vsim.js:4, 10, 46, 56 |
| Vehicle damage | hitAP, punch, hitHE, near_, burnHit constants | w1_dmg.js:73-108 |
| Aircraft budget KK | order and values, incl. cw fighters getting 1.8 | w1_adm.js:21 |
| GUN2, rods | k36, m68, m256, u5, a46; 33 + 26 keys | w2_arms.js:36, w3_arms.js:41-43 |
| Missiles | tow2 235, mil 190, sag 380 mm, rpg7 290/200; guidance limits 46/72, .8/1.25/2.6; 28 keys | w3_arms.js:24, 50-51; w3_msl.js:13-29 |
| KIND examples | fr_line, en_long, ro_has, bw_art, va_rif | data.js:6, eras2:60, eras5:51, eras4:33, eras11:23 |
| Presets | SP.parr .55 (eras2, 3) / .42 (eras5, 6) | eras2-6.js:4 |
| Unit pack layout | fr_line LOD0-3 offsets and counts | units/fr_line.json |
| Animation | inf 2030 x 23, march 23/20/.92, fire 579/26/1.25, reload 661/187/12.4; total 29,707,632 bytes | assets/anim*.json |
| Terrain axis | N 515, i0 57 | land.js:24 |
| Gate, limber, blow timing | 6.4 x 5.6; 2.75/2.40/.28/4.2; .41/.43/.45/.42 | core.js:5, limber.js:25, act.js:4 |
| Quality tiers, weather, fog | all rows; .000145 | view.js:12-16, 75; glsl.js:23 |
| Setup | funds 5/8/10/14k, sizes .6/1/1.4, MAXU 16, MAXW 26 | setup.js:5, skirm.js:5, w1_sk.js:4 |
| AI | phase 3/7, wait 130/55/18/150/420/190, lead rules, skill 1.35/.55 | ai2.js:17-40, w1_ai.js:12, main.js:23 |
| Clamps | 590/600, 585/590, 588, 585 | sim.js:78, ai2.js:27, w1_sim.js:72, w1_vsim.js:16 |
| Maps | 59+29+12+14+13 = 127; Waterloo is not one of them | maps0-4.js |
| Cold War paint bug (assets §13) | `NAT('us6')` gives `gb`, then `us2`. Confirmed by reading | w1_view.js:143, 147; w2_veh.js:136 |
| `setOf` rule; `BOX` 98 keys | matches | view.js:17-19, w1_box.js |
| Rigid material ids | 1 = rough .36 metal .85, 7 = rough .38 metal .8, 11 rusty. assets and visuals differ only in the names (1 gun metal/steel, 7 brass/gunmetal) | w1_mat.js:67-74 |

---

## 3. Contradictions between specs, with a proposed ruling

| # | Subject | Who says what | Ruling |
|---|---|---|---|
| C1 | Time step | assets 20 Hz source; others 10 Hz | source 10 Hz, port 20 Hz; convert with sim_core §25 and sim_modern §19 |
| C2 | Lateral axis | data, sim_modern "right"; sim_core, assets, vehicles_air "left" | **+x = left, +y = up, +z = forward**, everywhere, also in JSON field names |
| C3 | Model forward in Godot | assets, visuals: keep +Z, `Basis(Up,dir)`; vehicles_air §0: rotate models 180° as "easiest"; ai_ui: `dir+PI` for -Z nodes | keep +Z, never rotate models, never `look_at` |
| C4 | Terrain names, nav code 8, margins, radii | W4-W8 | use tac.js:5, sim_modern §13, sim_core §18 |
| C5 | Nav grid | land §14: one 4 m grid 324², merged class list; sim_core: port the 8 m A* with golden tests | 4 m grid for all. Gate, ford and breach passages (tac.js:16-40) must be added to it: `Nav` has none |
| C6 | Soldier hash | sim_core 4 m; physics 2 m | 2 m cells for rays, neighbour queries read 2-3 rings |
| C7 | Random keys and event order | physics `hash(seed,tick,entity,purpose,n)`, hits by (time in tick, projectile id); sim_core by projectile/soldier id; vehicles_air seed = tick + shooter id | the physics version; `tick+shooter` collides between neighbours |
| C8 | Friendly fire | web: none before 1914, x.85 blast after; physics: everybody is hit, factor dropped, 2-sigma cone guard to 6 m; sim_core: "decide" | must be decided before calibration, see R3 |
| C9 | Cover in woods | physics volumetric .015/m; land explicit trunks (free path 78 m = .013/m); sim_core COV factor | trunks for shells and vehicles, volumetric for small arms; COV only for 2, 10, 11, 13 |
| C10 | Small arms against masonry | physics size effect `(0.06/dc)^0.6`; land hardness factor .3/.7/1 | one only: physics. Otherwise 7.62 mm is weakened twice |
| C11 | Concrete | physics a 9e7-1.4e8, b 1.2e-5, t 1.5-3; land a 1.3e8, b 1.5e-5, t 1.0-1.5 | physics values; bl, sp, cr from land |
| C12 | AP range decay | vehicles_air `(v/v0)^1.43`, drag length 1.43D; physics E^(1/1.45) with G7 | physics; test 15 % at 1000 m. It is up to 19 % off the web curve, so WW2 duels need a check |
| C13 | Visibility per faction | sim_core bitmask/timers; sim_modern, ai_ui `seen[f]` | `lastSeen[unit][faction]` time array; derive a bitmask from it each update |
| C14 | Faction strength and defeat | ai_ui: each era's threshold .34/.30; sim_modern §18.3: men + vehicle share, not cost | one metric for the brawl; cost is not comparable across eras |
| C15 | Instance packing | assets 20.2: CUSTOM = row0, row1, mix, prev; COLOR = pw, look, hide+faction, wear. visuals 5.6: COLOR = row0, row1, mix, look; CUSTOM = prev, pw, flags, faction | assets 20.2 (it has full shader code); reserve visuals' flags (corpse, wet, burning) |
| C16 | Asset file | assets `.qmb` (24 B quantised, zstd, WebP kept); visuals `.qnb` (BC7/BC5 baked) | `.qmb`, WebP in the repository, BC7 cached in `user://`. Baking BC7 for all packs is about 2.8 GiB |
| C17 | Repository names | assets, visuals `<kind key>`; land: numeric names, no Chinese file names | ASCII kind keys; maps `m000.lnd` + index |
| C18 | Rifle parameters | physics table: pa .15/sa 10 = Rifle 1850-1900, pa .25/sa 9 = Rifle 1914-45; pitfall 15 speaks of "rifles" in general | separate rows, no shared default |
| C19 | Order clamps | ±590/600, ±585/590, ±588, ±585, ±575 | one constant, ±585 |
| C20 | k36 shell | web he 9.4 kg, physics 10.2 kg AP; `KIND.ph` 620 m/s, `GUN2` 773 m/s | AP and HE need separate rows; `ph[2]` is a class constant, never use it as muzzle velocity |
| C21 | Tick order | sim_core.md:885 numbers hash, perception, orders, move, contact, fire, projectiles, damage, aggregates; physics.md:930 has 6 phases without movement or hash; vehicles_air.md:34 sense-decide-move-fire | sim_core order, with physics 1-6 inside its steps 5-8; perception every 10th tick |

Names that mean different things and must be renamed in C#: `ARM` (guns.js / w1_arms.js), `u.hs` (mounted / shock), `cal` (m in KIND, mm in VEH and GUN2), `pen` (arrow exponent, AP pair, missile mm), `am` (ammo mix, ammo seconds, amphibious), `k.cap` captured / `V.cap` seats, `mo` (gait / mortar), `as`, `dh`, `hd`, `n`, `slot`.

---

## 4. Gaps that block a first playable land battle (18 eras + 8-faction brawl)

Priority A = nothing meaningful can be shown without it.

| # | Gap | What is needed |
|---|---|---|
| G1 A | **No kind-to-physics mapping.** About 535 purchasable pre-1914 kinds (data.md:119: 473 + 63) have no weapon, melee class, ArmourSet or shield. physics §14.3 only suggests "a rule table"; data §14 has none | a rule table: `set`, `proj`, `shd`, `wall`, `pike`, `sar`, `lance`, `parr` band, era -> {ammo id, melee id, ArmourSet, shield}, plus an override list, and a load-time check that no kind is unmapped |
| G2 A | **No ammunition mapping for 1914+.** 108 `ARM` keys and 59 guns; physics 15.1 has 8 ball rounds for that period (r98, r06, m80, m43, m855, p9, p762, p45) plus AP and autocannon rows; no .303, 8 mm Lebel, 6.5 mm, 7.62x54R, 5.45, shotgun. `GUN2` has no shot mass, `KIND.ph` no real speed | table `ARM key -> ammo id`; mass, v0 and filler for each gun |
| G3 A | **Scale mismatch between eras has no design.** For 10,000 funds: about 1,030-1,460 men before 1914 (mean men and cost of the BUY rows), but only about 100 averaged over the WW1 list and at most 234-260 for all-rifle armies (`wb_rif` 9 men/300, `va_rif` 10 men/385, cap 26). An all-ancient brawl of 8 factions is 8,000-11,700 men at the default setting and about 16,000 at 14,000 funds and size 1.4 (16-unit cap, about 90 men x 1.4), over the 6,000-10,000 target | men or fund cap per faction = f(F), unit caps (now 16 / 26), era size factor, performance fallback |
| G4 A | **The brawl has no rule set.** Only proposals: win, elimination, time limit, objectives, relations, reinforcement, message credit | one page of rules; state array sized F; `over.ranking[]` |
| G5 A | **Map space.** land §14 with F = 8: centres on 440 m, neighbours 337 m apart, zone radius 138 m, edges about 60 m apart. Day sight is 900 m, tank guns 1,000-1,500 m: fire starts at t = 0. The area cannot be enlarged by data (350/700 hard-coded). No list says how many factions each map supports | run the spawn test for all 127 maps; protected start or cover-based spawns; a flat-field fallback map; limit F when modern vehicles are present |
| G6 A | **Bake never executed.** Exporters exist only as sketches, spread over several specs; three.js comes from a CDN, meshes need `construct()`, rooms need `ops`. Sizes, times and vertex counts are unknown | one `bake.html`, one HttpListener receiver, one manifest; bake one unit, one tank, one map first |
| G7 A | **No baseline data.** "Same-era balance close to the web game" has no numbers: no spec contains recorded battle results | headless web runs (ai_ui §16, sim_modern §21) saved as CSV before the web code is left behind |
| G8 A | **Formation and squad brains meeting.** Only bullet points (sim_modern §18.3, ai_ui §15.2-6). `General` reads `form, hd, k.range, k.nosq`, `WGen` reads `sup, cvr, V`: fields the other family lacks | field contract `UnitView` that every unit fills, defaults per family, null tests |
| G9 B | **Pre-1914 maps lack** `det`, trenches, cover slots, 4 m nav; Waterloo has no ground codes, no boxes, no water and is outside `LMAP` | build cover slots and `Nav` for all maps in the import tool; leave Waterloo out of version 1 |
| G10 B | **Collision geometry is incomplete**: low walls, fences, hedges, fort interiors, rocks have none in the source; horse boxes are guesses | box list per map from `wl`, `K`, house.js `FORT` |
| G11 B | **Wounded men.** physics has Stunned/Wounded/Disabled; web victory, morale (`100/n0`), animation and UI count only dead | rule: Disabled + Dead = web loss; where the disabled stay, whether they block, how they are drawn (clips exist only for `wwi`) |
| G12 B | **Snapshot is too small.** visuals 17.4 lists 32 bytes; the clip machines in assets §6-7 also need `rnd`, `sw`, `foe`, `mo`, posture, weapon id, slot kind, `mounted`, twist | one snapshot struct agreed by sim and view |
| G13 B | **Rout and home edge for N factions**: flee fields exist for two edges only; rally facing, garrison exits, horses, bail-outs all use ±z | per-faction flee field and home vector; what happens when the way home leads through an enemy zone |
| G14 B | **AI across eras**: use `ExpectedEffect` tables, but its `targetClass` argument is not enumerated: the cached table is indexed by ArmourSet, which leaves out vehicles, buildings, aircraft and animals | enumerate classes (~20), bake weapon x class x range |
| G15 B | **Identity**: 8 colours, same nation several times, names, flags; web supports 2 looks | palette + marker shape; name suffixes |
| G16 C | Performance budget only for physics (physics.md:944-952, about 3 ms per tick, an estimate). Movement, vision, AI, nav, instance filling have no numbers. `General.near` keeps a distance-sorted list of all enemies per own unit | measure with 10,000 dummies in the first week |
| G17 C | Toolchain: visuals §17.1 says Godot 4.8 .NET, .NET 10 SDK and export templates were not installed; they are downloads and need the user's consent | confirm before planning dates |

Minimum order to get something on screen: G6 (one unit) -> G16 test -> one LMAP map -> `Sim` brain with web formulas -> G7 -> physics layer behind a switch -> G1/G2 -> squads -> G3-G5, G8.
Keeping the **web formulas selectable next to the physical ones** gives a playable game early and a direct reference for calibration.

---

## 5. Ten riskiest assumptions

| # | Assumption | Why it may fail | Cheapest test |
|---|---|---|---|
| R1 | Physics plus a few human factors (pa, sa, skA, skD, morale) reproduces same-era balance | web odds mix hit, density, armour and lethality; targets also change (stray hits, overkill, wounded). Tolerance ±6 points of win rate over about 200 pairs is ambitious | one era (nap): 5 kinds, all pairs, before generalising |
| R2 | The [M] values are good enough: `fragEff`, wound E50, S and q of armour, refusal chances, blast limits | physics §21 lists nearly all of them as unverified; Stage A absorbs errors only for same-era reference targets | sensitivity run: ±30 % on each, watch win rate |
| R3 | Physical projectiles work through one's own dense ranks | source has **no** friendly hits before 1914 (W10); at .78 x 1.05 m spacing, su .15 rad and a 2-sigma guard, rear ranks may never fire or may kill the front rank | 160 men, 3 ranks, count friendly hits and refused shots |
| R4 | A 1,200 m map can host 8 cross-era factions | zones 60 m apart, sight 900 m, no enlargement by data (G5) | place 8 armies on 10 maps, draw LOS at t = 0 |
| R5 | 10,000+ men at 20 Hz with vision, nav and AI on the user's CPU | nothing measured; `press`, slot assignment, A* and LOS dominate; 20 Hz doubles the web's work per second | headless C# benchmark of hash + press + slots |
| R6 | Formation and squad brains can share one executor | the two sims differ in collision, morale unit size (100/n0 vs 54/n0), suppression per squad, reach; no source for the mixed rules | 1 battalion against 2 squads and an MG |
| R7 | Moving from 10 Hz with unit order and immediate kills to 20 Hz with a damage queue does not shift balance | dozens of per-tick chances, `%n` gates, clamps; both-kill exchanges become possible | run converted web formulas in C# against G7 data first, physics off |
| R8 | The browser bake works as sketched for units, 98 vehicles, 92 aircraft, 127 maps | written from reading only; side-effect imports, `BQ` order, `ops` before rooms, `play` mutates worlds | end-to-end bake of 3 items |
| R9 | About 535 kinds and 108 small arms can be mapped by rule | `parr` (.20 to 1 in the era files) depends on era presets; special kits (sarissa, fire lances, war wagons) break rules | run the rule table, list kinds with model/web `parr` ratio outside .8-1.25 |
| R10 | Rendering budget and engine facts hold | points marked [UNVERIFIED]/[V]: instance COLOR above 1, span overload, light factor pi, shadow proxy per cascade, D3D12; no triangle counts for procedural meshes; 8 factions x 10 types x 4 LODs draw lists | the 10k static troop test in visuals 17.12 step 1 |

Also watch: bit-identical results across threads and machines are assumed, but `exp`, `pow`, `sin` are not guaranteed identical between runtimes (physics pitfall 14). Same machine, same build is a safe first promise; the AI reads the true enemy composition and strength (ai2.js:17-24, 38), which becomes much stronger information in an 8-faction game.

---

## 6. Not checked

- No behaviour was run, so nothing here proves that the web game plays as the formulas suggest.
- Not compared with source: `AIR` rows, `ARM` small-arm rows, `CREW`, room plans, `WGen` weights, UI texts and colours, grass/tree/water shaders, audio constants, the FFA proposals, all Godot documentation claims, all external physics sources.
- Counts VEH 98, AIR 92, ARM 108, kinds 981 are regex estimates of data.md; I confirmed only BOX 98, GUN2 33+26 and MSL 28. The averages in G3 come from my regex over the price rows (data, eras to eras9), not from the game.
- The folder holds 229 `.js` files (5,491,796 bytes), not 225.
