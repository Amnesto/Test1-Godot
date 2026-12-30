# physics - universal physics model for all eras, port specification

Target: Godot 4.8 C#, simulation core = plain C# library, no Godot types, fixed 20 Hz tick, struct-of-arrays, seeded, headless.
Source game: `D:\Claude\Test1-main\game\js` (read only). Related specs in this directory: `sim_modern.md`, `land.md`.

**Status labels used on every number**
- [W] taken from the web game source, file:line given
- [S] taken from a cited web source, usually secondhand (section 20)
- [C] computed with the formulas of this file (run once in PowerShell/C# in memory, no file kept)
- [M] from general knowledge or an engineering estimate, NOT checked against a source. Treat as a starting value.

All units SI unless a column says otherwise (mm, J, kJ, mrad). Angles from the surface normal: 0 = perpendicular hit.

---

## 0. Design in one page

```
weapon cycle -> aim error (human factors, TUNABLE) -> projectile / strike / blast (PHYSICS, FIXED)
 -> geometry: first body, plate, wall or ground on the path
 -> layers: E_required per layer vs E_available -> stopped / ricochet / perforated with residual
 -> behind the armour: man (zone + wound energy) | vehicle (components + crew) | building (hole, spall)
 -> outcome: dead, disabled, wounded, stunned, nothing + events (near miss, casualty, blast) -> morale and suppression
```

Rules
1. No rule may ask for the era of the shooter or of the target. Only for physical data.
2. Every threat that touches armour is reduced to one struct `Threat` (section 5.1). Arrow, musket ball, 88 mm shot, rod, jet, fragment, sword and tusk all use it.
3. One perforation law (section 5.2). Branches exist only for thick soft media (Poncelet), long rods and jets.
4. Balance is done with human-factor parameters per unit (section 12). Physical data never changes for balance. One documented exception: `fragEff` (section 8.3).
5. The web formulas mixed hit chance, armour and lethality in one number and every hit killed. The new model separates them, so more hits than kills are expected.

What the web game has today

| Part | Web rule | Where | Fate |
|---|---|---|---|
| Arrow and musket hits, pre-1914 | probability by distance, hit = dead | sim.js:178, 186 | replaced; becomes calibration target |
| Infantry fire after 1914 | `odds * expo` | w1_sim.js:207-217 | replaced; calibration target |
| Melee | `.15*atk/def` per swing, `.34` modern | sim.js:229, w1_sim.js:240 | replaced; calibration target |
| Round shot | real path, energy budget 7, -1.5 per man | sim.js:292-297 | replaced by real energy |
| Walls | Poncelet, drag, cube-root blast | ruin.js:15-52 | KEEP, it is already physical |
| Gun armour penetration | `p*exp(-d/D)` mm | w2_arms.js, w3_arms.js | keep as input data, converted to `q` |
| Vehicle damage | ray through plates, components, crew | w1_dmg.js | KEEP the component model, new input |
| HE shells | `kp`, `R` | w1_sim.js:288 | replaced; calibration target |

---

## 1. Data types

```csharp
enum DragShape : byte { Sphere, G1, G7, Const }          // Const: Cd given on the reference area
enum Kind : byte { Point, Edge, Blunt, Ball, Shot, Rod, Jet, Fragment }   // contact class
enum Mat : byte { Textile, Leather, Horn, Wood, Bronze, Iron, SteelSoft, SteelHard, MnSteel, Mail,
                  Aramid, Ceramic, RHA, HardArmour, Cast, Composite, ERA, Flesh, Bone,
                  Brick, Stone, Ashlar, Frame, Clay, Log, Reed, Cloth, Earth, Sandbag, Concrete, Ice, Water }
enum Zone : byte { Head, Neck, Thorax, Abdomen, Arms, Legs }     // Neck may be merged with Head in tables
enum Posture : byte { Stand, Crouch, Prone, Mounted, Down }
enum Outcome : byte { None, Stunned, Wounded, Disabled, Dead }   // Disabled and Dead both count as a loss

struct ProjDef {            // one row per ammunition type, immutable
  float m;                  // flying mass kg
  float dRef;               // reference diameter for drag, m (arrow: shaft)
  DragShape shape; float f; // form factor on the Cd curve, or Cd itself for Const
  float v0;                 // launch speed m/s
  Kind kind;
  float dc;                 // contact diameter at the armour, m
  float q;                  // shape/hardness factor of the penetration law, 1 = hard ogive AP
  float P0, vc;             // Rod and Jet only: penetration in mm RHA at v0, characteristic speed
  float tBreak;             // body breaks up above t/dc = tBreak (cast iron, HE shells), 99 = never
  float aFlesh;             // presented area in flesh, m2 (yaw and cutting width included)
  float cut;                // wound multiplier of a cutting edge, 1 for balls and bullets
  short burst;              // index in BurstDef, -1 none
  byte fuze;                // 0 none 1 impact 2 delay 3 time 4 proximity
  float thrust, burnT;      // rockets and missiles: N, s
  byte guidance;            // 0 none, else MSL.g (w3_arms.js)
}
struct BurstDef { float W; float nFrag; byte fragSet; float ballN, ballM, coneHalf; float fire; }  // W = TNT kg
struct MeleeDef { Kind kind; float reach, reachMin, E, Emax, dc, q, cut, cycle, Fmax; }
struct ArmourSet {          // one per soldier look; 6 zones x 3 classes
  float tP, tE, tB, tF;     // per zone: equivalent mild steel mm vs Point/Shot/Rod, Edge, Ball, Fragment
  float cover, coverRear;   // per zone 0..1
  float pad;                // blunt energy absorbed, J
}
struct Shield { float w,h; float tP,tE,tB; float kg; byte carry; }
```

`t_eq` (mm of mild steel) is the common currency of protection. A plate of another metal converts once at load:
`t_eq = t * (S_mat/0.80)^0.69`.

---

## 2. Exterior ballistics

### 2.1 Equations

```
a = -k(M) * |v-w| * (v-w) + g + thrust/m
k(M) = rho * Cd(M) * f * A / (2 m),  A = pi*dRef^2/4,  M = |v-w| / 340.3
rho = 1.225 * exp(-alt/8500) * 288/(273+T)        (map constant; altitude change inside a battle is ignored)
g = 9.80665,  w = wind vector (m/s), wind(z) = w10 * (z/10)^0.14, min z .5
```
Lift, spin drift and Coriolis are ignored: under 0.3 % of range at the ranges of these maps (+-600 to 700 m).

### 2.2 Drag tables (linear interpolation on Mach)

| M | 0 | .5 | .7 | .8 | .9 | .95 | 1 | 1.05 | 1.1 | 1.2 | 1.35 | 1.5 | 1.75 | 2 | 2.5 | 3 | 4 | 5 |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| Sphere [M] | .47 | .50 | .56 | .62 | .70 | .76 | .80 | .85 | .88 | .94 | .98 | 1.0 | 1.0 | .99 | .96 | .94 | .92 | .92 |
| G1 [S1] | .263 | .270 | .282 | .290 | .301 | .39 | .481 | .545 | .593 | .632 | .644 | .637 | .603 | .593 | .560 | .513 | .481 | .499 |
| G7 [S1] | .120 | .120 | .121 | .124 | .146 | .21 | .380 | .400 | .402 | .404 | .389 | .366 | .335 | .298 | .273 | .242 | .220 | .162 |

Points at .95, 1.05, 1.35, 1.75 are interpolated by hand. The G1/G7 code source prints .1294 at M .9 for G7 and itself calls it wrong; .146 is used.

| Shape | Table | f or Cd | Reference area |
|---|---|---|---|
| Arrow | Const | 1.8 to 2.6. Laminar about 1.5, turbulent about 2.6 [S2] | shaft section |
| Javelin, pilum, big bolt | Const | 1.3 to 1.6 [M] | shaft section |
| Sling stone, round shot, musket ball, grenade | Sphere | 1.0; lead glans .8 | calibre |
| Minie, 1860-1890 bullet, pistol bullet | G1 | .75 to .9 [M] | calibre |
| Spitzer rifle bullet | G7 | 1.15 good, 1.35 flat base [M] | calibre |
| AP, APC, APCBC shot | G7 | 1.35 [C], fitted to the web D column | calibre |
| Artillery shell | G1 .9-1.0 (blunt), G7 1.2 (1914+) [M] | | calibre |
| Mortar bomb | Const | .18 [M] | calibre |
| Fin rod (APFSDS) | Const | .9 on the ROD section [M]; loses about 50-60 m/s per km | rod |
| HEAT, RPG | Const | .35 [M] | calibre |
| Unstable stone, spent bullet, fragment | Const | 1.0 [M] | mean section |

Tumbling: after leaving a body or a plate a bullet keeps flying with `f *= 3`, direction error sigma 50 mrad per perforated body, 90 mrad per plate [M]. Arrows and javelins that miss embed in the ground when grazing angle > 12 deg, else skid 1-3 m.

### 2.3 Integrator (use exactly this)

Semi-implicit in drag, explicit in gravity, trapezoid position. Unconditionally stable in drag.
```
u = |v-w|; K = k(M(u));
vn = w + (v-w) / (1 + K*u*h) + (g + thrust/m) * h
x += .5*h*(v + vn); v = vn
```
Substeps per 50 ms tick: `n = 1 if u<120, 2 if u<500, 4 if u>=500`. Error check against h = 1 ms [C]:

| Case | Range | error h=50 ms | error h=25 ms |
|---|---|---|---|
| 60 g arrow, 60 m/s, 40 deg | 240.4 m | -0.5 m | -0.2 m |
| 12-pdr, 430 m/s, 3 deg | 1006.7 m | -6.1 m | -3.0 m |
| 7.62 mm, 838 m/s, .5 deg | 713.5 m | -4.0 m | -1.9 m |
| 81 mm mortar, 150 m/s, 60 deg | 1598 m | -.8 m | -.4 m |
| 105 mm, 300 m/s, 10 deg | 2812 m | -1.2 m | -.6 m |

The aim solver must use the same integrator and the same h, then the remaining bias cancels.

### 2.4 Shortcuts for aiming

Flat fire (elevation < 5 deg), constant mean `kb = k(M at .85 v0)`:
```
v(x) = v0*exp(-kb x);  t(x) = (exp(kb x) - 1)/(kb v0);  drop(x) = .5 g t(x)^2 * (1 - .33*min(1, kb x))
aim elevation = atan( (dy + drop)/x )
```
Example [C]: musket ball 17.5 mm, 27.5 g, 450 m/s: 1/k = 207 m, t(100 m) = .286 s, drop .40 m.

High arcs and artillery: per (weapon, ammo) bake at load a table `elev[range 0..Rmax step 5 or 25 m][dy -60..60 step 20 m]` for the low branch and, if indirect, the high branch, plus `tof` and `vImpact`. Bake by bisection with 2.3. About 100 rows x 7 x 2 floats = 6 KB per weapon; 200 weapons = 1.2 MB.
Moving target: lead = target velocity * tof, one correction iteration.
Artillery ranges longer than the map are reached with full charge at low elevation or reduced charge: `v0 = charge * v0full`, charges {.45,.6,.8,1}; choose the smallest one that clears the obstacles (howitzers, mortars). The web game instead compresses shell speeds to 300-800 m/s (w1_sim.js:277, w1_vsim.js:46 uses `.62*v`) and lobs with V = clamp(sqrt(9.4 d),30,95) (sim.js:292-295). Do not port those.

### 2.5 Missiles and rockets
- Unguided rocket, RPG: boost speed v0, thrust until burnT, then ballistic. Data: rpg7 v 200 [W w3_arms.js].
- Guided: keep the web control laws unchanged (w3_msl.js:8-29): speed law lines 14-17, turn rates .8 (mclos), 1.25 (others), 2.6 rad/s (air), error state `ex,ey` with sigma `M.sg`, loss when the operator is suppressed (mclos > 46, others > 72), lost-sight timers .7/1.1/2.4 s. The missile body is a normal projectile for collision and carries a Jet threat.
- `*DT` factors in those lines are per second and safe at 20 Hz. The `%3` test (every .3 s) becomes every 6 ticks. The random walk at line 24 already scales with sqrt(DT).

---

## 3. Geometry of targets

### 3.1 Men

Capsule or boxes in the soldier frame (front = +z), scale by unit height if the model has one.

| Posture | height m | half width | half depth | web exposure factor [W w1_sim.js:9 `TS`] |
|---|---|---|---|---|
| Stand | 1.72 | .24 | .15 | 1 |
| Crouch | 1.05 | .26 | .30 | .56 |
| Prone | .35 | .25 | .85 (along facing) | .30 |
| Mounted rider | 1.0 above saddle 1.35 | .24 | .18 | - |
| Down (stunned, wounded) | .30 | .25 | .85 | .30 |

Zone from hit height h/H and lateral offset u (stand, crouch): head > .87; neck .82-.87; thorax .63-.82; abdomen .47-.63; legs < .47; arms if |u| > .16 and .45 < h/H < .82. Prone from the front: 45 % head/neck, 35 % arms, 20 % thorax.
Frontal area shares: head+neck .09, thorax .18, abdomen .17, arms .17, legs .39 [M]. A swept ray against the box is accepted with probability .82 (silhouette fill) [M]; use the counter RNG.
Do not multiply by `TS`: posture geometry already does that.

Collision radii for crowd movement stay as in sim.js:265 (man .265; horse capsule .40 x .80 half length) and big.js:5 (elephant 1.7, chariot 1.6). They are spacing, not hit boxes.

### 3.2 Animals
Horse: body box 1.55 long x .55 wide, y .75-1.50; head/neck box front .6 long y 1.3-2.1; legs y 0-.75 fill .35. Elephant: body 2.6 x 1.5, y 1.0-2.8; head 1.0 x .9, y 1.7-2.9; legs y 0-1.0 fill .5; crew box on top (tower) y 2.8-4.0. [M]. Take final boxes from the baked meshes.

### 3.3 Vehicles
Boxes from `w1_box.js` `BOX[key]`: h hull [half width, y0, y1, z0, z1], t tracks [inner x, outer x, top, z0, z1], u turrets [ring x, y, z, half width, y0, y1, z0, z1] (w1_box.js:1-2). Components from `LAY(k)` in `w1_dmg.js`.

### 3.4 Shields
A plate at .35 m in front of the holder, oriented by the shield arm. Coverage is geometric: test the swept path against the shield rectangle first. States: `Front` (default in line), `Overhead` (rear ranks under arrow fire, testudo), `Slung` (moving fast, two-handed weapon in use: only the back zone), `Locked` (shield wall: neighbours overlap, width x1.3).
Being ready matters: a man in state Strike has the shield turned away: width x.55 [M].

### 3.5 Cover
Cover is geometry whenever geometry exists: trenches (detail height grid), walls, houses, sandbags, wrecks, trunks. The probabilistic table is only for objects without geometry:

| Object | Web value (chance blocked while firing `q` / hiding `qd`) [W w1_cov.js:6-12] | Port |
|---|---|---|
| fire step, communication trench | .86/.985, .97/.985 | geometry |
| crater, sandbags, wall, bank | .60/.93, .66/.95, .62/.95, .62/.95 | geometry |
| hedge | .16/.24 | concealment only, no protection |
| steel obstacle | .34/.55 | probability |
| window, ruin, rubble | .74/.97, .60/.93, .52/.86 | geometry if openings exist, else probability |
| tree trunk | .44/.80 | cylinder radius r + wood |
| rock, pillbox | .58/.92, .95/.995 | geometry |

Terrain codes without geometry: chance per hit removed `1-COV[g]` [W tac.js:9] `COV=[1,.58,.86,1,1,1,1,1,1,.68,.72,.9,1,.95,.8,.5]` for codes 0 open, 1 forest, 2 bush, 3 shallow, 4 deep, 5 marsh, 6 road, 7 bridge, 8 house, 9 low wall, 10 scree, 11 yard, 12 ice, 13 paddy, 14 sparse wood, 15 works. Port: forest as volumetric blocking, `P(block per metre) = lambda`, forest .015/m, sparse .004/m, bush .003/m for bullets and arrows [M]; shells use the web tree burst .008/m (sim_modern.md section 19).

---

## 4. Threat resolution order

```
Resolve(proj, segment p0->p1):
 1 broad phase: soldier grid cells, vehicle list, building boxes, terrain height along the segment
 2 candidate hits sorted by path parameter; take the first
 3 switch target class
    ground/water: ricochet? bounce? embed? fuze -> burst
    building/wall: Poncelet (5.5); hole, spall, residual; building damage event -> ruin rules
    vehicle: plate by facet (5) -> component model (9)
    man/animal: shield -> weapon parry (javelin, melee only) -> armour layers of the zone -> flesh (6)
 4 if residual speed > 25 m/s and energy > 8 J: continue with rest of the segment; max 8 hits per tick, the rest next tick
```
The shooter and men within 1.0 m of the muzzle are ignored. All others can be hit, friends included: ranks fire through gaps because the aim point and the slot offset are chosen to do that (AI rule, not physics). Friendly-fire guard for formations: a man fires only if no friend is inside a cone of 2 sigma up to 6 m.

---

## 5. Penetration

### 5.1 Threat
```csharp
struct Threat { Kind kind; float E; float v; float m; float dc; float q; float P; float cosT; float tBreak; Mat body; }
```

### 5.2 The one law (thin plates and all hard protection)

```
E_req(layer) = S0 * S_mat * q * dc^1.55 * t^1.45 * sec(theta)^n          S0 = 1.79e9  (J, m)
v50-type spread: draw E_req *= 1 + .08*gauss  (cast armour, wrought iron: .15)
stopped if E < E_req; else E_res = E - E_req, v_res = v*sqrt(E_res/E)
perforable thickness: t = ( E / (S0*S*q*dc^1.55) )^(1/1.45)
```
Obliquity exponent n: Point 1.3, Edge 1.3, Ball 1.6, Shot (full-calibre AP) 2.1 on real plate thickness, Fragment 1.3. Web vehicle values are already line-of-sight mm: see 5.6.

Material factor S_mat (relative to rolled armour steel):

| Material | S | Label |
|---|---|---|
| RHA, plates over 20 mm | 1.00 | reference |
| Thin hard armour plate (< 20 mm), face hardened | 1.20 | [M] fitted to 7.62 AP |
| Cast armour | .92 | [M] |
| Mild steel | .80 | [C] fits the Williams tests |
| Hadfield manganese steel (helmets) | 1.10 | [M] |
| Quench-hardened medieval steel | .90 | [M] |
| Low-carbon steel | .60 | [M] |
| Wrought/slaggy iron | .40-.50 | [M] |
| Bronze, work-hardened | .50 | [M] |
| Titanium / aluminium armour per mm | .75 / .35 | [M] |

Shape factor q:

| Threat | q |
|---|---|
| hardened steel bodkin, pick, AP projectile with good cap | 1.0-1.25 |
| iron head, trilobate | 1.35 |
| bronze head against metal | 1.6 |
| broadhead against metal | 2.0 |
| cutting edge, equivalent dc about 12 mm | 2.0-2.4 |
| iron round shot (and tBreak 1.2) | 2.2 |
| lead ball, lead-core bullet | 2.6 |
| steel fragment | 3.0 |
| stone | 5, tBreak .3 |
| mace, butt | 4-5 with dc 25-40 mm |
| small-calibre AP with a hard core, energy of the whole bullet, dc of the core | 1.94 |

AP guns: never type q by hand. At load `q = E0 / (S0 * dc^1.55 * (P0/1000)^1.45)` with P0 from `GUN2[k].ap[0]`.

### 5.3 Validation of the law [C against S]

| Test | Real / source | Model |
|---|---|---|
| Arrow on 1/2/3/4 mm mild steel [S3] | 55/175/300/475 J | 54/147/265/403 J |
| Musket-type ball on 1/2/3/4 mm [S3] | 450/750/1700/3400 J | 361/985/1774/2692 J |
| 7.62x63 ball on mild steel at 91 / 183 m [S4] | 10.2 / 7.6 mm | 11.2 / 9.8 mm |
| 7.62 AP on armour at 91 m [S4] | 10.7-12.7 mm | 12.7 mm |
| 7.62 tungsten-core AP at 100 / 500 m [S4] | 18 / 7 mm | 18.1 / 9.2 mm |
| 16th c. pistol ball 12.3 mm, 9.6 g, 438 m/s ([M] input) on a 2.8-3.0 mm breastplate [S5] | perforated, wearer unhurt | limit 3.06 mm |
| 88 mm L/56 at 100/500/1000/2000 m, 0 deg [S6] | 162/151/138/116 mm | 162/150/136/109 mm |
| same at 30 deg [S6] | 132/110/99/83 mm | 132/122/110/88 mm |

One constant covers arrow to 88 mm within about 31 % (q was chosen per threat class, so this is a fit and not an independent proof). Worst cases: lead ball on 2 mm plate (+31 % energy), tungsten core at 500 m (+31 %), M2 ball at 183 m (+29 %), lead ball on 4 mm (-21 %), oblique 88 at 500 and 1000 m (+11 %).
WW2 guns against the web table at 1000 m, after q is derived from P0 [C]: 18 of 19 guns within 10 %; the 37 mm Pak 36 is -19 %. Derived q: 88 L/56 1.03, 75 L/70 1.04, 17-pdr 1.03, 6-pdr 1.03, 75 L/48 1.14, 85 mm 1.37, 76 mm F-34 1.38, 122 mm 1.38, 45 mm 1.84, 90 mm .88.

### 5.4 Long rods and jets

```
Rod:  P(v) = P0 * exp( -(vc/v)^2 + (vc/v0)^2 ),  vc = 1150 m/s (tungsten, uranium), 1300 (steel)   P0 = mm RHA at v0 (web table)
      sanity [C]: L*sqrt(rho_p/rho_t)*exp(-(vc/v)^2), L 627 mm, v 1560 -> 561 mm; Jane's figure at 2 km about 540 [S7]
Jet:  P = P0 at every range (web `ht`, `MSL.pen`)
t_LOS = t / cos(theta), converted to mm RHA with the table below (web `arm`/`ah` are already line-of-sight: no 1/cos)
perforates if P(v) >= t_LOS;  P_res = P - t_LOS;  Rod: E_res = E * P_res/P;  Jet: carry P_res only
ricochet of rods only above 78 deg, full-calibre AP above ~65 deg if t/dc > .5 (P linear 0..1 over 10 deg) [M]
```
Equivalent thickness of a layer in mm RHA:

| Material | vs Rod | vs Jet |
|---|---|---|
| RHA | 1 | 1 |
| Composite array | use web `arm` | use web `ah` |
| ERA first hit | 1.0 | subtract 250-350 mm once per tile [M]; check that `ah` does not already contain it |
| Concrete | .25 | .35 |
| Brick, stone | .18-.25 | .30 |
| Earth, sand | .10 | .25 |
| Wood | .05 | .08 |
| Flesh, water | .05 | .13 |
All [M]. Full-calibre shot into masonry or earth uses 5.5 instead.

### 5.5 Thick soft media: Poncelet, from ruin.js [W ruin.js:15, 42; ruinmat.js]

```
pen = m / (2*A*a*b) * ln(1 + b*v^2)          A = pi*dc^2/4
size effect (NEW): kd = max(1, (0.06/dc)^0.6);  a' = a*kd, b' = b/kd       (only calibres under 60 mm)
if pen > t: v_res = v*sqrt(max(.02, 1 - t/pen))
```

| Material | a Pa | b s2/m2 | t m typical | Label |
|---|---|---|---|---|
| Brick / Stone / Ashlar | 3.1e7 / 4.4e7 / 5.4e7 | 1.5e-5 | .36 / .55 / .95 | [W] |
| Timber frame wall | 2.0e7 | 1.5e-5 | .20 | [W] |
| Clay, rammed earth wall | 1.05e7 | 3.5e-5 | .42 | [W] |
| Planks / Log | 1.15e7 | 2e-5 | .06 / .26 | [W] |
| Reed / Cloth | 1e6 / 3e5 | 2e-5 | .12 / .02 | [W] |
| Earthwork | 5e6 | 1e-4 | 1.2 | [W] |
| Loose earth, sandbag | 3e6 | 1.2e-4 | .4 per bag row | [M] |
| Concrete / reinforced | 9e7 / 1.4e8 | 1.2e-5 | 1.5-3 | [M] |
| Flesh | 4e5 | 2.2e-4 | .24 per man | [C] fitted, 6.1 |

Without the size effect a 7.62 mm bullet would pass .48 m of brick, too much; with it .27 m [C]. Results [C]: 12-pdr at 300 m .55 m brick, 1.33 m earth; 75 mm shell 1.8 m; 155 mm shell 3.0 m brick (body breaks up first: use min(pen, 4 calibres) for HE); 100 kg trebuchet stone at 45 m/s .02 m brick (it works by momentum, 5.7).
Known gap: a 24-pdr is said to enter about 3.7 m of parapet [S8]; web earth gives 2.2 m. If siege play matters use a = 2.5e6 for parapets.

### 5.6 Vehicle plates
```
t_LOS = arm[face] * (.90+.24*rnd) / max(.28, cos)^.85      [W w1_dmg.js:71]  roof = arm[2]*.45, track = arm[1]*1.05, `ah` for jets
E_req = S0*q*dc^1.55*(t_LOS/1000)^1.45                      no extra sec term: slope is already inside `arm`
```
For AP guns this equals the web test `P(d) > t_LOS` exactly when q comes from P0, so tank duels keep their balance. Pierce chance used by the AI (w1_vsim.js:10): `clamp((P/(1.03 A) - .82)/.42, 0, 1)`; keep it.
Skirts and spaced plates: separate layers; a jet loses standoff: P *= .75 behind 0.4 m gap [M].

### 5.7 Blunt impact on structures
Impulse J = m v (1.3) for shot that does not perforate. A wall panel loses `dHP = J/(sigma_J * t^1.5)`, sigma_J free: calibrate so that a 100 kg stone opens a stone wall of .95 m in 60-120 hits [M]. Objects in web `HARD` (ruin.js:14: rock, tomb, ziggurat, teocalli, wreck, pile) are indestructible: keep that set.

### 5.8 Layers
Order from outside: shield, coat/cloak, plate or mail, padding, body. Energies ADD: `E_req = sum(E_req_i)`; correct because t^1.45 is convex (two thin plates are weaker than one thick plate).
A stopped projectile gives blunt trauma (6.4). A projectile embedded in a shield adds its mass; every pilum or 3 arrows reduce shield width x.9 and the soldier's stamina; at 3 pila the shield is dropped (NEW).

---

## 6. Wounding

### 6.1 Energy left in flesh
```
A = aFlesh;  a=4e5, b=2.2e-4 (with the kd size effect for bullets)
path L: thorax/abdomen .24, head .16, neck .12, arms .09, legs .14 m (x1.25 oblique)
depthMax = m/(2*A*a*b)*ln(1+b v^2)
if depthMax <= L: E_dep = E (stops) else v_out^2 = ((1+b v^2)*exp(-2*A*a*b*L/m) - 1)/b ; E_dep = E - .5 m v_out^2
skin and clothing: subtract 8 J first; a track shorter than .04 m counts as Wounded at most
```
aFlesh multiplier on the calibre section [M]: round ball 1.4 (deforms), FMJ rifle 3 (yaw), 5.56 mm 4, pistol 1.3, round shot 1, fragments 1.5. Blades and arrows: aFlesh = head width x 25 mm (about 3e-4 bodkin, 9e-4 broadhead).

Check with round shot through a file of men: 8 lb ball passes 40/28/18 men at 0/311/622 m (19th century text [S9]); model 41/34/29 [C]. Too deep at long range; acceptable, or raise a to 6e5 for shot under 250 m/s.
Deposits in .24 m [C]: 7.62x51 1580 J, 5.56 1160 J, 9 mm 200 J, musket at 50 m 745 J, 12-pdr at 300 m 25 kJ, 88 mm shot 66 kJ, long rod 31 kJ (after 192 men the 88 shot would stop: over-penetration is unlimited for practical use).

### 6.2 Incapacitation
```
P_inc = 1 - 2^( -(E_dep*cut / E50[zone] / bodyScale)^0.7 )
```
| Zone | E50 J [M] | share dead of P_inc |
|---|---|---|
| Head, neck | 50 | .85 |
| Thorax | 180 | .65 |
| Abdomen | 260 | .45 |
| Arms, legs | 600 | .15 |
cut: ball, bullet, fragment 1; arrow bodkin 2; broadhead, spear, sword 2.5; axe 2.8; mace 1 (uses 6.4).
bodyScale = (M/75)^.66 x animal factor: man 1; horse 500 kg 3.5; elephant 4000 kg 14.2 x 2.0. The factor 2.0 for elephants reproduces roughly 14 musket hits, near the web hp 15-23 (big.js).

Mean over the frontal area, unarmoured man [C]: arrow .34-.35, spear .35-.45, sword cut .40, 9 mm .40, musket 50 m .69, 5.56 .78, 7.62x51 .83. Army study figure: rifle hits kill above 30 % [S10].

### 6.3 Draw and states
One RNG draw r per hit. `r < P_inc*deadShare` Dead; `r < P_inc` Disabled (falls, out of the battle); `r < P_inc + .5*(1-P_inc)` Wounded; else grazed.
Wounded: `wounds += 1`; skill x.75, speed x.8, all E50 x.6 for the next hit. Third Wounded = Disabled. Stunned: timer 1.5-6 s, posture Down, cannot parry (def x.25).
Both Dead and Disabled call the same `Kill(i, cause, by)` path the web game uses, so morale rules keep working. Animation picks by cause (`sim_modern.md` section 16).

### 6.4 Blunt trauma, armour not perforated
```
E_b = E * dE;  dE = plate .10, mail+padding .35, lamellar .20, textile .50, aramid vest .25, shield .05   [M]
E_b = max(0, E_b - pad)          pad: textile jack 40 J, arming doublet 30 J, modern liner 25 J, simple helmet liner 10 J
P_stun = 1 - 2^( -(E_b/E50)^1.2 ) ;  P_inc_blunt = 1 - 2^( -(E_b/(3*E50))^1.2 )
```
Mace, butt, hammer face: skip E_req, use dE = plate .45, mail .75, helmet .5.

### 6.5 Riders, horses, crews
A disabled horse at speed throws the rider: P_inc .25 + .03*(v-4), else Stunned 3 s, continues on foot (new mode; the web game counts horse and rider as one). To keep same-era balance the first version may treat horse+rider as one body: any Disabled result on either ends the pair with probability .85.
Elephant: hp pool of the web (big.js) is replaced by accumulated `w += P_inc` with loss at w >= 1; amok test at each +.25 with the web rule big.js:17-21.

---

## 7. Melee

### 7.1 Human limits [M unless noted]
Stab, one hand: 95th percentile 69 J, 1885 N peak [S11]. Sword or axe cut 60-130 J, halberd 200 J [S3]. Sustained strike rate one per 1.35-2.05 s [W sim.js:229]. Fatigue rates [W sim.js:143]: run +.0088/s, melee +.007/s, rest -.0045/s. Energy x (1 - .4*fat), cycle x (1 + .35*fat).
Horse-driven weapons: available energy .5*mu*v^2 is large (53 kJ whole-body at 13.4 m/s [S12]) but the tip is force-limited: `E = min(Emax, Fmax*delta)`, delta .08 m (rider's grip), braced pike .15 m, Fmax 4-6 kN (shaft buckling).

### 7.2 Weapon table

| key | Weapon | class | reach m | E J | dc mm | q | cut | cycle s | mild steel mm [C] |
|---|---|---|---|---|---|---|---|---|---|
| dagger | dagger | P | 1.2 | 45 | 8 | 1.25 | 2.2 | 1.2 | 1.00 |
| swS | short sword thrust, bronze or iron | P | 1.6 | 60 | 11 | 1.6 | 2.5 | 1.4 | .73 |
| sw1 | sword cut, one hand | E | 1.95 | 90 | 12 | 2.4 | 2.5 | 1.5 | .67 |
| sabre | cavalry sabre, moving | E | 2.7 | 130 | 12 | 2.4 | 2.5 | 1.0 | .86 |
| sw2 | longsword, great sword | E | 2.2 | 150 | 12 | 2.4 | 2.5 | 1.8 | .95 |
| ax1 | axe, one hand | E | 1.95 | 110 | 11 | 2.2 | 2.8 | 1.6 | .89 |
| ax2 | long axe, poll axe | E | 2.3 | 200 | 12 | 2.0 | 2.8 | 2.0 | 1.31 |
| hbE | halberd edge | E | 2.5 | 200 | 12 | 2.2 | 2.8 | 2.0 | 1.23 |
| hbP | halberd or bill spike | P | 2.5 | 200 | 12 | 1.25 | 2.2 | 2.0 | 1.82 |
| ge | bronze dagger-axe 戈, halberd 戟 | P | 2.6 | 130 | 12 | 1.7 | 2.5 | 1.8 | 1.09 |
| mace | mace, club | B | 1.9 | 100 | 25 | 4 | 1 | 1.5 | .23 |
| pick | war hammer, pick | P | 1.9 | 130 | 8 | 1.25 | 2 | 1.7 | 2.08 |
| sp1 | spear, one hand | P | 2.25 | 60 | 14 | 1.4 | 2.5 | 1.5 | .62 |
| sp2 | spear, two hands | P | 2.5 | 110 | 14 | 1.4 | 2.5 | 1.6 | .94 |
| sar | sarissa | P | 4.8 (min 2.1) | 160 | 14 | 1.4 | 2.5 | 1.8 | 1.22 |
| pike | pike push, braced | P | 3.5-4.5 (min 2.1) | 180 | 13 | 1.3 | 2.5 | 1.8 | 1.51 |
| bayo | bayonet lunge | P | 2.1 | 120 | 9 | 1.35 | 2.2 | 1.6 | 1.65 |
| butt | rifle butt | B | 1.5 | 90 | 40 | 5 | 1 | 1.5 | .11 |
| spade | trench club, spade | E | 1.5 | 90 | 14 | 2.6 | 2.4 | 1.3 | - |
| lanceL | light lance 18-19c | P | 3.4 | 220 | 12 | 1.25 | 2.4 | 2.5 | 1.94 |
| kontos | two-handed heavy lance 槊 | P | 3.8 | 260 | 16 | 1.3 | 2.5 | 2.8 | 1.56 |
| lanceC | couched lance | P | 3.4 | 350 (Emax) | 16 | 1.25 | 2.5 | once per charge | 1.96 |
| tusk | elephant tusk | P | 3.0 | 2500 | 60 | 2 | 2 | 1.75-2.9 | 1.34, plus throw |
| trunk | trunk blow | B | 3.0 | 900 | 120 | 5 | 1 | 1.75-2.9 | - |
| scythe | chariot scythe | E | 2.35 | 600 | 15 | 2.4 | 2.8 | contact | - |

Web reaches [W sim.js:227]: cavalry 2.7, lance 3.4, pike 3.5, spear 2.25, others 1.95, garrison 4.4.

### 7.3 Resolution of one blow
```
state machine per man: Ready -> Windup(.35*cycle) -> Strike(1 tick) -> Recover(rest) ; Stunned interrupts
start condition: enemy within reach + .35 (EITHER side in reach engages both units)
at Strike:
  pLand = clamp(L0 * skA/skD * M_situation, .02, .95)            L0 from calibration, about .30-.45
  not landed -> parried: 25 % shield hit (shield wear), else nothing
  zone: P/E standing vs standing: head .18 thorax .26 abdomen .14 arms .22 legs .20 ; from horseback head .35 arms .30 thorax .25 ; vs rider legs .4 horse .35
  shield: if attack direction inside shield arc and rnd < shieldCover (scutum .70, aspis .65, buckler .25, locked +.12): shield layer first
  Threat{E = weapon.E * skEnergy * (1-.4 fat) * (1 + closing speed term)} -> section 5 -> section 6
closing speed term for P weapons: +(v_close/6)^2, capped by Emax/Fmax
```
M_situation, factors that describe facing and order, kept from the web [W sim.js:229]: flank and rear via shield arc and skD x.5; pike beyond 2.1 m x1.3, inside x.5; infantry against cavalry x.62, `acav` x1.55; cavalry vs square x.13, vs spear front x.5, vs pike front x.3; rout x1.6; uphill x1.12; fury x1.55. In the final model the anti-cavalry factors should come from reach + horse refusal (10.2). Keep the web factors first, remove them one by one while the duel tests stay green.
Dropped because physics covers them: charge multipliers 1.5, 2.1, 1.35 (closing speed raises E and P_inc), `def` parts that are armour.

---

## 8. Blast and fragments

Note: a search for detailed published blast-curve coefficients was refused by the search tool and was not repeated. What follows is a generic game-level model with cube-root scaling, not checked against a source and not meant to be more than that. Fragment data are table values per shell class; no design equations are used or needed.

### 8.1 Overpressure
```
Z = r / W^(1/3)          W = TNT equivalent kg, r in m; ground burst W *= 1.6; Z min .5
dP(kPa) = 84/Z + 270/Z^2 + 700/Z^3
```
Values in kPa without the ground factor [C]:

| W kg | 1.5 m | 3 m | 5 m | 8 m | 12 m | 20 m |
|---|---|---|---|---|---|---|
| .1 hand grenade | 73 | 22 | 11 | 6 | 4 | 2 |
| .7 75 mm | 290 | 67 | 27 | 14 | 8 | 4 |
| 2.2 105 mm | 732 | 144 | 52 | 24 | 13 | 7 |
| 6.9 155 mm | 1973 | 341 | 110 | 45 | 23 | 11 |

| Effect on man | dP kPa [M] |
|---|---|
| suppression, flinch | 3 |
| Stunned 2-4 s | P 0..1 from 25 to 70 |
| Disabled | P 0..1 from 120 to 350 |
| Dead | P 0..1 from 250 to 600 |
Prone x.7, inside a trench without line of sight x.35, closed room x1.6. Vehicles: open top crews as men; closed armour uses web `hitHE` (w1_dmg.js:93-106), HE armour effect `ap = 9 + 2.6 kg` mm (w1_vsim.js:56).
Masonry: keep ruin.js:49-52 `R = bl * W^(1/3) * (1.35 inside)`, `bl` in WMAT. Crater radius `.60*kg^.34` m [W w1_sim.js:292].

### 8.2 Fragments
Sets (share by number, mass g, start speed m/s, decay length L = 42*mass_g^(1/3) m) [M]:

| set | small | medium | large | used by |
|---|---|---|---|---|
| Steel HE | 60 % .5 g 1100 | 32 % 3 g 1000 | 8 % 15 g 850 | 1914+ shells, grenades, HEAT x.3 |
| Cast iron, black powder | 30 % 4 g 330 | 45 % 20 g 300 | 25 % 90 g 260 | shells and grenades before about 1890 |

| Burst | W kg | nFrag (> .3 g effective) | set |
|---|---|---|---|
| Stoneware or iron bomb 震天雷 | .15 | 25 | iron |
| Hand grenade 17-18c | .04 | 20 | iron |
| 12-pdr common shell | .10 | 30 | iron |
| 13 in mortar shell | 1.2 | 90 | iron |
| Defensive grenade 1914-80 | .07-.18 | 250 | steel |
| 40 mm grenade, 30 mm AGS | .04 | 150 | steel (small only) |
| 60/81/120 mm mortar | .2/.6/2.2 | 350/700/1500 | steel |
| 75-77 mm HE | .7 | 700 | steel |
| 105 mm, 122 mm HE | 2.2/3.6 | 1500/2100 | steel |
| 150-155 mm HE | 6.9 | 3000 | steel |
| 122 mm rocket | 6.4 | 2200 | steel |
| 20-30 mm HE | .01-.05 | 40-90 | steel (small only) |

Per target, statistical (no fragment particles):
```
for each man in R = min(60, 6*nFrag^.33) with line of sight from burst point + .4 m:
  mu = nFrag * fragEff * Aexp / (4 pi r^2)      Aexp stand .55, crouch .35, prone .12 (.20 airburst), x visible part
  k = Poisson(mu); for each (max 4): choose size bin, v = v0*exp(-r/L), zone, Threat(Fragment, dc = 5.1 mm*mass_g^(1/3)) -> sections 5, 6
```
Example [C]: a 5 g fragment (dc 8.7 mm) at 1000 m/s passes 8.0 mm mild steel; a 1 g fragment has 386 m/s and 74 J left at 40 m and is stopped by a steel helmet (needs 97 J).

### 8.3 fragEff, the only tuned physical number
Physically it stands for soft ground, burial of the shell and micro-relief. Fitted to the web `boom` curve (w1_sim.js:288, with its extra .36 for heavy shells), P_inc .45 per fragment [C]:

| Shell | r m | web kill P standing | fragEff needed |
|---|---|---|---|
| Hand grenade | 3 / 5 | .23 / .10 | .53 / .59 |
| 18-pdr HE | 3 / 5 / 10 | .16 / .12 / .01 | .13 / .26 / .08 |
| 155 mm HE | 5 / 10 / 15 | .23 / .17 / .10 | .12 / .35 / .44 |
Start values: grenades .55, shells ground burst .20, 150 mm+ .30, airburst .55. Allowed range .1-.7. The physical curve is steeper near the burst and has a longer tail than the web curve; do not try to match every distance, match the number of men lost per shell on a standard target (section 13).

### 8.4 Canister, shrapnel, black powder
- Canister: real projectiles. 12-pdr about 40 iron balls of 60-80 g, 6-pdr and smaller 14-40, cone sigma 35 mrad each axis. Web: 40 balls (small 14), spread .085, used under `ARM.can` (175 m default) [W sim.js:292, guns.js:2-5].
- Shrapnel: time fuze burst at height h, `nb` balls (fz_art 260, br_art 44 [W guns.js]) of 11 g lead at shell speed + 60 m/s, cone half angle about 8 deg; ground ellipse; use Poisson per man like 8.2, Threat Ball m .011 dc 12.7 mm. Range error of the fuze `fe`, failure `tf`, duds `dud` stay data from `ARM`.
- Delay and dud logic: impact fuze needs resistance: does not work on a single man, works on ground, walls > .05 m, plates > 2 mm, horses .3.
- APHE: bursts after perforating at least .15 calibre; adds web spall rules.

---

## 9. Vehicles
Keep w1_dmg.js as the behind-armour model (port 1:1, see the vehicle spec). Interface change only:
```
face, facet, cos = RayVsBoxes(BOX, ray);  t = 5.6;
perforated? -> Punch(residual P_res, calibre, kind)     w1_dmg.js:73-78  (main ray .5+4.6 en m, HEAT .8+2.6 en; spall 2..12)
not perforated -> Sparks, crew shock: stun = clamp((E/1e6)/(weight t)*8, 0, 1.5) s [M]
```
en = clamp((P-A)/P, .03, 1), A = plate met: same definition as the web (w1_dmg.js:90). HE hits use the fixed value .5 (w1_dmg.js:95), near misses .35 (w1_dmg.js:103).
Old weapons against vehicles work with no special case. Results [C], perforable mild steel: longbow 1.5 mm, ballista bolt 6 mm, musket 4.4 mm at the muzzle, heavy musket 5.6 mm, 12-pdr at 300 m 14.5 mm RHA, 24-pdr class 20 mm at 300 m. So a 12-pdr can hole a WW1 tank side (6-12 mm) and an M113 (web arm 12-16), and is harmless to a Tiger (web 108/82/80 mm). Blunt shock of round shot on thin vehicles: HP of tracks, wheels, vision blocks: `P(part damaged) = clamp(E/250 kJ,0,.6)` for the part hit [M].
Open vehicles, vision slits, engine grilles: small openings as share of a facet: `op` in LAY; crews of open vehicles are ordinary men behind partial cover, so arrows and slings can hurt them.
Petrol/fire weapons: section 11.

---

## 10. Body collision and trampling

### 10.1 Impact
```
dv = 1.2 * v * M/(M + m_eff)        m_eff = 80 kg * (1 + .8*(braced ranks behind, max 6))
P(knocked down) = 1/(1+exp(-(dv-3.0)/.8))   [M]
P(dead/disabled by impact) = 1/(1+exp(6.9 - .090*dv_kmh))   pedestrian-type curve [S13, coefficients not confirmed, 50 % near 76 km/h]
striker: v' = v*M/(M + .8*m_eff)
```
| Striker | M kg | v m/s | dv on one man | effect |
|---|---|---|---|---|
| running man | 80 | 3.9 | 2.3 | stagger |
| horse + rider | 550 | 8.6 | 9.0 | down ~1.0, killed by impact .02 |
| chariot | 900 | 8.6 | 9.5 | down, wheels |
| elephant | 4000 | 4.8 | 5.6 | down .96 |
| tank 28 t | 28000 | 9 | 10.8 | down, tracks |
Speeds [W sim.js:103]. Elephants really reach 6.8 m/s [S14].
Impact alone rarely kills: horses disrupt, weapons and hooves kill.

### 10.2 Trampling and refusal
Man Down under: horse P_inc .12 per pass, chariot wheel .35, elephant foot .75, wheeled vehicle .6, track .97 [M]. Contact is tested once per striker per man per second.
Web kill rates to match: elephant `.62*V*DT/(F+1.2) * lanes` per step, half width 1.3 (scythed chariot 2.35) [W big.js:50]. Vehicles in the web game push men aside and only crush prone enemies, 5 % per tick [W w1_vsim.js:38]; port: standing men step aside with P .9 if they saw it 1 s before.
Horse refusal (behaviour, not physics, needed for realism and balance): a horse will not run onto a dense front of points or a solid wall. Within 8 m, if frontal density > 1.4 men/m and (points or bayonets >= 1/m) and front morale > 40: P(refuse) = .85 pike/square, .6 spear, .5 bayonet line, .2 other; then it stops at reach distance or turns. Against unformed men 0.
Horses fear elephants: web rule big.js:10-11.
Crowd pressure: position solver only (sim.js press). No crushing model in version 1.

---

## 11. Fire and heat
```
dose += q^(4/3) * dt     q in kW/m2, t in s           thresholds [M]: 250 pain/flee, 1000 Disabled .5, 2000 .95
```
| Source | q kW/m2 on the man | geometry | time |
|---|---|---|---|
| Flame jet (thickened fuel) | 150 | web 4.2 m radius at the end point, range 26 m [W w1_sim.js:227-237, w1_arms.js] | burst 1-2 s |
| Burning fuel on ground, 火油, 猛火油 | 60 | puddle, web 5 s | 5-40 s |
| Napalm | 100 | web ellipse (sim_modern.md 11.4) | 20 s+ |
| Fire arrow, torch | 5 local | ignition only | - |
| Burning house, inside | 40 | room | - |
Man in flame has P(leaves) 1; clothing keeps q 20 for 4 s after leaving. Web flamethrower: one trigger per 2.4 s, kill .36 per man in the zone (x.7 inside a structure), then ground fire 5 s at .12 per second to anyone; the zone is really 12-16 m square because `around2` has no radius test (sim_modern.md 9.5). Calibrate q and exposure time so that one trigger kills about the same number of men.
Ignition of buildings: `WMAT.fi` chance and `bs` burn rate, spread rules ruin.js:74-78 [W]. Fire arrows: ignition chance = fi * .15; incendiary shell fi * 1; HE fi * .3 [M].
Vehicles: jet on engine deck: P(fire) .12/s closed tanks, .3/s open or petrol [M]; web fuel fire .62 on fuel-tank hit stays.
Fire weapons do not use the perforation law; closed armour blocks the flame, openings pass share `op`.

---

## 12. Human factors: the tunable layer

### 12.1 Aim error
Two-component mixture. It reproduces the web curves far better than one Gaussian, and it is what battlefield fire looks like: some men aim, many do not.
```
r = rnd
if r < pa: angular error = N(0, sa) in azimuth and elevation          (aimed)
else:      N(0, su) with su = .12-.15 rad, mean elevation +.05 rad    (levelled only, or not aimed)
total mechanical error adds in quadrature: sm (weapon), range estimate error eR (relative) enters through the elevation table
```
Modifiers (apply to pa and sa):
```
pa' = clamp(pa * acc * (1 - .75*min(1, sup/100)) * (1-.35*fat) * mv * smoke, .02, .97)
sa' = sa * (1 + .008*sup) * (1 + .5*fat) * (moving shooter 1.5-3) * (night 1.3-2)
mv: walking .25 (rifles, bows), horse archers .72, vehicles by stabiliser below ; smoke > 1: .85 ; morale < 40: .72
prone or rested: sa*.7 ; correction shots on the same target: sa*max(.45, 1-.2 n) for direct guns, (1.5-.2 n) for artillery
```
The suppression, fatigue, smoke, morale and adjustment numbers are the web ones (sim.js:178, w1_sim.js:207, 276; w1_vsim.js:46).

Fit results [C]. Target for formation weapons: rank line, height 1.7 m, lateral fill .72. Target for single-man weapons: .45 x 1.7 m. Kill per hit assumed: .85 musket and rifle vs line, .6 arrow and pilum, .75 rifle, .6 SMG.

| Weapon class | Web formula | pa | sa mrad | su rad | rms log error |
|---|---|---|---|---|---|
| Smoothbore musket vs line | .36 exp(-d/38)+.012 | .65 | 80 | .15 | .23 |
| Rifle 1850-1900 vs line | .17 exp(-d/95)+.02 | .15 | 10 | .15 | .07 |
| Bow, crossbow, direct part | .30 exp(-d/52)+.012 | .45 | 25 | .15 | .07 |
| Pilum volley | .40 exp(-d/34) | .50 | 30 | .15 | .01 |
| Rifle 1914-45 vs one man | (.02+.46 e^(-d/140))*(.045+.44 e^(-d/38)) | .25 | 9 | .12 | .11 |
| Sniper | p .92, L 480 | .35 | 4 | .12 | .27 (add distance-dependent pa) |
| SMG | p .40, L 42 | .45 | 24 | .12 | .17 |
Gravity drop was left out of the fit (the aim table compensates it).
Meaning: pa .15 with sa 10 and pa .65 with sa 80 describe different troops, not different barrels. For comparison, range tests: 50 % hits on a 1.67 x .3 m target at 100 m for old smoothbores [S5]; Prussian grenadiers 1755 46 % at 150 paces on a screen of about 9 x 9 m [S15]; 1813-type trials 138 of 200 at 100 paces on a wall target [S15]. Battle values are 5-10 times lower; about 130 rounds per casualty at Chotusitz [S15]. M1 rifle marksman .24 vs .96 from a rest at 300 yd [S10].

Mechanical dispersion sm (mrad, 1 sigma) [M]: smoothbore 4-5, rifled musket 1.0, bolt rifle .4, sniper .2, SMG 2, MG burst 2.5-4, bow 5, sling 12, javelin 25, 12-pdr 2.5, rifled field gun 1880 1.0, QF gun .5, tank gun WW2 .35, 120 mm .2, RPG 4, mortar 3 (range x1.5).

Guns and tanks, web values [W w1_vsim.js:46]: lateral `tri*sd*.6`, range `tri*d*sd*1.6`, tri has sigma .408: sd .0062 stationary -> 1.5 mrad lateral. moving: .016 WW2; Cold War by stabiliser `[.016,.012,.0085,.0068]`; HE sd .011 stationary, .028 moving; x fire control `V.fc`; x (1.5-.5*crew). Port: sa = .245*sd rad both axes for direct fire, range error through elevation only. Field guns [W w1_sim.js:276]: lob .034, AT .0058-.012, HE .010-.013. Pre-1914 cannon azimuth `.0095/acc`, lob .030 [W sim.js:292].

### 12.2 Rate of fire
Reload times are data from KIND.reload and ARM.c/ml: `reload*(.86+.28 rnd)*(1+.35 fat)`, aim .75-1.2 s (sim.js:175); small arms cycle c, magazine mag, reload ml (w1_arms.js). Guns `c*(.9+.3 rnd)`, moving x1.35, loader factor 1.35-.35*lq (w1_vsim.js:46).

### 12.3 Suppression and morale input from physics
Physics emits events, the morale spec consumes them:
| Event | Payload | Suggested weight to match the web |
|---|---|---|
| NearMiss | shooter faction, d_miss < 2.5 m, E, kind | rifle 2.6 per trigger on a squad in the open, .86 in cover (sim_modern.md 20.3), scaled by min(1.5,(E/3000)^.25); arrows .3 for formations |
| Hit, Casualty | cause, facing | web morale 100/n0*(1.25..1.55), flank 1.45, rear 1.75 (sim.js:188); squads 54/n0 |
| Blast | W, r | heavy .8*kg^.33 style, table sim_modern.md 20.2 |
| CavalryClose, BigAnimalClose, TankClose | mass, speed, distance | web shockTest sim.js:162; tank fear w1_vsim.js:37 |
Never apply both a physical effect and the old statistical one.

### 12.4 Mapping of the old unit stats

| Web stat | New meaning |
|---|---|
| acc | multiplies pa |
| reload | cycle |
| atk | melee skill skA and part of the weapon choice |
| def | split: def = skD * armourFactor (section 13.2) |
| parr | must come out of ArmourSet + shield; used as test target |
| pbul | same for bullets |
| pen | arrow head q |
| mor, fury, wall, square, pike flags | unchanged, behaviour |
| hp of big animals | bodyScale |

---

## 13. Calibration method

### 13.1 Fixed and tunable
- FIXED: masses, speeds, calibres, Cd, S0, exponents, S_mat, q, material thickness, wound curves, blast curve, body geometry, gravity.
- TUNABLE PER UNIT: pa, sa, reload multiplier (.8-1.25), melee skA and skD, L0 per weapon class, target choice weights, fire discipline range, morale start, casualty-morale factor, suppression factor, refusal probability.
- TUNABLE PER CLASS: fragEff.
- If a same-era pair cannot be matched inside the limits, change the ArmourSet within historical variation (thickness +-20 %, coverage +-.1) before touching anything else. Document it.
- Nothing is tuned across eras (user requirement: no cross-era balance).

### 13.2 Three stages
Stage A, analytic, at load time or offline, milliseconds.
```
for each unit U with weapon w and each reference opponent T in the same era (weights = how often they meet):
   Pinc(w,T,d) = integral over zones and armour with sections 5-6            (no random numbers)
   missiles: solve (pa, sa) by least squares on log P over d = 15..range: Phit(d;pa,sa)*Pinc = P_web(d)*parr^pen (or pbul)
   melee:    pLand_ref = .15*atk/def / mean Pinc ; skA = atk, skD = def*meanPinc(T armoured)/meanPinc(unarmoured)
   L0 = .15 / meanPinc(unarmoured)
```
This makes the expected kill rate per shot or blow equal to the web game for the reference opponent. Against other targets the physics decides.
Armour check [C], ratio of P_inc to an unarmoured man:

| Set | arrow 79 J | sword 90 J | spear 110 J | musket 1703 J | web `parr` |
|---|---|---|---|---|---|
| linothorax, helmet, greaves (no shield counted) | .62 | .53 | .60 | .96 | .42-.55 with shield |
| mail hauberk + jack + helmet | .34 | .35 | .36 | .90 | .28-.42 knights |
| late plate harness | .30 | .17 | .15 | .89 | .28-.42 |
| Song step armour 步人甲 | .28 | .29 | .29 | .88 | not looked up |
| buff coat + 2.8 mm cuirass | .50 | .47 | .51 | .91 | not looked up |
The model lands inside the web range without tuning.

Stage B, duels: headless C#, 500 seeds per pair, equal-cost groups on flat ground, both directions of attack. Compare with the same duel run in the browser Sim (section 14.2): loss ratio within +-15 %, duration +-25 %, break time +-25 %. Adjust, in this order: pa (missile units), skA/skD (melee units), casualty-morale factor. Damped update: `x *= (target/actual)^.5`, clamp each step to +-15 %, stop at 8 rounds.
Stage C, whole battles: era match-ups by nation, both AIs, 100 seeds; win rate within +-6 points of the web result. The web README (134) says that strengths follow history, not 50/50, so the target is the web win rate and not equality. Adjust only morale start and cost.

Standard targets for unit tests: (a) line 3 ranks x 60 men, .6 m spacing, 1.0 m depth; (b) column 12 x 12; (c) squad of 9 in 30 x 12 m, standing / prone / behind sandbags; (d) 1 tank front / side; (e) one house wall.

### 13.3 Regression tests (must stay green after any change)
1. Table 5.3 within +-3 % of the model column.
2. Integrator table 2.3.
3. Mean P_inc table 6.2 and the armour table 13.2.
4. For every GUN2 gun: perforation at 0 m = P0 +-1 %, at 1000 m within 15 % of the web curve.
5. Phit fits: musket .30/.21/.13/.045 at 15/30/50/100 m +-25 %.
6. Determinism: same seed, 1 thread and 16 threads -> same hash of all soldier states after 6000 ticks.
7. Sanity across eras: sling vs any tank 0 perforations; long rod keeps 95 % of its energy after 8 men and 88 % after 20 men (+-2 %); RPG kills an elephant with one body hit > .9.

---

## 14. Export

### 14.1 Automatic export (browser, dynamic import from the running page, no rewriting)

| Call | Gives | Size |
|---|---|---|
| `import('./js/data.js')` -> KIND, NAT, ERA, FAME | all unit stats incl. acc, atk, def, parr, pbul, pen, reload | 300 KB est. |
| `import('./js/guns.js')` -> ARM, SHOT, GUNS | cannon data pre-1914, `ARM` collides by name with w1_arms | 6 KB |
| `import('./js/ruin.js')` -> PH, FT, HARD, pen | shell mass, calibre, speed, filler, shape; load w1_vsim.js first, vehInit adds rows at run time | 10 KB |
| `import('./js/ruinmat.js')` -> WMAT, wallOf | wall materials | 2 KB |
| `import('./js/w1_arms.js')` -> ARM, BURST, RG, HG, NW, VEH, AIR | small arms, grenades, vehicles, merged for 1914-1989 | 100 KB |
| `import('./js/w2_arms.js')` -> GUN2 (import w3_arms.js before reading, GUN3 is merged by side effect, w3_arms.js:47) | cal, ap [P0, D], he, v, ht | 15 KB |
| `import('./js/w3_arms.js')` -> MSL, FST, CREW3, SPF3 | missiles, disposable launchers | 10 KB |
| `import('./js/w1_box.js')` -> BOX | vehicle boxes | 10 KB |
| `import('./js/w1_dmg.js')` -> LAY(k) for each VEH key, PN | seats, components | 100 KB est. |
| `import('./js/w1_cov.js')` -> KD | cover kinds | 2 KB |
| `import('./js/tac.js')` -> COV, TV | terrain factors | 1 KB |
| `import('./js/big.js')` -> BR, BIG | elephant and chariot data | small |
Use JSON.stringify with a replacer that drops functions; infinite and 1e9 decay values mark HEAT.
Not exported by the source: projectile speeds `PV` (sim.js:20) and `TS` (w1_sim.js:9): copy by hand: bolt 62, javelin 21, stone 38, bola 19, arrow 46, pilum 21; TS 1/.56/.30.

### 14.2 Calibration data from the web game
Run Sim and WSim in the page without drawing (see sim_modern.md 21: `new G.sim.constructor(G.view.W, G.sim.sc, seed)`, `step()` in a loop, clear `ev`). Record per run: unit kind, start n, lost, killed, time of break, end time, winner. Output one CSV row per unit; 100 seeds x about 200 pairs x 2 rows = 40 000 rows, 3 MB. Not run for this spec.

### 14.3 By hand
All formulas of sections 2-12; the data columns that the web game does not have: projectile mass, dc, q, aFlesh, ArmourSet and shield per unit kind (about 845 baked unit files; number of distinct kinds not counted), melee weapon class per kind, W and nFrag per shell.
Suggested shortcut: a rule table by kit flags (KIND.shd, wall, spear, pike, lance, plate, steel, parr band, nation, era) gives a first ArmourSet; then hand-check the kinds with model/web `parr` ratio outside .8-1.25.

---

## 15. Data tables

### 15.1 Missiles and guns
E and mild-steel columns: at the muzzle / at the check range [C]. m, v0 from [W] where the web game has them, else [M]. Drag: S sphere, G1, G7, K constant on shaft area. Steel column: mild steel, except rows with dc over 30 mm = RHA.

| key | Weapon | m kg | dRef mm | drag f | v0 | dc mm | q | at m | v | E J | steel mm |
|---|---|---|---|---|---|---|---|---|---|---|---|
| sling_st | sling stone | .10 | 42 | S 1 | 38 | 30 | 5 | 60 | 30 | 72/44 | .1/.1 |
| sling_pb | lead glans | .045 | 20 | S .8 | 48 | 18 | 2.6 | 60 | 44 | 52/43 | .3/.2 |
| bow_self | self bow, bronze or iron head | .035 | 9 | K 2.3 | 48 | 10 | 1.6 | 60 | 41 | 40/30 | .6/.5 |
| bow_comp | composite bow | .040 | 8.5 | K 2.2 | 58 | 9 | 1.35 | 60 | 52 | 67/53 | 1.1/.9 |
| bow_long | longbow, bodkin | .060 | 10.5 | K 2.3 | 58 | 9 | 1.25 | 60 | 51 | 101/79 | 1.5/1.3 |
| xbow_h | Han crossbow 弩 | .055 | 8.5 | K 2.0 | 58 | 10 | 1.35 | 60 | 54 | 93/79 | 1.2/1.1 |
| xbow_w | windlass crossbow | .080 | 12 | K 1.8 | 58 | 10 | 1.25 | 60 | 53 | 135/112 | 1.7/1.5 |
| jav | javelin | .90 | 20 | K 1.3 | 20 | 14 | 1.6 | 20 | 20 | 180/178 | 1.2/1.2 |
| pil | pilum | 1.9 | 28 | K 1.3 | 17 | 11 | 1.25 | 15 | 17 | 275/272 | 2.5/2.5 |
| dart | scorpion bolt | .25 | 18 | K 1.6 | 75 | 14 | 1.25 | 100 | 68 | 703/576 | 3.7/3.2 |
| bal | ballista bolt, 床弩 | 1.0 | 30 | K 1.4 | 65 | 18 | 1.25 | 100 | 61 | 2113/1871 | 6.0/5.5 |
| bal_st | stone thrower 26 kg | 26 | 270 | S 1 | 50 | 180 | 5 | 100 | 47 | 33k/29k | momentum |
| treb | trebuchet, 回回炮 | 100 | 420 | S 1 | 45 | 300 | 5 | 100 | 43 | 101k/93k | momentum |
| fire_l | fire lance pellets 火枪 | .004 | 10 | S 1 | 120 | 10 | 3 | 10 | 113 | 29/26 | .3/.3 |
| hgon | hand cannon | .050 | 20 | S 1 | 200 | 20 | 2.6 | 50 | 181 | 1000/819 | 1.9/1.7 |
| arq | arquebus | .017 | 15 | S 1 | 400 | 15.5 | 2.6 | 50 | 308 | 1360/804 | 3.1/2.2 |
| mus16 | heavy musket | .045 | 19 | S 1 | 450 | 19.5 | 2.6 | 50 | 376 | 4556/3174 | 5.6/4.4 |
| mus18 | flintlock musket | .0275 | 17.5 | S 1 | 450 | 17.8 | 2.6 | 50 | 352 | 2784/1703 | 4.4/3.1 |
| pist | horse pistol | .015 | 15 | S 1 | 250 | 15.2 | 2.6 | 25 | 226 | 469/382 | 1.5/1.3 |
| bakr | flintlock rifle | .0225 | 15.5 | S 1 | 400 | 16 | 2.6 | 100 | 270 | 1800/823 | 3.7/2.1 |
| minie | rifle musket | .0324 | 14.6 | G1 .85 | 290 | 15.5 | 2.6 | 100 | 268 | 1362/1164 | 3.1/2.8 |
| drey | needle gun | .031 | 13.6 | G1 .8 | 295 | 14.5 | 2.6 | 100 | 276 | 1349/1178 | 3.3/3.0 |
| bl11 | 11 mm breech-loader | .025 | 11 | G1 .75 | 430 | 12 | 2.6 | 100 | 385 | 2311/1857 | 5.9/5.1 |
| r88 | 8 mm smokeless, round nose | .0147 | 8.2 | G1 .75 | 620 | 8.5 | 2.6 | 100 | 561 | 2825/2313 | 9.8/8.6 |
| r98 | 7.9 mm spitzer | .0128 | 8.2 | G7 1.35 | 785 | 8.4 | 2.6 | 100 | 711 | 3944/3240 | 12.5/10.9 |
| r06 | 7.62x63 ball | .0098 | 7.8 | G7 1.15 | 853 | 7.8 | 2.6 | 100 | 775 | 3565/2944 | 12.7/11.1 |
| m80 | 7.62x51 ball | .0095 | 7.8 | G7 1.15 | 838 | 7.8 | 2.6 | 100 | 759 | 3336/2734 | 12.1/10.5 |
| m43 | 7.62x39 | .0079 | 7.9 | G7 1.35 | 715 | 7.9 | 2.3 | 100 | 611 | 2019/1473 | 9.2/7.4 |
| m855 | 5.56x45 | .0040 | 5.7 | G7 1.15 | 930 | 5.7 | 2.3 | 100 | 824 | 1730/1359 | 11.7/9.9 |
| p9 | 9x19 | .0075 | 9 | G1 .9 | 390 | 10 | 2.6 | 50 | 342 | 570/439 | 2.7/2.3 |
| p762 | 7.62x25 | .0055 | 7.8 | G1 .9 | 490 | 8.2 | 2.6 | 50 | 420 | 660/486 | 3.8/3.0 |
| p45 | .45 ACP | .0149 | 11.5 | G1 .9 | 280 | 13 | 2.6 | 50 | 265 | 584/522 | 2.1/1.9 |
| ap762 | 7.62 AP, hard plate | .0107 | 7.8 | G7 1.2 | 830 | 6.2 | 2.17 | 100/500 | 757/494 | 3066/1306 | 12.5/6.9 hard |
| hm127 | 12.7 mm AP, hard plate | .0483 | 12.7 | G7 1.2 | 818 | 10.9 | 1.94 | 100/500 | 775/615 | 14.5k/9.1k | 21.6/15.7 hard |
| hm145 | 14.5 mm AP, hard plate | .0635 | 14.5 | G7 1.2 | 988 | 12.4 | 1.94 | 100/500 | 941/765 | 28k/18.6k | 29.7/22.3 hard |
| c20 | 20 mm with core, hard plate | .110 | 20 | G7 1.2 | 1050 | 12 | 1.94 | 100/500 | 998/799 | 55k/35k | 48.7/35.8 hard |
| c30 | 30 mm AP, hard plate | .40 | 30 | G7 1.2 | 970 | 20 | 1.6 | 100/500 | 938/816 | 176k/133k | 72/59 hard |
| falc | falconet, 佛郎机 | .60 | 48 | S 1 | 380 | 48 | 2.2 | 200 | 286 | 43k/25k | 9.8/6.6 |
| g6 | 6-pdr | 2.75 | 90 | S 1 | 430 | 90 | 2.2 | 300 | 302 | 254k/125k | 16.9/10.4 |
| g12 | 12-pdr | 6.0 | 118 | S 1 | 430 | 118 | 2.2 | 300 | 322 | 555k/311k | 21.7/14.5 |
| g24 | 24-pdr class | 10.9 | 142 | S 1 | 450 | 142 | 2.2 | 300 | 353 | 1.10M/.68M | 28.6/20.4 |
| gpk | rifled 78 mm 1870 | 4.3 | 78.5 | G1 1 | 340 | 78.5 | 2.2 | 500 | 300 | 249k/193k | 19/16, tBreak .4 |
| g75 | 75 mm QF | 5.4 | 75 | G1 .9 | 550 | 75 | 1.8 | 500 | 477 | 817k/614k | HE: tBreak .4 |
| p2 | 40 mm AP | 1.08 | 40 | G7 1.35 | 790 | 40 | 1.25 | 500 | 687 | 337k/255k | 72/60 |
| m3 | 75 mm L/40 | 6.63 | 75 | G7 1.35 | 619 | 75 | 1.14 | 500 | 564 | 1.27M/1.06M | 98/86 |
| f34 | 76 mm L/42 | 6.3 | 76.2 | G7 1.35 | 655 | 76.2 | 1.38 | 500 | 595 | 1.35M/1.11M | 88/77 |
| k42 | 75 mm L/70 | 6.8 | 75 | G7 1.35 | 925 | 75 | 1.04 | 500 | 861 | 2.91M/2.52M | 185/168 |
| p17 | 17-pdr | 7.7 | 76.2 | G7 1.35 | 880 | 76.2 | 1.03 | 500 | 823 | 2.98M/2.61M | 186/170 |
| k36 | 88 mm L/56 | 10.2 | 88 | G7 1.35 | 773 | 88 | 1.03 | 500 | 720 | 3.05M/2.64M | 162/147 |
| d10 | 100 mm | 15.9 | 100 | G7 1.35 | 895 | 100 | 1.30 | 500 | 847 | 6.37M/5.70M | 200/186 |
| d25 | 122 mm | 25 | 122 | G7 1.35 | 781 | 122 | 1.38 | 500 | 739 | 7.63M/6.83M | 176/163 |

"hard" = thin hard armour, S 1.2. Shot masses of the WW2 guns are [M].

Rods and jets (P0 mm RHA at the muzzle, web values):

| key | Round | P0 | v0 | kind | key | Weapon | P0 | v | guidance |
|---|---|---|---|---|---|---|---|---|---|
| m68 | 105 mm | 300 (jet 390) | 1470 | Rod | rpg2 | RPG-2 | 180 | unknown | - |
| m68b | 105 mm M833 | 440 | 1500 | Rod | rpg7 | RPG-7 | 290 | 200 | - |
| l11b | 120 mm L23 | 470 | 1530 | Rod | cg | Carl Gustaf | 380 | unknown | - |
| m256 | 120 mm M829 | 600 (600) | 1650 | Rod | sag | AT-3 | 380 | not noted (copy HJ-73: 115) | mclos |
| u5 | 115 mm | 290 (390) | 1610 | Rod | tow, tow2 | TOW | 430, 800 | tow2 235 | saclos |
| a46 | 125 mm | 415 (460) | 1780 | Rod | mil | MILAN | 530 | 190 | saclos |
| d10+ | 100 mm late | 200 (330) | 895 | Shot | hf, mav | Hellfire, Maverick | 760, 900 | mav 240 | las, fnf |
For rods set m = 3.5-4.6 kg, dc = 24-27 mm [M]; only needed for flesh, buildings and shock.

### 15.2 Body protection
Equivalent mild steel mm for Point / Edge / Ball / Fragment. kg/m2 for fatigue. Numbers with [S3] come from the Williams energies through 5.2; the rest [M].

| key | Protection | tP | tE | tB | tF | kg/m2 | dE blunt |
|---|---|---|---|---|---|---|---|
| cloth | tunic, uniform | .05 | .05 | 0 | .05 | .5 | .9 |
| quilt16 | quilted coat, 16 layers [S3] | .95 | .62 | .15 | .4 | 4 | .5 |
| jack26 | jack, 26 layers [S3 edge] | 1.2 | 1.16 | .2 | .6 | 6.5 | .45 |
| lino | laminated linen 11 mm (about 2 mm bronze vs arrows, disputed [S16]) | 1.45 | 1.0 | .25 | .5 | 7 | .35 |
| cotton | 棉甲, padded cotton with plates | 1.4 | 1.3 | .5 | .8 | 10 | .35 |
| leath5 | leather 5 mm [S3 edge] | .59 | .44 | .1 | .3 | 5 | .6 |
| buff5 | buff coat 5 mm [S3 edge] | .65 | .56 | .15 | .35 | 5 | .55 |
| boil5 | hardened leather 5 mm [S3] | .67 | .67 | .12 | .35 | 5 | .45 |
| rhino | lacquered hide armour 犀甲, 皮甲 | .8 | .8 | .15 | .4 | 7 | .4 |
| brScale | bronze scale 1 mm on leather | 1.0 | 1.1 | .7 | .9 | 11 | .3 |
| brPl1 | bronze plate 1.0 mm | .72 | .85 | .72 | .72 | 8.8 | .15 |
| brPl15 | bronze plate 1.5 mm | 1.08 | 1.3 | 1.08 | 1.08 | 13 | .12 |
| mail | riveted mail (rings split near 80 J) [S3] | 1.31 | 1.6 | .35 | .6 | 9 | .75 |
| mailJ | mail over jack (120 J) [S3] | 1.74 | 2.2 | .5 | .9 | 13 | .35 |
| dmail | doubled mail | 1.9 | 2.3 | .6 | 1.0 | 15 | .4 |
| lamFe | iron lamellar 1.2 mm, overlap | 1.5 | 1.7 | 1.1 | 1.3 | 14 | .2 |
| mingg | 明光铠 plate and lamellar | 1.6 | 1.8 | 1.3 | 1.4 | 15 | .18 |
| songS | 步人甲 lamellar, heavy | 1.9 | 2.0 | 1.5 | 1.6 | 18 | .18 |
| lorS | lorica segmentata 1.2 mm | 1.2 | 1.5 | 1.0 | 1.1 | 10 | .15 |
| hamS | lorica hamata, doubled shoulders | 1.4 | 1.7 | .4 | .7 | 10 | .7 |
| brig | brigandine 1.2 mm steel | 1.5 | 1.7 | 1.2 | 1.3 | 13 | .2 |
| pl13 | steel breastplate 1.3 mm | 1.2 | 1.4 | 1.1 | 1.2 | 10 | .1 |
| pl15h | hardened plate 1.5 mm | 1.63 | 1.9 | 1.5 | 1.6 | 12 | .1 |
| pl20h | hardened plate 2.0 mm | 2.17 | 2.5 | 2.0 | 2.1 | 16 | .08 |
| cu28 | cuirass 2.8 mm iron | 2.0 | 2.4 | 2.0 | 2.0 | 22 | .08 |
| cu5 | proof cuirass 5 mm iron | 3.6 | 4 | 3.6 | 3.6 | 39 | .06 |
| tosei | Japanese plate cuirass 1.5-2 mm | 1.6 | 1.9 | 1.5 | 1.6 | 14 | .12 |
| hBr | bronze helmet 1.2 mm | .87 | 1.1 | .87 | .87 | 10 | .5 |
| hFe | iron helmet 1.5 mm | 1.1 | 1.4 | 1.0 | 1.1 | 12 | .45 |
| hSt | hardened helmet 1.5-2 mm | 1.9 | 2.2 | 1.7 | 1.9 | 14 | .4 |
| hMn | steel helmet 1916-1980, 1.1 mm | 1.37 | 1.6 | 1.37 | 1.5 | 9 | .4 |
| hAr | aramid helmet | 1.3 | 1.5 | 2.6 | 3.0 | 8 | .35 |
| flak | nylon flak vest | .7 | .8 | .9 | 1.8 | 6 | .5 |
| arV | aramid vest | .8 | 1.0 | 2.6 | 3.0 | 7 | .3 |
| tiV | titanium plate vest | 1.6 | 2 | 2.8 | 3.2 | 12 | .2 |
| cer | hard plate, rifle rated (rare before 1990) | 8 | 8 | 14 | 14 | 30 | .15 |
| barding | horse armour, lamellar or plate 1 mm | 1.2 | 1.4 | .9 | 1.0 | 11 | .2 |

Shields (geometry w x h m):

| key | Shield | w x h | tP | tE | tB | kg |
|---|---|---|---|---|---|---|
| aspis | wood 8-10 mm + bronze .5 mm | .90 round | 1.4 | 1.6 | .6 | 7 |
| scut | plywood 6-10 mm | .75 x 1.05 | .9 | 1.3 | .3 | 7 |
| round | plank 8-10 mm | .85 round | .9 | 1.1 | .3 | 6 |
| kite | plank + leather | .55 x 1.1 | 1.0 | 1.2 | .3 | 6 |
| pav | pavise 盾车, 20-25 mm | .9 x 1.3 | 1.9 | 2.5 | .7 | 12+ |
| rattan | 藤牌 | .85 round | .8 | 1.2 | .15 | 3 |
| wicker | wicker, hide | .9 x 1.5 | .6 | .7 | .1 | 5 |
| buck | steel buckler | .35 round | 1.3 | 1.6 | 1.1 | 1.5 |
| gshield | gun shield, hard plate 4-6 mm | per model | 7 | 9 | 7 | - |

Structures: table 5.5. Vehicles: web `arm`, `ah`.

---

## 16. Worked examples (model output, single hit, normal impact unless stated)

| # | Case | Steps | Result |
|---|---|---|---|
| 1 | Lead glans vs bronze helmet 1 mm | E 41 J; E_req 242 J | stopped; blunt 41*.5 - 10 = 10 J: stun .10 |
| 2 | Longbow at 200 m vs breastplate 1.5 mm mild, 30 deg | v 42, E 53 J; E_req 117 J | stopped; limbs and gaps still open |
| 3 | Longbow at 60 m vs mail + jack | 79 J; E_req 120 J | stopped; at contact 101 J still stopped |
| 4 | Couched lance vs mail + jack | E 350; E_req 120*(16/9)^1.55 = 293 J | passes with 57 J, Wounded or Disabled |
| 5 | Musket 50 m vs 2.8 mm cuirass | mild steel 1400 J, slaggy iron (t_eq 2.0) 882 J, available 1703 J | passes with 300-820 J: weak to serious wound |
| 6 | Musket 50 m vs 5 mm proof, mild-steel quality | 1703 vs 3244 J | stopped (slaggy iron, t_eq 3.6, needs 2070 J: also stopped) |
| 7 | Musket 50 m vs plate knight, tB 1.5 mm | needs 581 J | passes, deposit about 500 J: P_inc .76 thorax |
| 8 | 12-pdr at 300 m into pike block | 311 kJ, 25 kJ per man | goes through the full depth of 16, bounces on |
| 9 | 12-pdr at 300 m vs WW1 tank side 8-12 mm / Tiger 82 mm | perforates 14.5 mm | hole and crew casualties / no effect except tracks, optics |
| 10 | 14.5 mm rifle vs hoplite shield, bronze, body | 28 kJ vs about 310 J total | unaffected by armour; next 10+ men also hit |
| 11 | 7.62x51 at 100 m vs late plate harness | 10.5 mm mild | unaffected: P_inc about .8 |
| 12 | 9 mm vs heavy cuirass 2.8 mm iron | 439 J at 50 m vs 361 J for t_eq 2.0 | passes with 80 J; proof 5 mm needs 846 J and stops it |
| 13 | 5 g fragment, 1000 m/s | 8.0 mm mild | body armour before 1950 does not help; at 200 m/s 100 J vs 221 J: helmet stops it |
| 14 | RPG-7 vs elephant | jet 290 mm RHA = 2.2 m flesh; burst W .4 | Disabled on body hit |
| 15 | 120 mm rod vs file of hoplites | 5.1 MJ, 31 kJ per man | 95 % of the energy left after 8 men; 1 file killed only, no burst: HEAT or canister is the right round |
| 16 | 155 mm HE at 10 m, line standing | dP 40 kPa with ground factor, mu = 3000*.3*.55/1257 = .39 | hit .33, kill about .15; web .17 |
| 17 | Cavalry charge on loose archers | dv 9 m/s | front man down, hooves .12, lance 1 kill |
| 18 | Cavalry on pikes | refusal .85; else pike E = 5 kN*.15 = 750 J | horse barding 1.2 mm eq (E_req about 130 J): horse Disabled likely |
| 19 | T-34 over a phalanx | knocks down, track .97 | about 1 kill per .5 m on track width |
| 20 | Greek fire, 猛火油柜 vs tank engine deck | .12/s | a tank burns after about 8 s of fire |

Cross-era consequence for the AI: target choice must query `ExpectedEffect(weapon, target, d)` (API below) and not weapon classes; units without any effective weapon should avoid, flank to crews, use fire, or flee.

---

## 17. API and tick order

```csharp
public sealed class PhysicsWorld {
  public void Tick(float dt);                                                    // 0.05
  public int  Spawn(int ammo, Vector3 p, Vector3 v, int shooter, int faction);   // thread-local queue, merged by (tick, shooter, seq)
  public bool Aim(int ammo, Vector3 from, Vector3 to, Vector3 vTgt, bool high, out Vector3 v0, out float tof);
  public float ExpectedEffect(int weapon, int targetClass, float d);             // P(loss) per shot, cached table [weapon][armourSet][8 ranges]
  public void Strike(int man, int target, int melee, float vClose);
  public void Burst(int burst, Vector3 p, Vector3 vShell, int by);
  public void Heat(Vector3 p, float r, float kw, float dur);
}
static class Terminal {
  public static float ERequired(in Threat t, float mm, float S, float n);
  public static LayerResult Layer(ref Threat t, in LayerDef l, ref Rng r);       // Stopped, Ricochet, Perforated
  public static Outcome Flesh(ref Threat t, Zone z, float scale, ref Rng r);
}
struct Rng { ulong key; }   // counter based: hash(seed, tick, entity, purpose, n); never a shared stream
```
```
Tick:
 1 weapon cycles and melee state machines write shots, strikes            parallel over units
 2 merge spawn queues in id order
 3 projectile substeps: integrate, sweep, collect hits                    parallel over projectile chunks
 4 sort hits by (time in tick, projectile id); resolve serially per target cell or globally
 5 strikes, bursts, heat, collisions -> same resolver
 6 apply outcomes; emit events to morale, view, audio
```
A projectile that dies in step 4 because an earlier hit stopped it discards its later hits; a target already dead lets the projectile continue. Hits on one man in one tick are applied in time order.

Projectile state machine: `Fly -> Hit -> {Embedded, Fly(residual), Fly(ricochet), Burst, Dead}`; round shot `Fly -> Bounce -> Roll -> Stop`; missile `Boost -> Guided -> Wild -> Burst/Dead`.
Ricochet from ground: grazing angle b, critical bc: water 7, wet soil 8, dry soil 14, stone and ice 25 deg [M]; `P = clamp(1.4*(1-b/bc),0,1)`; v *= .62 horizontal, vy = .32|vy| + .022 vh for shot [W sim.js:297]; bullets keep .5 v, f*3. A bouncing or rolling shot over 20 m/s still kills. End when v < 12 m/s.
Render: the view gets projectile start, velocity and time; tracers and arrows are drawn by GPU from these, with corrections only on events.

### 17.1 Cost estimate (not measured)

| Work | Count at 8000 soldiers | Unit cost | Per tick 50 ms |
|---|---|---|---|
| Musket or rifle battle, live projectiles | 1000-3000 | .3 us per substep incl. grid | 1-3 ms / threads |
| 3000 archers, flight 5 s | 4000-8000 | .15 us (skip soldier test above 3 m) | 1 ms / threads |
| MGs, 200 at 10 rounds/s | 100 spawns per tick, 700 live | .3 us x 4 | 1 ms / threads |
| Hits | 50-300 | 1 us | < .3 ms |
| HE burst | 1-10 | 60 men x .4 us | < .3 ms |
| Melee strikes | 2000 engaged / 1.7 s = 60 | 1 us | < .1 ms |
| Aim tables | at load | 200 weapons x 1400 solves x 20 us | 6 s on one thread, cache to disk |
Physics should stay below about 3 ms on 8 threads. Movement, vision and AI will cost more than physics.
Soldier grid: 2 m cells, rebuilt each tick by counting sort (8000 men about .1 ms). Sweep: DDA over cells, height reject first (ray above 2.2 m or 3.2 m mounted), then box test.

---

## 18. Pitfalls
1. The web ranges are not compressed for bullets but HE effects and shell speeds are. Real speeds + web maps (+-600 m) mean guns hit almost at once; dispersion, not flight time, must carry the balance.
2. `parr`, `pbul`, `def` must not be multiplied on top of physical armour.
3. `arm` of vehicles is line-of-sight mm. Adding real slope counts it twice.
4. Two objects named `ARM` (guns.js and w1_arms.js). Rename at export.
5. Web `penetration D > 1e8` marks HEAT (w1_vsim.js:10, 58).
6. HE shells in `PH` get filler `g.he||.2` for vehicles (w1_vsim.js:13): not real; use table 8.2.
7. Units in q: S0 needs metres. An error of mm vs m gives 10^4.
8. Friendly fire: dense formations shoot through their own front ranks. Without slot offsets and the cone guard rear ranks will kill the front. Test early.
9. More hits than kills changes the look: many Wounded men. Keep them fighting at reduced skill, otherwise battles become too slow or too fast.
10. High arcs into deep formations: range error matters more than angle; the fit table covers direct fire only. Fit eR for volleys over 100 m separately (start .08 trained, .15 levy [M]).
11. Web rules at 10 Hz per tick need conversion (sim_modern.md section 19).
12. Overkill: heavy shot kills through many men; the web energy budget 7 stopped after about 4 men. Same-era artillery will be deadlier against columns. Compensate with sa and reload, not by weakening the shot.
13. Projectiles that miss continue and hit units behind: total losses rise by the stray share. Stage B covers it only if targets have neighbours: include 3-unit-deep tests.
14. Float determinism: use only + - * / sqrt in the core; replace exp, ln, pow by own table or polynomial functions if replays between machines are required.
15. Fit parameters of rifles (pa .15, sa 10) are not unique; constrain sa >= mechanical error x3.

## 19. Two-side assumptions
- Physics itself has none if it uses faction ids only for credit and events.
- `this.kills=[0,0]` and `kills[1-v.side]` (sim.js:23; w1_dmg.js:55): credit must go to the shooter's faction; environment deaths go to faction -1.
- `cookoff(w,side)` credits `side:1-side` (w1_vsim.js:63); `good:1-v.side` in messages (w1_vsim.js:61; w3_msl.js:41).
- `runOver` skips friends by `f.side!==u.side` (w1_vsim.js:38): fine for N factions with a relation table.
- Horse fear of elephants uses `this.eles=[0,1].map(...)` (big.js): list per faction or one list with relation test.
- `mslTouch` ignores friendly vehicles nearer than 60 m (w3_msl.js:19): keep, via relation.
- Bridge from old to new: blast and round shot already hit both sides in the web game (`around3` ignores side), but `boom` gives friends x.85 (w1_sim.js:288): drop it.

## 20. Sources
- S1 G1/G7 tables: https://docs.rs/crate/ballistics-engine/0.18.3/source/src/drag.rs
- S2 arrow drag: https://link.springer.com/doi/10.1007/s12283-012-0102-y
- S3 Williams test energies, secondhand: https://myarmoury.com/talk/viewtopic.php?p=244549 and https://acoup.blog/2019/06/21/collections-punching-through-some-armor-myths/
- S4 small-calibre data from search summaries: https://en.wikipedia.org/wiki/7.62x51mm ; https://www.nammo.com/products/ammunition/small-caliber-ammunition/7-62mm-series/7-62-mm-x-51-armor-piercing-8-m993/
- S5 Graz tests: https://dupuyinstitute.org/2023/05/06/test-firing-early-modern-small-arms/ and https://firearmshistory.blogspot.com/2016/01/effectiveness-of-old-firearms-i.html
- S6 88 mm: https://en.wikipedia.org/wiki/8.8_cm_KwK_36
- S7 M829: https://en.wikipedia.com/wiki/M829 (sources there disagree on rod size)
- S8 Manucy: https://gutenberg.org/files/20483/20483-h/20483-h.htm
- S9 shot through men: early 19th-century text seen in a search result, page not identified
- S10 ORO-T-160: https://archive.org/stream/DTIC_AD0000346/DTIC_AD0000346_djvu.txt (first half read)
- S11 stab tests, secondhand: https://dspace.lib.cranfield.ac.uk/bitstream/1826/8735/1/Stab%20paper%20Full%20text.pdf
- S12 lance: https://www.medievalists.net/2025/04/medieval-lance-strike/
- S13 pedestrian risk: https://nhtsa.gov/book/countermeasures-that-work/pedestrian-safety/understanding-problem
- S14 elephants: https://www.nature.com/news/2007/070625/full/news070625-6.html
- S15 musket trials: https://kabinettskriege.blogspot.com/2016/02/how-accurate-were-regular-soldiers-in.html ; https://www.all4shooters.com/it/tiro/armi-storiche-repliche/infantry-muskets-precisione-moschetti/
- S16 linen armour: https://press.jhu.edu/books/title/10637/reconstructing-ancient-linen-body-armor (test plates disputed on forums)
- Bow energy cross-check: https://en.wikipedia.org/wiki/English_longbow and forum figures of 112-114 J for 144-150 lb bows; the table uses 101 J.

## 21. Not verified, unknown, not read
- Not verified: sphere drag table, all wound E50 values, blunt transfer, blast curve and injury limits, fragment counts, heat doses, refusal chances, ground ricochet angles, S for bronze and iron, jet and rod equivalents of soft materials.
- Not found: sphere Cd source table, original Williams tables, published fragment perforation constants, field-manual cover thickness table (HTTP 403).
- Obliquity for arrows (n 1.3) gives +21 % at 30 deg and +57 % at 45 deg; one secondhand source says about one third more at 45 deg. Lower n to .85 if arrows look too weak on curved plate.
- Not looked up per unit: `pbul` ranges, the real number of distinct kinds, some missile speeds (all are in `MSL[k].v`, w3_arms.js:49-57).
- Source not read: w1_air.js, w3_heli.js (aircraft damage), limber.js, naval files (`nv_*`). Naval gunnery needs its own armour schemes but can use the same law.
- No battle was run. All balance statements are analytic.
