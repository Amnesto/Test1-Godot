# Spec: subsystem "land" (terrain, maps, buildings, destruction)

Source: `D:\Claude\Test1-main\game\js\` (web game 千年战阵, three.js 0.182). Target: Godot 4.8 + C#, headless simulation library.
References are `file:line`. All lengths metres, time seconds, angles radians, unless stated.
Status of this document: everything marked "source" was read in the code. Nothing was executed (no Node/compiler on the
machine, no server allowed), so the export procedure in section 9 is **untested**. Sizes marked "est." are estimates.

Contents: 1 overview, 2 coordinates and height, 3 map description format, 4 generator, 5 ground codes and gameplay effects,
6 objects, 7 collision / visibility / navigation, 8 building strength and collapse, 9 browser export, 10 binary format,
11 rendering data, 12 what to hand-write, 13 universal physics mapping, 14 free-for-all, 15 pitfalls, 16 unknowns.

---------------------------------------------------------------------------------------------------

## 1. Overview

A battlefield is NOT stored as data. It is generated on load from a hand-written description (0.3-3 KB of JS object
literal per map) by a deterministic generator: `new Land(desc(id))` or, for maps with `ww:1`, `new WLand(desc(id))`
(`view.js:56`, exact call the game uses: `new(desc(id).ww?WLand:Land)(desc(id))`).

| file | role | port action |
|---|---|---|
| maps0-4.js | 127 descriptions (`LMAP`), 22 styles (`STY`), crop index `CT` | bake results; also export descriptions as JSON |
| land.js | generator + height/LOS/collision queries (class `Land`) | bake the generator, hand-port the queries |
| w1_land.js | `WLand extends Land`: trenches, craters, wire, 0.5 m detail height | bake initial state, hand-port runtime (crater, cutw, dt, inTr) |
| tac.js | speed/cover tables, nav grid, A*, chokepoints, push-out | hand-port |
| core.js | thick walls and gates: column model, collision boxes | hand-port |
| ruinmat.js, ruin.js | wall materials, penetration, blast, fire, collapse (rules) | hand-port, generalise |
| w1_cov.js, w1_rooms.js | cover slots, windows, rooms | hand-port slots; rooms can be baked |
| house.js, w2_town.js, w3_town.js | procedural building meshes | bake meshes |
| w1_field.js | trench/crater/wire/pillbox visuals | hand-port (must be re-meshed at runtime) |
| shards.js, wreck.js | Voronoi fracture, support graph, debris (visual only) | hand-port later; not needed for rules |
| terra.js, pal.js | ground textures (GPU bake), water strips, rocks, palettes | palettes export as JSON; shader rewritten |
| flora.js, tree3.js, twig.js | tree placement grouping / procedural tree meshes | bake species meshes |
| plan.js, chart.js, mapw.js | 2D overview image, worker wrapper | bake one PNG per map |

Map count (source count of keys): maps0 59, maps1 29, maps2 12 (WWI), maps3 14 (WWII), maps4 13 (Cold War) = **127**.
39 have `ww:1`. ids are Chinese names (`卡迭石`, `牧野`, ...). `平壤#1894` is distinct from `平壤`.
**滑铁卢 (Waterloo) is not in LMAP**: it is a pre-baked world (`World.from`, sim.js:11) with no ground codes, no boxes,
no `D`; the sim detects this with `tac = !!world.gc` (sim.js:23) and uses reduced rules. See 9.6.

---------------------------------------------------------------------------------------------------

## 2. Coordinates and height field

- Right-handed, Y up, metres: same as Godot. x east, z south; **north is z<0**, south z>0 (maps0.js:1). No axis flip.
- Heading `dir`: forward vector = (sin dir, cos dir). dir=0 looks to +z (south), PI looks north.
- Building local frame: `c=cos a, s=sin a`; local (X,Z) → world `(x+cX+sZ, z-sX+cZ)`; world delta (dx,dz) → local
  `(c dx - s dz, s dx + c dz)`. Front (door side) = +Z local. In Godot this equals `Basis(Vector3.Up, a)`.
- Playable area: codes exist for ±700; path grid nodes only |x|,|z| ≤ 646; formation slots limited to ±655 (tac.js:111);
  deployment ±585; cover slots ±596; trench detail ±600.

### 2.1 Axis (land.js:24)
`N=515` samples, shared by x and z and by all generated maps (identical array; ship once):
```
i0=57; inner=401 at 3 m: axis[57+i] = -600+3i            (i=0..400)
outer 57 per side: ±(600 + 4*((1.105^k - 1)/0.105)), k=1..57   → about ±11,848 m
```
Meta: `{n:515,i0:57,inner:401,step:3,half:600,mapHalf:700,farHalf:6000}`. `m.lo/hi` = min/max height (finish(), land.js:130).

### 2.2 Height query (sim.js:12-13) — must be reproduced exactly (visual mesh uses the same diagonal)
```
idx(v): if -600<=v<600 → i0+(v+600)/3 ; else clamp to ends (n-1.001) or binary search + linear fraction
u=idx(x) v=idx(z) i=(int)u j=(int)v f=u-i g=v-j
a=h[j*n+i] b=h[..+1] c=h[(j+1)*n+i] d=h[..+1]
f+g<1 ? a+(b-a)f+(c-a)g : d+(c-d)(1-f)+(b-d)(1-g)      // diagonal runs b–c
```
Three different "heights" exist; keep them as three functions:
| name | meaning | source |
|---|---|---|
| `World.y` (`h_`) | bare terrain | sim.js:13, land.js:68 |
| `Land.y` | terrain, bridge deck if code==7 and on deck, +0.95 m hump when crossing low wall/fence (code 9, centre line <.6 m: `+.95*(1-ss(.18,.6,d))`) | land.js:69 |
| `WLand.y` | `Land.y + dt` (trench/crater detail, bilinear, metres) | w1_land.js:66-67 |

`deck(x,z)` (land.js:67): inside bridge if |u|≤L+.6 and |v|≤w/2+.25; `t=clamp((u/L+1)/2)`, y=`mix(y0,y1,t)+arch*(1-(2t-1)²)`.
`lvl(x,z)` water surface y or none (land.js:73). `wet(x,z)` = impassable water: code 4, or code 7 but off-deck and
`sf.water<-.5` (land.js:74).

---------------------------------------------------------------------------------------------------

## 3. Map description format

`desc(id) = {...STY[LMAP[id].st], ...LMAP[id], n:id}` (maps1.js:40). `lid(w)` maps a scenario entry {n,y} to an id
(maps1.js:39). Coordinates are metres, polylines are flat arrays `[x0,z0,x1,z1,...]`.

### 3.1 Style keys (`STY`, maps0.js:6-29): eu ger aut eng snow med gre dry mes des step loe nch zhou sch jp mx and veld usa cri anc (22)
Each: `gp` palette key, `tr` tree species list, `bs` bush species, `hs` house style, `cr` crops `[[colourIndex,height m],...]`,
`fl` share of cropped fields, `gh` grass height, optional `stn` stones, `lone` lone trees, `rt` river tree, `fw` far woods.
Crop heights: rye 1.3, wheat .85, clover .18, pasture .22, plough 0, potato .25, barley .75, stubble .12, millet 1.1,
kaoliang(高粱) 1.75, maize 1.55, flax .6, fallow .14, bean .4, vine/maguey per map.

### 3.2 Description keys
| key | format | meaning |
|---|---|---|
| st, t, n | string | style, one-line Chinese description, id |
| nz | [amp, wavelength] default [7,260] | base relief |
| far | default 26 | far-hill amplitude (r>640) |
| h | list | `['h',x,z,a,b,H,rot,flat]` hill; `['s',x0,z0,x1,z1,H]` ramp; `['t',x0,z0,x1,z1,H,steps,a,b]` terraces; `['r',poly,halfW,H,flat,wob=14]` ridge or ravine (H<0) |
| rv | list `{p,w,d,dep,bank,wob,xb,bw,br,fd,t,td}` | river: width w (min 7), d=deep, dep shallow depth .42, bank drop (1.1 deep/.55), xb auto-bridge kind, bw bridge width 7, br `[x,z,w=7,kind='stone']`, fd ford `[x,z,w=40]`, t bank tree (0 none), td density .34 |
| lk | `[x,z,rx,rz,'ice'|'shallow'|–,rot]` | lakes |
| sea | `[nx,nz,dist,maxY]` | sea on the side where x·nx+z·nz>dist |
| wd | `[x,z,rx,rz,kind,rot]` | woods; kind none=mixed, species name, or grove/olive/orch/palm (open) |
| sb | `[x,z,rx,rz]` | bush patches |
| ms | `[x,z,rx,rz,'paddy'?]` | marsh ellipse, or paddy rectangle |
| bogk | 'mud'/'ice' | visual kind of bog |
| rd | polyline or `{p,w,k,t,wob}` | road; half width w 2.4 (pave 3.2); k dirt/pave/rail; t avenue tree |
| wl | `{k,p,H,w,s,f,road,wob}` | linear features, 3.3 |
| vl | `[x,z,r,n,style,landmark|'ruin',angle]` | village: n houses within r, along roads |
| ob | `[kind,x,z,angle,width,style]` | single landmark |
| ft | `[x,z,w,d,kind,name]` | axis-aligned garrison yard (院子) |
| town | `[x0,z0,x1,z1]` list | continuous street rows (style machi) |
| yb | `[x,z,hw,hd]` list | rubble city ground |
| rk | `[x,z,r,n,scale]` | rock clusters |
| nf | ellipses `[x,z,rx,rz]` | no crops |
| dens und bd vt vtr orch lone stn rock gh fl fw ft_ | numbers | tree spacing 6.6, undergrowth .35, bush density .42, ... |
| pn, ps | `[x,z,r=85,name,flag]` | north / south objective |
| oz, zw, cx, dz, hsz | two-side deployment | see 14 |
| WW only: ww w2 c6 c8 | flags | ww=uses WLand |
| tn | `{p,to:-1 N/+1 S,k:'c'?,d:1,wr:[offset,width,gaps],wob,n}` | trench; k 'c' = communication trench |
| wr | `{p,w=5,g=1}` | free wire belt |
| cz | `[x,z,rx,rz,density,count?,maxR=4.2]` | crater field |
| sg | `[x,z,a,len=6,'bag'|'rock'|'hog']` | sandbags / stone wall / steel hedgehogs |
| pb | `[x,z,a,name,w=7.4,d=5.4]` | pillbox 碉堡 |
| so ws_ wd_ wetc keep kc | misc | soil colour; survival shares of shelled trees; wet craters; keep roads |
| mill ny hy nm wd2 kc, and `rail` as a map key | | present in a few maps, but no code in js/ reads `D.<key>` (grep): dead data, ignore. `D.stilt` is read (houses on bog) but no map sets it |

### 3.3 Linear features `wl.k`
| k | what | height | blocks | ground code |
|---|---|---|---|---|
| c | city wall, material `s`: stone brick mud earth rammed wood plaster inca bw61 bw | H 7, w(thickness) 5 | men, sight, shot | none; becomes 'cwall' houses |
| p | palisade 木栅 | H 2.6 visual, box 2.3 | men/horses only | 15 |
| r | rampart 1.7 m, half width 2.4, ditch 1.1 m on side `f`·sd | terrain | no | 15 |
| d | ditch -1.1, half width 2.2 | terrain | no | 9 |
| w | low stone wall 1.22-1.32 m | mesh + .95 hump | no | 9 |
| f | wooden fence 1.3 m (US worm fence) | mesh + hump | no | 9 |
| h | hedge, bush every 2.35 m | plants | no | 9 |
| t | embankment 2 m, half width 3.2, carries road unless road:0 | terrain | no | 6 or none |
| y | bank 1.4 m, no road | terrain | no | 0 |

---------------------------------------------------------------------------------------------------

## 4. Generator (land.js; order is significant)

**Recommendation: bake, do not port the generator.** One shared RNG stream `R` is consumed by village() and plants();
accept/reject tests compare floats produced by `Math.sin/cos/hypot/exp`, so any last-bit difference between V8 and .NET
shifts every later house and tree. The algorithms are listed so that new maps can be authored later in C# (own seeds).

### 4.1 Noise and RNG (land.js:8-13)
```
hs(x,y,s): h=imul(x,374761393)+imul(y,668265263)+imul(s,144269)|0; h=imul(h^h>>>13,1274126177);
           h=imul(h^h>>>16,2246822519); ((h^h>>>15)&0xffffff)/2^24            // ints, 32-bit wrap
noise(x,y,s)  value noise, smoothstep weights
fbm(x,y,o=4,s) a=.5 halved, x→2.03x+11.7, y→2.03y+5.3, seed s+17k, normalised to 0..1
rng(seed)     mulberry32 (0x6D2B79F5)
sd = FNV1a(name) % 9973 ; R = rng(sd*7+1)     // WW extra streams: sd*13+5 dig, sd*3+9 holes, sd+77 / sd+177 plants
```
Per-house RNG (materials and mesh): `rnd((h.x*131+h.z*977|0)+W.sd)` (ruinmat.js:19, house.js:273) — same generator, must
give the same draw order for mesh and rule material. Export the resolved material instead (9.3).

### 4.2 `Line` (land.js:14-18)
Catmull-Rom resample about every 13 m, sideways wobble ±wob from noise(/70), 50 m bucket hash. Fields `L[[x,z]..]`,
`s[]` cumulative length, `len`. `at(x,z)→{d distance, s, sd ±1 side, i segment, t}`; `pt(s)→[x,z,dirX,dirZ]`;
the "left/right" normal used everywhere is (-dirZ, dirX). `wob<0` = no smoothing. After baking only `L` is needed.

### 4.3 Steps
1. `lines()` l.39: ridges, roads, rivers (ends beyond 600 are prolonged 1500 m), wl; bridges/fords. Auto bridge at each
   road×river crossing when the river is deep or has `xb`; axis = 60 % river normal + 40 % road direction.
2. `heights()` l.47: river level per vertex = min bank sample − bank, forced monotone downstream, 4 smoothing passes;
   lake y = min rim −.35; sea y = min −1.2 (≤maxY); fort pad y = mean of 9 samples (+1 tell/castle); bridge
   `L=hw*1.12+5.5`, deck ends clamped to [t,t+2.4], t=level+(.75 pont/1.9 stone/1.45 wood), arch min(1.5,.06L)/0/.25.
   Then `h[j*n+i]=carve(axis[i],axis[j])`, i.e. 265,225 evaluations: the slow part.
3. `carve()` l.57: base → fort pads (blend 1.5-46 m) → wl banks/ditches (8 m tapered ends) → rivers (width modulated ±24 %,
   bed 1.7 m deep, ford depth dep .42) → lakes (max 2 m, shallow .35) → sea shelf .055 m/m to 9 m → bridge ramps.
   `base()` l.34: fbm relief + .9 m at 38 m + .16 m at 9 m; beyond 640 m far hills fbm(/1500).
4. `codes()` l.75: 350² grid. Precedence low→high: open → bush (b>.62) → grove → wood → rock (slope based) →
   bog/paddy (slope<.2) → road → walls/works → river → lake → sea → bridge → fort yard (+10 m).
5. `village()` l.89: houses along roads (offset road.w+depth/2+2.5..7.5, front to road), town rows, landmarks, city walls
   cut into ~14 m `cwall` pieces. Clears wood/bush codes within 6 m of a house.
6. `plants()` l.100: trees T, bushes B, rocks K, far trees F.
7. `finish()` l.122: crop heights (cm), collision boxes, palisade boxes, trunk list.

WLand additions (w1_land.js): `dig()` traverses (fire bay 8-11.4 m, traverse 3.4-4.4 m offset 3.3 m), zigzag comm trench
(±1.7 m each 5.5-8.5 m), junction snapping 9 m; `village()` drops houses near trenches; `churn()` shell-torn mask;
`plants()` turns trees in churned ground into stumps ('bare', `sh:1`); `finish()` stamps craters, carves trenches, wire.

---------------------------------------------------------------------------------------------------

## 5. Ground codes and gameplay effects

Grid `gc` u8, 350×350, 4 m cells, row-major `j*350+i`, centre `x=-698+4i, z=-698+4j`; index `(int)floor((x+700)/4)`
(source uses `>>2` on x+700). Outside the grid `at()` returns 0.

Movement classes in `TV` (tac.js:7): 0 步兵 line infantry, 1 散兵 skirmisher, 2 骑兵, 3 火炮, 4 战象, 5 战车(chariot). 0 = impassable.
`COV` (tac.js:9) multiplies the chance of being hit.

| code | name | TV inf | skirm | cav | art | elephant | chariot | COV | generated from |
|---|---|---|---|---|---|---|---|---|---|
| 0 | 空地 open | 1 | 1 | 1 | 1 | 1 | 1 | 1 | default |
| 1 | 树林 wood | .74 | .92 | .5 | .42 | .72 | .3 | .58 | wd |
| 2 | 灌木 bush | .9 | 1 | .84 | .7 | 1 | .6 | .86 | sb |
| 3 | 浅水 shallow | .5 | .55 | .55 | .35 | .75 | .35 | 1 | rivers, fords, sea edge |
| 4 | 深水 deep | 0 | 0 | 0 | 0 | 0 | 0 | 1 | deep rivers, lakes, sea |
| 5 | 沼泽 bog | .5 | .6 | .34 | .2 | .4 | .18 | 1 | ms |
| 6 | 道路 road | 1.06 | 1.06 | 1.05 | 1.3 | 1 | 1.15 | 1 | rd, wl t |
| 7 | 桥 bridge | 1 | 1 | 1 | 1 | 1 | 1 | 1 | bd |
| 8 | 房屋 house | 0 | 0 | 0 | 0 | 0 | 0 | 1 | **never written by the generator** |
| 9 | 矮墙 low wall | .5 | .7 | .45 | .25 | .85 | .15 | .68 | wl w f h d (2.9 m) |
| 10 | 乱石坡 rocks | .66 | .85 | .42 | .25 | .5 | .2 | .72 | slope > .55-.8 |
| 11 | 院落 yard | 1 | 1 | 1 | 1 | 1 | 1 | .9 | ft +10 m |
| 12 | 冰面 ice | .8 | .85 | .65 | .6 | .5 | .5 | 1 | lk ice |
| 13 | 水田 paddy | .68 | .75 | .5 | .3 | .7 | .25 | .95 | ms paddy |
| 14 | 疏林 grove | .95 | 1 | .8 | .5 | .95 | .5 | .8 | wd grove/orch/... |
| 15 | 工事 works | .3 | .4 | .15 | .12 | .5 | .1 | .5 | wl p r |

Wheeled/tracked vehicle speeds in WW maps come from w1_nav.js/w1_veh.js (other subsystem).

Other effects:
| effect | rule | source |
|---|---|---|
| melee | attacker standing in 3/5/13: ×.72 (×.9 if defender on same code); attacker in wood: cavalry or pike ×.6, spear ×.85; chariot off 0/6 ×.7; defender behind 9 (attacker not) ×.82; behind 15 ×.72; attacker on ice ×.9 | tac.js:132 |
| charge momentum | wood at either side: cav ×.42, inf ×.8; bush/grove cav ×.8, inf ×.95; from 3/5/13 ×.5; target or 2 m in front of it on 15: cav ×.28, inf ×.62; on 9: cav ×.5, inf ×.8 | tac.js:134 |
| unit speed | 5 samples across the front (−.85,−.42,0,.42,.85 of half width): speed factor = 5/Σ(1/max(.1,TV)); dominant code `gc` = wood if ≥3 of 5, else most frequent non-open | tac.js:77 |
| hiding | wood: ≥4 of 5 samples wood → visible only within 70 m; crop: foot, non-artillery, crop >1.38 m or wood at −.8, 0 and .8 of the front → 85 m; ×1.7 when speed >.4; not within 7 s of firing, engaged, broken or charging. Cavalry hides in wood only | tac.js:79 |
| slope | path cost ×(1+3·max(0,slope−.12)) | tac.js:35 |
| crop | `crop` u8 = height in cm, only on codes 0,2,14; zero in churned/detail cells on ww maps | land.js:122, w1_land.js:36 |

---------------------------------------------------------------------------------------------------

## 6. Objects (fields as they exist after construction of `W`)

| array | element | notes |
|---|---|---|
| `W.hs` | `{st,k,x,z,a,w,d,h,r,pr,v,rnd,sm,ru,rw,wk,i,n}` | st style; k landmark or undefined; w along X, d along Z, h eaves height; r half diagonal; pr roof pitch; v 0..1 variant; ru=ruined; rw=row id (merged boxes); wk wall material and i/n index for cwall/gate |
| | after `construct()`: `by` base y, `gd` max ground rise inside, `ops` openings, `rec` mesh range | house.js:273 |
| | runtime (must be absent at export): `dm hits fire gone mt_ co_ hu pn pn0 own B ins` | |
| `ops` | `['d'|'w', side 0..3, u along wall, y, w, h]` | side 0=+Z,1=+X,2=−Z,3=−X (house.js:271) |
| `W.fts` | `{x0,x1,z0,z1,x,z,w,d,k,name,y}` | axis aligned; gates in the middle of N and S walls, half width 1.9 m |
| `W.roads` | Line + `{w half width,k,t}` | |
| `W.rv` | Line + `{lv[] level per vertex,hw,deep,x:[crossings],r source}` | circular refs through `x[].r` |
| `W.lk` | `{e:[x,z,rx,rz,kind,rot],y,ice,dry,s}` | |
| `W.sea` | `{nx,nz,d,y}` or undefined | |
| `W.bd` | `{s,x,z,nx,nz,w,k:'stone'|'wood'|'pont',L half length,lv,y0,y1,arch,r}` | (nx,nz) = travel direction |
| `W.fd` | `{x,z,nx,nz,w,k:'ford',r}` | |
| `W.wl` | Line + `{k,H,w,o_ source}` | |
| `W.T`,`W.F` | `[species,x,z,scale,yaw]` (+`.sh=1` stump) | height = SC[species]·scale; F is visual only (720-4000 m) |
| `W.B` | `[species,x,z,scale,yaw]` | bushes and hedges |
| `W.K` | `[variant 0-3,x,z,radius,yaw]` | rocks: no collision in source, only cover slots |
| `W.tk` | Float32 `(x,z,r)`×n | trunk circles r=clamp(.019·H,.14,.42); not bamboo; |x|,|z|<650 |
| `W.bx` | boxes, 7.1 | |
| ww: `W.tr` | Line + `{k:'f'|'c',to,hw 1.05/.72,base Line,dug depth factor,name,id}` | |
| `W.jn` | `{a,sa,b,sb}` | trench graph edges (ids + arc positions) |
| `W.caus` | `{x,z,dx,dz,l}` | earth dam where a road crosses a trench |
| `W.wsg` | `{x0,z0,x1,z1,w,cut 0..1,x,z}` | 4 m wire pieces |
| `W.sg` | `{x,z,a,l,k,y}` | |
| `W.pb` | `{x,z,a,w,d,h:2.3,n,y}` | runtime hp 100, gone |
| `W.cr` | `{x,z,r,d=.36r+.12,wet}` | d depth |
| ww grids | `det` i16 2400² cm at .5 m, origin −600; `dm` u8 350² mask; `wg` u8 600² 2 m (3=wire); `tg` i32 300² 4 m trench id; `sf.ch` f32 350² churn | |

Tree heights SC (land.js:100): oak 15 oak2 19 ash 17 aspen 18 pine 20 fir 22 cypress 14 olive 6 poplar 22 willow 12 palm 15
bamboo 10 thorn 6 fruit 6 bare 14 larch 18 sugi 24 mulb 8.

House styles HS (land.js:27) and landmark footprints LM (land.js:148, w×d×h):
```
church 9×22×7  chapel 7×12×5  windmill 7×7×9  barn 19×11×5.4  tower 8×8×16  castle 22×18×11  manor 22×11×7.4
granary 28×13×10  temple 14×26×7  shrine 8×9×3.4  cntemple 18×12×5  pagoda 8×8×20  gate 18×12×8  teocalli 22×22×8
ziggurat 26×26×11  station 26×9×4.6  palace 30×16×8  wagon 2.2×5×1.4  tomb 9×9×3  rock 14×9×8  storehouse 24×9×4
hall 30×9×3.2  ship 4.6×20×3  tentb 8×6×2.4  flat 30×13×15.5  shell 28×13×13.5  plant 46×20×8.5  frame 44×20×9
depot 44×28×21  reich 84×40×20  abbey 78×42×11  silo 52×14×27  pile 6×4×1.15  slab 44×12×17  chkp 3.4×6.4×2.6
tower8 4.2×4.2×9.5  tower6 3.6×3.6×7.5  hut6 14×6.4×2.6  termite 3×3×2.5  hog 1.6×1.6×1.25  h1 13×8×3.4  h2 14×9×6.4
```
Gates in a city wall take the wall's material, height H+.9 (mud +1.2) and depth max(10, thickness+5) unless Japanese (l.95).

---------------------------------------------------------------------------------------------------

## 7. Collision, visibility, navigation

### 7.1 Boxes
`{x,z,c,s,w,d,h,r,y,bar?,thin?,lo?,hs:[houses]?,pb?}`: oriented box, **w and d are half sizes**, y = terrain at centre,
top = y+h, r = bounding radius.
| source | box |
|---|---|
| house | h = eaves + (pitched? .25·full depth : 0) (land.js:132); houses with same `rw` merged into one |
| ruined house on ww map | h = 1.5 (w1_land.js:74) |
| cwall | full block, `bar`; every 4th piece (i%4==2, not plaster/poly/inca) adds a bastion x±2.7, 3.4 m deep, h+1.4 (core.js:12) |
| gate | two piers `bar` + top block with `lo` = opening height; opening 6.4×5.6 m (Japanese 9.8×4.1) (core.js:5,18) |
| palisade | ~8 m pieces, half thickness .16, h 2.3, `bar`,`thin` (blocks movement, not sight; shot damages it) |
| pillbox | y = terrain −.25, h 2.3 (ww) |

Broad phase: `bin()` 16 m cells; each box is listed in every cell touching its square of half size r+2.5. Rebuild the hash
when `W.bx` changes. C#: `int[] cellStart` + `int[] items` CSR arrays over 88×88 cells, origin −704.

### 7.2 Push-out (`keep`, tac.js:106)
Order: deep water (slide on one axis, else stay) → boxes (skip `lo`; move out along the shallower local axis with body radius)
→ tree trunks (circle, body radius ×.75), only on codes 0,1,2,14. Body radius: infantry .42, horse .8, elephant/chariot 1.9.
Return 0 free, 1 water, 2 box. Forts use `fence()` (tac.js:128): rectangle walls passable only at |x−cx|<1.9 on N or S wall.
Tree trunk grid: linked list head `th[350²]`, next `tn[]` in 4 m cells; rebuild from `tk` (land.js:129).

### 7.3 Line of sight
`Land.los(x0,z0,e0,x1,z1,e1)` (land.js:140), e = eye height above `Land.y`:
```
n = clamp((int)(d/8),2,60) samples; blocked if terrain > ray;
code 1 and ray < ground+10: woodDist += step, blocked when > 44 m
code 14 and ray < ground+5: groveDist += step, blocked when > 130 m
boxes in the 16 m cell of each sample: skip thin; skip if ray above top; skip if ray under `lo`;
   blocked if segment hits OBB (slab) and both endpoints are farther than r+1 from box centre
```
`WLand.los` (w1_land.js:73): terrain **without** trench detail; wood height 9, step weighted ×(1−.9·churn), limit 38 m; box
ignored if an endpoint is inside it (.9 m margin); gate opening `lo` not tested.
Small obstacles between samples (8 m) can be missed for terrain; boxes use the exact slab test.

### 7.4 Navigation (tac.js:16-62)
176² grid of 8 m, origin −704; one float cost map per movement class (6), lazily built.
```
cost = mean(1/TV over 2×2 code cells) × (1+3 max(0,slope−.12)); any impassable sub-cell → INF unless road/bridge (then 1.1)
boxes: `bar` within 3.2 m → INF; other boxes: art/ele/chariot INF within 3 m, others +2.5 within 1.5 m; forts +3 m → INF
passages re-open cells along their centre line (×1.2; breach ×1.8 or 3.2 for guns)
cells next to INF ×1.35
```
Passages `pas {x,z,nx,nz,L half length,w usable width,k}`: 桥 every bridge (L+5), 渡口 fords of deep rivers (w−6), 门 gaps
between ends of two city walls or palisades 5-70 m apart (gate house: opening −.7), 缺口 breaches from collapsed wall columns
(min 3.6 m). A* 8-neighbour, heuristic ×.93, then string pulling (5 % tolerance), then route points snapped to passages.
After destruction `reprep(W)` rebuilds everything and keeps passage object identity (tac.js:33).
ww maps use `Nav` (w1_nav.js) instead: 300² grid of 4 m, origin −600, five classes: 0 man, 1 large tank, 2 small tank, 3 armoured car, 4 pushed gun.
`cost = 1/VT · (1+max(0,slope−.12)·(k?5:3) + (slope>.55&&k?8:0)) · (1+churn·(car off road 2.4 | gun 1.2 | tank .45 | man .25))` plus extras
(w1_nav.js:11-16): wire (share of 4 probes wired) man +9, big tank +.4, small +1.2, car +40, gun +30; trench cell (|det|>1.3 and in a trench) man +.8,
big tank +2.2, small tank +7, car INF, gun +14; shallower cut >.7 m tank +.6/+1, others +3; inside a box INF (margin .4: man +.6, others +3); ruined
house man +1.2, big tank +6, others INF. |x| or |z|>592 INF. Runtime changes re-evaluate only a disc (`touch`), which is the better model for the port.
```
VT by code (man, big tank, small tank, car, gun):
0:1,1,1,.55,1  1:.74,0,0,0,.4 (tanks,car,gun .45 when churn>.5)  2:.9,.85,.8,.35,.7  3:.5,.55,.5,.2,.35  4:0  5:.5,.38,.36,.12,.2
6:1.06,1.05,1.05,1.9,1.3  7:1,.8,1,1,1  9:.5,.8,.7,.15,.25  10:.66,.62,.55,.15,.25  11:1  12:.8,.7,.8,.5,.6  13:.68,.4,.4,.2,.3
14:.95,.45,.4,.3,.6  15:.3,.5,.4,.1,.12
```

### 7.5 Cover slots (w1_cov.js) — ww maps in the source; recommended for all maps in the port
Slot: `{x,z,nx,nz,kind,owner,ref,up storey,dead}` in an 8 m hash (152², origin −608).
st idle pose, fs firing pose (0 stand 1 crouch 2 prone); q share of hits stopped while firing, qd while hiding; arc = cos of
half-width of the protected front (−1 all round); w preference; f can fire.
| kind | st | fs | q | qd | arc | w | f | where |
|---|---|---|---|---|---|---|---|---|
| step 战壕 | 1 | 0 | .86 | .985 | −1 | 1.0 | 1 | fire step, every 1.7 m, both sides |
| comm 交通壕 | 1 | 0 | .97 | .985 | −1 | .42 | 0 | every 3.4 m |
| hole 弹坑 | 2 | 2 | .60 | .93 | −.1 | .66 | 1 | crater r≥1.25: 3/5/7 slots at .66r |
| bag 沙袋墙 | 1 | 1 | .66 | .95 | .25 | .86 | 1 | both sides, 1.5 m apart, .72 m off |
| wall 石墙 | 1 | 1 | .62 | .95 | .3 | .82 | 1 | wl w every 2 m |
| hedge 树篱 | 1 | 1 | .16 | .24 | .2 | .36 | 1 | wl h |
| hog 钢拒马 | 2 | 2 | .34 | .55 | .1 | .52 | 1 | |
| bank 路堤 | 2 | 2 | .62 | .95 | .2 | .74 | 1 | wl r y t |
| corner 屋角 | 1 | 0 | .60 | .97 | .42 | .72 | 1 | 8 per house |
| back 屋后 | 1 | 0 | .97 | .97 | .5 | .34 | 0 | along walls every 2 m |
| win 房子 | 1 | 0 | .74 | .97 | −1 | .94 | 1 | window from rooms(h) |
| post 房子 | 1 | 0 | .9 | .97 | −1 | .4 | 0 | behind doors, stairs |
| ruin 废墟 | 1 | 1 | .60 | .93 | −1 | .84 | 1 | wall gaps, algorithm below |
| rub 瓦砾 | 2 | 2 | .52 | .86 | −1 | .68 | 1 | razed house, `pile` |
| wreck 残骸 | 1 | 0 | .60 | .96 | .3 | .76 | 1 | dead vehicles |
| tree 树干 | 1 | 0 | .44 | .80 | .5 | .46 | 1 | trunks r≥.2, slot moves to lee side |
| rock 石头 | 1 | 1 | .58 | .92 | .4 | .62 | 1 | K radius>.72, lee side |
| pill 碉堡 | 0 | 0 | .95 | .995 | −1 | 1.1 | 1 | 8 loopholes |

Ruin gap algorithm shared by mesh (house.js:97) and slots (w1_cov.js:39): `n=max(2,round((L-.6)/2)); u_i=((i+.5)/n-.5)*(L-.6)`.
Note JS `Math.round` (half up), not banker's rounding.

---------------------------------------------------------------------------------------------------

## 8. Building strength and collapse (rules; ruinmat.js, ruin.js, core.js)

### 8.1 Materials `WMAT`
a strength Pa, b s²/m², t thickness m, bl blast radius m/kg^⅓, sp extra hole radius per metre, cr crack factor, fi ignition
chance, bs burn per s, wd wooden (burns down), solid = eroded only.
| key | a | b | t | bl | sp | cr | fi | bs | wd/solid |
|---|---|---|---|---|---|---|---|---|---|
| brick | 3.1e7 | 1.5e-5 | .36 | 1.45 | .62 | 1 | .07 | .006 | |
| stone | 4.4e7 | 1.5e-5 | .55 | 1.15 | .52 | .85 | .06 | .006 | |
| ashlar | 5.4e7 | 1.5e-5 | .95 | .95 | .42 | .7 | .03 | .005 | |
| frame | 2.0e7 | 1.5e-5 | .20 | 1.75 | .95 | 1.05 | .14 | .010 | wd |
| clay | 1.05e7 | 3.5e-5 | .42 | 1.6 | .62 | 1.05 | .08 | .007 | |
| wood | 1.15e7 | 2e-5 | .06 | 2.1 | 3.6 | 1.1 | .20 | .013 | wd |
| log | 1.15e7 | 2e-5 | .26 | 1.6 | .85 | .8 | .16 | .009 | wd |
| reed | 1e6 | 2e-5 | .12 | 2.4 | 2.2 | 1.2 | .34 | .020 | wd |
| cloth | 3e5 | 2e-5 | .02 | 3.2 | 12 | 1.6 | .22 | .030 | wd |
| earth | 5e6 | 1e-4 | 1.2 | 1.1 | .35 | .6 | 0 | 0 | solid |

`wallOf(W,h)` (ruinmat.js:19) picks material: cwall/gate by `wk`; landmark by table `LMM` (l.18) with overrides (e.g. castle
ashlar t1.8 cr.4, reich ashlar t1.2 cr.45 fi0, slab ashlar t.22 cr1.1, termite earth a2.4e7); ordinary houses per style with
random choice from the per-house RNG. **Export the result per house** (call `wallOf` on a fresh world).
Thatched roofs raise fi to .22-.38. Indestructible (`HARD`, ruin.js:14): rock tomb ziggurat teocalli wreck pile.

### 8.2 Projectile penetration (Poncelet)
```
depth(m,D,v,M) = m/(2·A·a·b) · ln(1+b·v²),  A=πD²/4                         ruin.js:15
v(dist) = v0·exp(-dist/Λ)·vf,  Λ=2m/(1.225·A·Cd), Cd=.38 long / .8 round     ruin.js:17
```
Projectile table `PH` = [kg, calibre m, v0, HE-equivalent kg, long] (ruin.js:7-13); later eras add `KIND[k].ph` (w1_sim.js:7),
vehicle guns (w1_vsim.js:13), bombs `[kg, .05+.03·kg^.33, 95|70, .3kg, 1]` (w1_air.js:20).

### 8.3 Ordinary building (`frame_`, ruin.js:20)
Four walls cut into panels about 2.2 m wide (`n=max(1,round(L/2.2))`), each health k=1; roof=1; up to 60 holes `[X,y,Z,r]`.
Hit on a wall (`smack`, l.31-42):
```
d = depth; t = M.t·(.3+.7k)  (roof area: .12 m wood);  thru = d>t
rk = D/2 + (thru ? sp·min(t,1) : min(d,1)·sp·.8)             hole radius
loss = min(.9, π rk²/(2.2·2.6)·3.8·cr·(thru?1:.55+.45 d/t))  → wear(panel)
passes freely through a fallen panel (k<=0) or inside .6·r of an old hole
solid shot through: f=sqrt(1−t/d): vf*=f, vx,vz*=.35+.65f, vy*=f; stops if vf<.18
shell: not through → explodes outside; through → explodes 1.2-2.8 m inside (blast ×1.35 radius)
```
`wear` (l.55): panel falls when k≤.34 → k=0; neighbours −.10·cr; roof −.7/n. Whole house razed when failed share >.45 (>.36 if
roof gone) or ≥2 complete sides failed. `lid`: roof falls in when roof ≤0.
`blast` (l.49), W=filler kg (HE equivalent), c=∛W: `R=bl·c·(inside?1.35:1)`; reached if distance ≤1.15R; each panel loses
`min(1,(R/d)²·.62)`; roof loses `min(.6,(R/dy)²·.5·20/(20+.4·w·d))`; ignition chance `fi·(he?.7:1)·(inside?1.5:.7)·(mud?.3:1)`.
Palisade: ball +.16+calibre, shell +.5+filler; blast +.6W+.25 within 1.5c; falls at 1.

### 8.4 Thick walls and gates (`erode`, ruin.js:59; core.js)
`cored`: cwall thicker than 2 m, or non-Japanese gate. Columns ~2.2 m wide × 2 halves (front/back), K=remaining height share.
```
V(ball)=π rk²·min(d,t)·.9 ; V(blast)=2.1R³·max(0,1−o/R)·(.5+.5·(inside?1:.4)) ; V*=2.4−1.4·clamp(y/h)   (low hits undercut)
spread .5/.25/.25 over 3 columns, facing half first; column volume=(b−a)·d/2·h·(span?.35:1)
limits: K ≤ otherHalf+.6 ; K ≤ neighbour+.75
gate: if a pier next to the arch <.6, or arch column lower than opening+1 → the whole arch falls
raze when weighted mean <.3 (wall) / <.45 (gate); column ≤1.5 m (`LOW`) is walkable → breach
```
On profile change: boxes rebuilt by `core.boxes(W,h,K)`, balls inside reset, nav rebuilt if walkability changed.

### 8.5 Raze, fire, forts
- `raze` (l.70): box removed (row houses are re-merged around the hole), codes 8→10 (no effect, since 8 is never generated:
  in the port write code 10 inside the footprint), nav rebuilt.
- `burn` every 1 s (l.76): fire += bs·(.8-1.2); >.55 may ignite a house within 5 m (chance .048·fi per s, fi>.1); >1: wooden
  → raze, masonry → roof gone and panels 3 %/s −.4; ends at 1.9.
- Forts 院子 (l.80-89): perimeter panels ~3 m, one `core`; material/thickness `FT` (l.25): farm brick .42, usfarm stone .7,
  manor/villa/church/churchyard/cemetery stone .45, granary brick .42, castle/tell stone .8, temple stone .6, temenos .55,
  station brick .4, cntemple brick .45, shrinefort wood .12, honjin cloth .02, camp earth 1.3, rammed earth 1.1, mudfort
  earth .8, wagons wood .1, pali wood .24, redoubt earth 2.6, sandbag earth .6, teofort stone .8, incafort stone 1.2.
  `ruin=clamp(.55·failShare·1.25+.6·(1−core))`; messages at .35 and .75.
- Fort interiors (houses inside the yard) have **no collision boxes**; they are only mesh from house.js `FORT[k]`.
- Pillbox: hp 100; hit −46 (>30 kg), −17 (>14), −8 (>8), −5 otherwise; at 0 gone, 70 % of occupants die (w1_sim.js:309).
- Craters at runtime: r=.60·kg^.34 (×.75 mortar) when burst kg>3 and near ground (w1_sim.js:292); wire cut within 1.15r.
- `mend()` (l.29) / `heal()` (w1_land.js:64) restore the world: the browser shares one world between matches. In C# keep
  the baked data immutable and give each match its own copy-on-write state.

---------------------------------------------------------------------------------------------------

## 9. Browser export

### 9.1 Requirements
- The game folder must be served over http (ES modules, import map). three.js 0.182.0 comes from cdn.jsdelivr.net (index.html:103),
  so the browser needs internet, or a local copy referenced by the import map.
- `Land` alone runs without DOM and without three (mapw.js proves it, in a Worker, but always with `Land`, not `WLand`).
  `house.js` imports three and gfx.js → run on a page, not in a worker (workers have no import map).
- Use an empty page (not index.html: main.js would start the game). `dev.html` starts a match; do not use it.
- Module identity: import through the same URLs the game uses (`/js/...` when `game/` is the web root), otherwise `LMAP` is
  duplicated and incomplete. `maps1.js` must be imported: it pulls in maps2-4 and extends `LMAP`.
- Saving: `_boot.js:8` shows a dev server with `PUT /__save/<name>` was used; that server is not in the repository. Options:
  (a) small C# `HttpListener` tool in the new repo: serves `game/` read-only, accepts PUT into a bake folder (recommended);
  (b) `showDirectoryPicker()` in Chrome/Edge on localhost (needs one click); (c) one `<a download>` per file.
- File names: do not use ids as names (`平壤#1894` breaks URLs). Use `m000.lnd ...` plus `maps.json`.

### 9.2 Page
```html
<!doctype html><meta charset=utf-8>
<script type=importmap>{"imports":{"three":"https://cdn.jsdelivr.net/npm/three@0.182.0/build/three.module.js"}}</script>
<script type=module src="/bake/land_bake.js"></script>
```

### 9.3 Script (untested sketch, all names checked against the source)
```js
import {LMAP,STY,CT} from '/js/maps0.js'; import {desc} from '/js/maps1.js';
import {Land,GNAME,TV,COV} from '/js/land.js'; import {WLand} from '/js/w1_land.js'; import {World} from '/js/sim.js';
import {construct,HB,KEYS,SC} from '/js/house.js'; import '/js/w2_town.js'; import '/js/w3_town.js'; // extend LMK: before construct
import {wallOf,WMAT} from '/js/ruinmat.js'; import {HARD,PH,FT} from '/js/ruin.js'; import {cored,cols,bast} from '/js/core.js';
import {prep,route,price} from '/js/tac.js'; import {rooms} from '/js/w1_rooms.js'; import {plan} from '/js/plan.js';
import {PAL,P0,CC} from '/js/pal.js';

const N2=350*350, r3=v=>Math.round(v*1e3)/1e3, r5=v=>Math.round(v*1e5)/1e5;
const pts=l=>l.L.map(p=>[r3(p[0]),r3(p[1])]);
// rooms(h) returns an object with functions (at,E) and a back reference h: strip them, else JSON.stringify throws (cycle)
const roomsOf=h=>{const P=rooms(h);if(!P)return null;const{h:_,at,E,...q}=P;return q};
export async function bakeOne(id){
  const D=desc(id), W=new(D.ww?WLand:Land)(D);          // fresh world: never reuse one that was played
  HB.on=1; const B=construct(W,D);                       // sets h.by h.gd h.ops h.rec, W.opd
  const hi=new Map(W.hs.map((h,i)=>[h,i])), pi=new Map((W.pb||[]).map((p,i)=>[p,i])), ri=new Map(W.rv.map((r,i)=>[r,i]));
  const ck=new Map([...B.cel].map(([k,c],i)=>[c,i]));
  const rec=r=>r&&[ck.get(r.c),r.v0,r.v1,r.i0,r.i1];
  const {lo,hi:top}=W.m, k=65535/((top-lo)||1), n=515, H=new Uint16Array(n*n);
  for(let j=0;j<n;j++){let p=0;for(let i=0;i<n;i++){const q=Math.round((W.h[j*n+i]-lo)*k);H[j*n+i]=(q-p)&65535;p=q}} // row delta
  const S=W.sf, ch16=['road','water','wood','bog','yard','pad'], ch8=['bush','rock','ice',...(S.ch?['ch']:[])];
  const C16=new Int16Array(N2*6), C8=new Uint8Array(N2*4);
  ch16.forEach((c,q)=>{for(let i=0;i<N2;i++)C16[q*N2+i]=Math.round(Math.max(-40,Math.min(40,S[c][i]))*800)});
  ch8.forEach((c,q)=>{for(let i=0;i<N2;i++)C8[q*N2+i]=Math.round(Math.max(0,Math.min(1,S[c][i]))*255)});
  const X=e=>({x:e.x,z:e.z,nx:e.nx,nz:e.nz,w:e.w,k:e.k,L:e.L,lv:e.lv,y0:e.y0,y1:e.y1,arch:e.arch,river:ri.get(e.r)});
  const obj={id,sd:W.sd,ww:D.ww?1:0,lo,hi:top,desc:D,
    roads:W.roads.map(l=>({L:pts(l),w:l.w,k:l.k,t:l.t})),
    rivers:W.rv.map(r=>({L:pts(r),lv:[...r.lv],hw:r.hw,deep:r.deep?1:0})), lakes:W.lk, sea:W.sea||null,
    bridges:W.bd.map(X), fords:W.fd.map(X),
    lines:W.wl.map(l=>({L:pts(l),k:l.k,H:l.H,w:l.w,s:l.o_.s,f:l.o_.f,road:l.o_.road})),
    forts:W.fts, passages:prep(W).pas,
    houses:W.hs.map(h=>({st:h.st,k:h.k,x:h.x,z:h.z,a:h.a,w:h.w,d:h.d,h:h.h,r:h.r,pr:h.pr,v:h.v,ru:h.ru,rw:h.rw,wk:h.wk,i:h.i,n:h.n,
      by:h.by,gd:h.gd,ops:h.ops,rec:rec(h.rec),mat:{...wallOf(W,h)},hard:HARD[h.k]?1:0,cored:cored(h)?1:0,rooms:roomsOf(h)})),
    boxes:W.bx.map(b=>({x:b.x,z:b.z,c:b.c,s:b.s,w:b.w,d:b.d,h:b.h,r:b.r,y:b.y,bar:b.bar?1:0,thin:b.thin?1:0,lo:b.lo||0,
      hs:b.hs?b.hs.map(h=>hi.get(h)):null,pb:b.pb?pi.get(b.pb):-1})),
    recs:(B.rec||[]).map(r=>[r.k,r3(r.x),r3(r.z),...rec(r)]), smoke:B.ch, camp:B.fi, mills:B.wm};
  if(D.ww)Object.assign(obj,{trenches:W.tr.map(l=>({L:pts(l),base:pts(l.base),k:l.k,to:l.to,hw:l.hw,dug:l.dug,name:l.name})),
    junctions:W.jn,causeways:W.caus,wire:W.wsg.map(e=>[e.x0,e.z0,e.x1,e.z1,e.w].map(r3)),bags:W.sg,
    pills:W.pb,craters:W.cr});
  const sp=[...new Set([...W.T,...W.B,...W.F].map(e=>e[0]))]; obj.species=sp; obj.SC=W.SC;
  const inst=L=>{const b=new DataView(new ArrayBuffer(L.length*20));L.forEach((e,i)=>{b.setUint8(i*20,sp.indexOf(e[0]));
    b.setUint8(i*20+1,e.sh?1:0);[e[1],e[2],e[3],e[4]].forEach((v,q)=>b.setFloat32(i*20+4+q*4,v,true))});return b.buffer};
  const rock=new Float32Array(W.K.flat());
  const chunks={JSON:new TextEncoder().encode(JSON.stringify(obj)),HGT0:H,GCOD:W.gc,CROP:W.crop,CH16:C16,CHU8:C8,
    TREE:inst(W.T),BUSH:inst(W.B),FART:inst(W.F),ROCK:rock,TRNK:W.tk};
  if(D.ww)Object.assign(chunks,{DETL:W.det,WIRE:W.wg,TGRD:Int16Array.from(W.tg)});
  return{chunks,mesh:meshOf(B),plan:plan(W,496),probe:probe(W),W,B};
}
```
`meshOf(B)`: for each `B.cel` value concat `P` f32×3, `N` i8×4, `U` f32×2, `C` u8×4, `L` u8×4, `I` u32 with counts (10.3).
`probe(W)`: 4,000 pseudo-random points: `[x,z,World.prototype.y.call(W,x,z),W.y(x,z),W.at(x,z),W.lvl(x,z)??null,W.wet(x,z)]`; 2,000 pairs
`W.los(x0,z0,1.6,x1,z1,1.6)`; 200 `route(W,..,k)` results and `price` samples. These are the C# unit-test vectors.
Loop over `Object.keys(LMAP)`, yield (`await new Promise(r=>setTimeout(r))`) between maps, wrap each in try/catch, log failures.

Shape cautions in the sketch: `JSON.stringify` drops `undefined`; `desc` contains only plain data; `h.ops` first element is a letter.
Rooms object (w1_rooms.js:9-47): `t` wall thickness .34, `W,D` inner size, `fl[]` floor heights, `rm[]` rooms `{id,f,i,j,x0,x1,z0,z1,y,nb:[{r,p path,s ±1 stairs}]}`,
`ext[]` outer doors `{s,u,w,h,..}`, `win[]` `{s,u,y,w,h,f,x,z,nx,nz,r room,up step height,cut loophole}`, `st[]` stairs, `dr[]` inner doors, `post[]` guard and
reserve positions, `fu[]` furniture. All in house-local metres. It is computed for ww maps only in the source, but works for any house after
`construct`, so export it for all maps. Houses that cannot be entered: `livable()` l.5 (ruins, tents, w or d ≤4, gd>1.2, listed landmarks).

### 9.4 Gzip
`new Response(new Blob([buf]).stream().pipeThrough(new CompressionStream('gzip'))).arrayBuffer()`; C# `GZipStream`. Compress each chunk
separately so the simulation can skip visual chunks.

### 9.5 Shared data (once)
`common.json`: axis (515), STY, CT, LMAP, GNAME, TV, COV, WMAT, FT, PH (after importing w1_sim.js so `KIND.ph` entries are merged),
PAL/P0/CC, SC/KEYS (texture metres per tile and layer order), KD from w1_cov.js, tree species SPEC.
Tree species meshes: tree3.js `build(k)` (l.62) returns two LODs of wood + foliage buffers without a map; `SPEC` lists all keys.
Internal layout of its result was not read in detail (foliage uses twig cards rendered on the GPU by twig.js).
Rock meshes: 4 icosphere variants, terra.js:181-182 (short, easier to port than to export).

### 9.6 滑铁卢
Assets are base64 JSON arrays (`gfx.js:15`): height (axis f32[515] + u16[515²] quantised lo −137.41..hi 76.98), crop u8 350², props (6 floats per
tree: species index into ['oak','oak2','ash','aspen','bush','hedge'], x,y,z,scale,yaw), build.bin + build.json, world.json (`road`,`ohain`,`farm`).
No codes, boxes, bridges or water exist. For the universal engine write a normal description (`h` ridge, `rd`, `wl h`, `ft` 圣拉埃/乌古蒙) or
derive codes: road polyline → 6, tree positions → 1, farm rectangle → 11. Decide before promising this map.

---------------------------------------------------------------------------------------------------

## 10. Binary format

Little-endian. One `.lnd` (simulation + placement) and one `.bld` (building mesh) per map, one `.png` plan.
```
u32 magic 'QNL1'  u32 version=1  u32 chunkCount
chunk[]: char[4] tag, u32 codec (0 raw,1 gzip), u32 offset, u32 storedBytes, u32 rawBytes
data...
```
### 10.1 `.lnd` chunks
| tag | type | raw bytes | use |
|---|---|---|---|
| JSON | utf-8 | est. 50-600 KB | descriptors, houses, boxes, lines, trenches |
| HGT0 | u16[515²], row delta, lo/hi in JSON | 530,450 | height; step = (hi−lo)/65535 (3.3 mm for a 214 m range) |
| GCOD | u8[350²] | 122,500 | ground code |
| CROP | u8[350²] cm | 122,500 | crop/grass height |
| CH16 | i16[6][350²] = value·800 | 1,470,000 | road water wood bog yard pad distances (±40 m; negative = inside) |
| CHU8 | u8[4][350²] = value·255 | 490,000 | bush rock ice churn |
| TREE/BUSH/FART | 20 B: u8 species, u8 flags(1=stump), u16 0, f32 x z scale yaw | n·20 | y = terrain at load |
| ROCK | f32×5 variant,x,z,r,yaw | n·20 | |
| TRNK | f32×3 x,z,r | n·12 | rebuild 4 m grid at load |
| DETL | i16[2400²] cm | 11,520,000 | ww only; mostly zero → gzip shrinks it strongly |
| WIRE | u8[600²] | 360,000 | ww only (can be rebuilt from `wire`) |
| TGRD | i16[300²] | 180,000 | ww only trench id, −1 none |

Raw total ≈ 2.8 MB + instances (non-ww), ≈ 14.9 MB (ww). Est. 0.6-1.5 MB per map gzipped; 127 maps est. 100-180 MB without meshes.
Only `water` (<−.5 test) and `ch` (LOS) are used by simulation; the other channels are for the ground shader.
Memory per loaded ww map in C#: height f32 1.06 MB + det 11.5 MB + small grids ≈ 15 MB. If needed use 16×16 m tiles for `det`.

### 10.2 C# types
```csharp
sealed class LandData {              // immutable, shared by matches
  public float[] Axis, H; public byte[] Code, Crop; public short[] Det; public byte[] Wire; public short[] TrenchId;
  public Box[] Boxes; public House[] Houses; public Fort[] Forts; public Bridge[] Bridges; public Passage[] Passages;
  public Polyline[] Roads, Lines, Trenches; public River[] Rivers; public float[] Trunk; public int[] TrunkHead, TrunkNext; }
sealed class LandState {             // per match, mutable
  public short[]? Det; public byte[] CodeDelta; public List<Box> Boxes; public HouseState?[] Houses; public float[] WireCut; public int Version; }
```
### 10.3 `.bld`
Per 350 m cell (max 16): `i32 cx,cz,vertCount,indexCount`, then `P f32×3, N i8×4 (/127), U f32×2, C u8×4, L u8×4, I u32`. 32 bytes/vertex.
- `C.rgb` is sqrt-encoded: linear colour = (c/255)²; `C.a` = baked occlusion.
- `L` = [texture layer in KEYS order (≥250 = untextured, glass etc.), roughness/255, cut-away tag, snow amount flag].
- Layer order: rubble,pale,ashlar,poly,brick,plaster,clay,adobe,plank,dark,thatch,reed,barrel,tile,pan,slate,shingle,marble,rock,mud,stony
  (`KEYS`); metres per tile are already in U or in `SC` (shards.js:4); textures `assets/.../<key>_c.webp,_n.webp`.
- `recs` [kind, x, z, cell, v0, v1, i0, i1]: kind 'h' house, 'f' fort, 'p' palisade piece. Lets the renderer hide one building when it is
  destroyed. In Godot build one ArrayMesh per house/fort instead of per cell, plus merged meshes for walls, fences, bridges, rails.
- Vertex count per map is **unknown**; palisades (one 5-sided post each .29 m) and roofs with single tiles can be heavy. Measure first;
  export a second pass with `HB.on=0` as LOD1.

---------------------------------------------------------------------------------------------------

## 11. Rendering data (short)

- Terrain mesh: triangulate the 515² grid with the b–c diagonal. Inner 400×400 cells = 320,000 triangles; split into 60 m chunks.
- ww detail (w1_field.js:54-66): 20×20 chunks of 60 m; 3 m cells flagged when any |det|>1 cm are drawn at .5 m (6×6), others as one quad;
  second LOD at 1 m beyond 150 m; trench walls snapped to vertical; dirty chunks rebuilt one per frame after a crater.
  Trench section: depth 1.95, fire step 1.02, parapet .32/.24 m, floor half width 1.05 / .72 (w1_land.js:6,50).
- Trench dressing (revetment, duckboards, sandbags, ladders each 19th, dugout doors each 47th piece) is purely visual, w1_field.js:70-81.
- Ground: terra.js `bake()` renders 4 MRT textures 2048² (±700 m) from the channels: colour, material (crop h, dirt, cobble, furrow),
  normal+wet, leaf/rock/shore/special; far colour over ±6000. Port as a Godot spatial shader that reads CH16/CHU8 as textures and
  `PAL[gp]` colours: g two grass colours, d dry, s soil, r road, k rock, lf leaf, b bush, w/wt water deep/shallow, q turbidity, sp/sh layer names,
  sn snow 0..1, t foliage tint, bd distant range type, l light override.
- Field pattern: `fcell(u,v,sd,fs)` (land.js:146) splits the plane by integer hash; u=.9928x+.1197z+9 sin(z/210), v=−.1197x+.9928z+10 sin(x/260+1).
  `d` = distance to field edge (hedge line/track), `r<fl` → cropped, crop index `floor(r/fl·n)`. Simulation needs only CROP; the shader needs this
  function for colours and furrows, or bake a u8 field-id map at 1 m (1400² = 1.96 MB).
- Water: strips per river, half width hw·1.3+3.5 at y=lv, drawn to |x|,|z|≤900; lake discs 1.55× radii; sea grid (terra.js:159-163). Depth = y − terrain.
- Trees: species groups T+F+B; 'haw'→'bush'; 'cact' → 'agave' for 38 % (`(yaw·17)%1<.38`); unknown species → oak (flora.js:9). Stumps drawn separately.
- Rocks: y = terrain+.1r, yaw, variant (terra.js:184).
- Plan image: `plan(W,496)` RGBA covering ±620 m.
- Destruction visuals (shards.js, wreck.js): on first damage a house mesh is shattered by jittered-grid Voronoi into ≤460 pieces (landmark 820,
  fort 1250), support = shortest path to ground with cost (horizontal+1.4·down)/lim, a piece falls when its cost rises by >1; rigid debris
  capped 180/420/800/1300 by quality, dt ≤.024, restitution .16, friction .62; rubble height map .6 m cells ≤min(2.1,.5+.16r). Driven by sim
  events `hit fall roof raze core fire heat`, and never feeds back. Phase 1 in Godot: hide panels / swap to a ruin mesh + particles; phase 2: port.
  Cantilever limits lim (m) and density: brick 1.35/1800, stone 1.2/2300, clay 1.1/1500, wood 3.2/600, tile 2.4/1100, thatch 2.6/160,
  glass .7/900, cloth 5/60, earth 1.2/1700.

---------------------------------------------------------------------------------------------------

## 12. Port plan

### 12.1 (a) Exported automatically
All 127 maps' generated state (9.3), building meshes, materials per house, rooms, passages, plan images, palettes/tables, probes.

### 12.2 (b) Rewritten by hand in C#
| item | from | size of work |
|---|---|---|
| height, code, deck, water level, LOS, slab | sim.js:12-13, land.js:67-74,140-143 | small |
| Polyline.At / Pt with bucket hash | land.js:14-18 | small |
| box hash, trunk grid, push-out, fort fence and yard walking | land.js:131-134, tac.js:104-128 | small |
| nav grid, passages, A*, reprep, reach | tac.js:19-67,137 | medium |
| thick walls | core.js, ruin.js:59-65 | medium |
| wall damage, blast, fire, raze, forts | ruin.js | medium |
| trench detail runtime: stamp, crater, cutw, inTr | w1_land.js:42-45,60-71 | small |
| cover slots | w1_cov.js | medium |
| terrain/water/ground shaders, detail re-meshing, wire, debris | terra.js, w1_field.js, wreck.js | large (render) |
| map generator for new maps | land.js | optional, later, own seeds |

### 12.3 Order of work
1 bake tool + loader + probes test; 2 queries (100 % of probes: y within 5 mm, codes equal, LOS ≥99.5 % equal, because the quantised height
can flip grazing rays); 3 boxes, nav; 4 grey-box rendering with exported house meshes; 5 damage rules; 6 ww detail; 7 shaders, debris.

### 12.4 Multithreading
All queries are read-only on `LandData`/`LandState`: safe in parallel. Mutations (raze, crater, cut, erode, ignite) must be queued during the tick and
applied in a serial phase sorted by (tick, projectile id), then the hash/nav rebuild runs once per tick. The source mutates inside loops and uses the
sim RNG `this.r()` in `inside`, `erode`, `burn`: use a per-event seeded RNG (hash of seed, tick, projectile id).

---------------------------------------------------------------------------------------------------

## 13. Fitting the universal physics model

- **Wall as target layer**: `{material, thickness t·(.3+.7k)}`; use the engine's real impact speed, mass, calibre instead of `PH`/`speed()` (which
  recompute speed from distance). Keep `depth()`, `rk`, `loss`, residual factor sqrt(1−t/d). Apply the residual to all velocity components equally
  (source uses .35+.65f horizontally only because its shells fly slower than reality; keep only if visual velocity is also scaled).
- **Small arms are over-penetrating with this table**: 7.62 mm, 10 g, 800 m/s gives .218·ln(10.6)=.51 m of brick, more than a .36 m wall. The table
  was tuned for cannon balls. Add a deformation factor by projectile hardness (suggested start .3 lead ball/jacketed, .7 steel core, 1 AP/solid
  shot) and check: rifle must not pass a .36 m brick wall, may pass .20 frame; 12.7 mm AP may pass brick.
- **12-pounder check**: 6 kg, .118 m, 430 m/s → .78 m brick: passes a house wall twice, as intended by the source.
- **Reinforced concrete is missing** (pillbox has only hp). Proposed entry, to be calibrated: a 1.3e8, b 1.5e-5, t 1.0-1.5, bl .55, sp .3, cr .4, fi 0
  (gives ≈.96 m for a 152 mm, 43.6 kg shell at 500 m/s). Berlin wall, slab, tower8, silo currently use ashlar with thin t.
- **Blast**: `R = bl·∛W_TNT`, W already "converted to high explosive" for black powder (ruin.js:6 comment). Use one TNT-equivalent factor per filler.
- **Statistical cover vs real geometry**: do not apply both. With explicit trunks, spacing 6.6 m, 93 % planting and mean diameter ≈.6 m give a mean
  free path ≈78 m, i.e. transmission .60 after 40 m: this reproduces COV wood .58. So: drop COV for codes 1 and 14 when trunks are simulated;
  replace code 9 by a real 1.25 m wall (material stone t .36 / hedge = visibility only) and 15 by the carved bank; keep COV only for 2, 10, 11, 13.
- Low walls and fences have no collision box today; add thin boxes (h 1.25 / 1.3, passable by climbing with the TV penalty) if projectiles must stop.
- Trees: source never fells trees at runtime (in the files read). For universal physics give trunks a material (wood, thickness 2r).
- Craters: apply `crater()` to all maps, not only ww; allocate `Det` lazily in tiles. Depth .36r+.12, clamp −2.30..+.90 m; never on 3,4,7.
- Fire/thermal: `ignite(h)` can take flame weapons as an ignition source with probability from heat dose instead of fi·blast.
- Vehicles vs buildings (ramming): not in the files read; see vehicle specs.

---------------------------------------------------------------------------------------------------

## 14. Two-side assumptions and free-for-all (2-8 factions)

| place | assumption | replacement |
|---|---|---|
| skirm.js:12 `zone(D,c,i)` | i 0=south, 1=north; default z 200..565, half width `zw` 540, clamped ±585; `oz[i]` for ww | keep for skirmish; FFA zones below |
| skirm.js:11 `point`, `pn`/`ps` | one objective per side; default (cx,±215) | list of neutral objectives = pn, ps, all forts |
| `D.tn[].to` = ±1 | trench front faces N or S; fire step only on that side | cover slots already use both sides; allow either occupant |
| tac.js:64,118 `flee(W,hz)` | rout to z>636 or z<−636, side exits cost 260+ | multi-source Dijkstra per faction from its home edge cells |
| `sides[u.side].home` ±680/±1200 | home edge | faction home angle |
| ruin.js:84-87 `1-u.side`, `good`, fort owner −1/0/1 | the enemy is "the other" | attacker faction id from the projectile owner |
| forts: gates N and S only | attackers come from N/S | add E/W gates or allow breaches on all sides |
| skirm.js:9 fort sorting by distance to z=0 | front line is z=0 | none in FFA |
| map design | rivers, trenches, walls usually split N from S | faction count limited per map by the test below |

FFA spawn algorithm (new):
```
for F factions, for rotation θ0 in 0..360/F step 5°:
  centre_f = (cx,0)+ρ(cosθ,sinθ), ρ on a rounded square of half size 440 (stay within ±585)
  zone = disc r = clamp(π·440/F·.8, 110, 200); snap(centre, class art)
  reject if not in the same reach() component as the others for class 0 (and class 3 if artillery is fielded)
  score = worst usable area share (codes with TV>0, slope<.35, outside forts/boxes) + min pairwise path distance/600 − overlap
take best θ0; if best worst-share <.5 or a component test fails → lower the allowed F for this map (store maxFactions in maps.json)
```
Precompute this in the bake/import tool. 1,200 m between opposite zones is below modern gun range; line of sight and woods decide. The area cannot be
enlarged by data alone: codes exist only to ±700 and constants 350/700 are hard-coded throughout land.js, w1_land.js, tac.js, terra.js.

Cross-era use of ww maps by ancient units and the reverse works with one superset world: `Det`, wire and trench ids optional. Needed additions: TV
and VT must become one table over a merged class list (line infantry, skirmisher, horse, horse gun, elephant, chariot, big tank, small tank, wheeled, pushed
gun). Trench and wire extras for the old classes do not exist in the source; proposal: horse, chariot, elephant: wire INF, trench INF except causeways;
line infantry and skirmisher as "man". Use the 4 m `Nav` grid (extended to ±646 → 324²) for every map instead of the 8 m one.

---------------------------------------------------------------------------------------------------

## 15. Pitfalls

1. RNG order: adding or removing any `R()` call or changing any rejection changes the whole map. Bake; keep JS source frozen and record a hash.
2. Different V8 versions may round `Math.sin/exp/cbrt/pow` differently; bake all maps on one browser version, once, and commit the files.
3. `x>>2` on a float truncates toward zero; for x<−700 it gives index 0 region errors, so callers check bounds. In C# use `(int)MathF.Floor((x+700)*.25f)`.
4. JS `Math.round(−.5)=−0`, `Math.round(2.5)=3`; C# `Math.Round` uses banker's rounding. Use `Math.Floor(v+.5)`.
5. `Land.y` vs `World.y`: nav slope, boxes, houses use bare terrain; soldiers use `Land.y`. The +.95 hump applies to w/f lines only, not hedge or ditch.
6. Code 7 (bridge) covers more than the deck (|v|<w/2+2.9): off-deck cells may be deep water → always test `wet()`.
7. `W.hs` objects hold references both ways (`rec.c` = mesh cell, boxes hold `hs`): never JSON.stringify them directly.
8. `prep(W)` and `construct(W,D)` mutate W (`W.nv`, `h.by` ...). `wallOf` caches `h.mt_`. Order: construct → rooms → prep. rooms need `ops`,`gd`.
9. `w2_town.js`/`w3_town.js` must be imported before `construct`, otherwise landmarks flat/reich/slab... silently fall back to an ordinary house.
10. Do not export from a world that was played: `gone, dm, fire, det, wg, bx` are modified in place.
11. `WLand.finish()` calls `bin()` twice and appends pillboxes to `bx`; export after construction finishes only.
12. `D.ws_` semantics: `ws_ !== undefined && R()>ws_` keeps a tree unshelled; undefined = all trees in churned ground are candidates (w1_land.js:32).
13. Normals and colours in Mk are written through typed arrays at upload time (house.js:339): `N` values are already ×127, out-of-range values wrap
    in Int8Array. Convert the same way (`new Int8Array(c.N)`), not with rounding of your own.
14. Winding: three.js front faces are counter-clockwise, Godot's are clockwise. Reverse index order on import. Many faces are double-sided by design.
15. Row houses share one box; the box list is not 1:1 with houses. City wall pieces can produce 2 boxes (bastion), gates 3.
16. House collision height includes a quarter of the depth for the roof; LOS over low houses depends on it.
17. LOS ignores a box when an endpoint is within r+1 of its centre (Land) — large radius for long boxes: units near a long wall see through it.
    In FFA/universal engine use the WLand rule (endpoint inside box + .9 m) for all maps, and re-check skirmish balance.
18. Forts: units inside are abstracted (garrison ring), interior houses have no collision. A real physics engine needs boxes there: derive from the
    'f' mesh ranges or hand-list from house.js:228-252 (`put(B,x,z,angle,{w,d,h})` calls give local rectangles).
19. The hash of field cells uses unsigned 32-bit arithmetic with doubles; port with `uint` and unchecked.
20. Chinese ids in file names and in `git` on Windows: use numeric file names.
21. `HB.on=0` is used on the low quality level (view.js:43), so meshes differ by quality; rules do not depend on it.
22. `plan()` reads only gc, crop, field, wet, bd, wl, T, hs, fts: trenches, craters and wire are never drawn. Overlay `trenches`, `craters`, `pills` when
    baking the ww plan images.

---------------------------------------------------------------------------------------------------

## 16. Not read / unknown

- w1_nav.js after line 30 (trench graph routing), w1_house.js (room combat), tree3.js, twig.js, grass.js internals, gfx.js terrain LOD code.
- house.js lines 23-89 and 110-219 only skimmed: they produce ordinary house and landmark meshes, not rules.
- Runtime cost of generation per map, vertex counts and real compressed sizes: not measured.
- Whether any runtime code outside the listed files changes trees or bridges (bridges have no damage model in ruin.js).
- Balance effect of replacing COV by explicit trunks/walls: needs simulation runs against the web game.
