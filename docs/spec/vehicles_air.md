# Spec: vehicles, aircraft, missiles, transports (千年战阵 -> Godot 4.8 / C#)

Source root `D:\Claude\Test1-main\game\js\`. File tags used in references (`TAG:line`):
`VS` w1_vsim.js, `DM` w1_dmg.js, `BX` w1_box.js, `AI` w1_air.js, `AD` w1_adm.js, `AB` air_box.js, `MS` w3_msl.js, `HE` w3_heli.js, `CA` w3_car.js, `TW` w1_tow.js, `LI` limber.js, `NV` w1_nav.js, `SI` w1_sim.js, `A1/A2/A3` w1_arms.js / w2_arms.js / w3_arms.js, `E8/E10/E11` eras8/10/11.js, `G3` w3_ai.js.

Scope: eras 一战 (w1), 二战 (w2), 冷战 1960s (cw:6), 1980s (cw:8). Everything not marked **PORT** is what the web game does. **PORT** marks a proposal of this spec (not in the source).
`r` = uniform random 0..1, `tri = r+r-1`, `g3 = (r+r+r-1.5)*2`, `clamp(x,a,b)`, `wrap` to (-PI,PI], `exp`, `hyp`.

---
## 0. Global conventions

| Item | Value |
|---|---|
| Web tick | `DT = 0.1 s` (sim.js:5, own copy TW:3). Port runs 20 Hz: per-tick probability `p20 = 1-(1-p10)^0.5`; all `tick % n` gates below are given in **seconds** |
| Units | m, s, m/s, rad, kg, mm for armour / penetration / calibre |
| Axes | +z forward, +y up, right-handed, so body **+x is the crew's LEFT** (stated in w1_geo.js:2). Comment "右,上,前" in A1:32 is wrong. `L` seats have x>0, `pt.L` is side x>0 |
| Heading `dir` | forward = (sin dir, cos dir) in (x,z). body->world: `x = x0 + c*X + s*Z ; z = z0 - s*X + c*Z`; world->body: `X = c*dx - s*dz ; Z = s*dx + c*dz` (c=cos dir, s=sin dir) |
| Aircraft pose | `mat(x,y,z,h,p,r)`, `pmat(p) = mat(x,y,z,h, pitch, -bank)` AD:6-7. pitch up +; `b` bank |
| Godot | forward is -Z. Easiest: keep sim space as is and rotate every baked model 180 deg about Y, or mirror nothing and set `basis = RotY(dir)` with models authored +Z forward |
| Map | +-600 m, ground orders clamped +-585, helicopters +-575, bailed crew +-560/575, wrecks only inside +-590 |
| Terrain codes `W.at` | 1 woods, 2 shrubs, 3/5 mud or paddy, 4 deep water, 6/7 road, 8 building, 10 tall crop, 13 rubble/rock, 14 no helicopter landing. Exact names: terrain spec |
| Heights | `PY(x,z)` ground without trenches, `W.y` with trenches, `W.dt` trench/detail depth (negative), `W.deep` positive depth, `W.los(x0,z0,h0,x1,z1,h1)` heights above ground |
| Gravity | 9.8 everywhere (`4.9*T` for firing solutions) |

### 0.1 Tick order (SI:90-91)
```
t+=DT; tick++; copy previous poses; rebuild spatial hash; HL = helicopter units in play
every .5 s: vis()
for each unit: horse team step (teamW) ; skip dead unless air
   riding in a carrier -> inStep ; veh -> vehStep ; air -> airStep/helStep ; rout -> routStep ; ok -> unitStep + gunStep
menStep ; mslStep ; flyStep (shells 'balls' + lobbed 'lob') ; boStep (bailed crew, which also runs parStep parachutes)
every .5 s houseStep ; every 1 s wrkStep(cook-off), burn, flames, objectives
```
**PORT**: make steps phase-based (sense -> decide -> move -> fire -> projectiles -> resolve damage queue) so it can be threaded and is independent of unit order. The web applies damage immediately in unit order.

### 0.2 Sight relevant to vehicles (SI:97-99)
`near[u] = sorted list {e, d, l}` rebuilt every .5 s; `l` = visible within last 1.6 s. Non-visible contacts are listed if d<40 (seen <8 s ago) or d<70.
Max sight against a vehicle target: `max(55, (night&&lit ? 430*1.15 : nightRange<500 ? S*nv : target is w2+ vehicle ? 960 : 700) * cn * (sniper 1.4) * (target cw && day ? 1.35 : 1))`. Vehicle conspicuity `cn = 1`. Eye height 2 m vehicle, target 1.6 m.
Night multiplier for observer `[1, 1.5, 2.1, 3.6][V.nv]` (0 none, 1 active IR, 2 image intensifier, 3 thermal). "lit" = fired <3 s ago or within 130 m of a flare; lit limit 430 m.

---
## 1. Data dictionaries

### 1.1 `VEH[key]` (98 keys: 10 w1 + 45 w2 + 43 cw) A1:34-44, A2:44-98, A3:62-110
| Field | Type | Meaning |
|---|---|---|
| len,wid,hgt | m | outer dimensions, used for collision, hit test, wreck |
| arm | [front,side,rear] mm RHA | **already line-of-sight equivalent for slope** against KE when hit head-on to that face |
| ah | same, optional | versus shaped charge (composite, ERA); falls back to `arm` |
| v / vr | m/s | road / off-road speed |
| tr | m | max trench width; >2.6 -> nav class 1 |
| turn | rad/s | hull turn rate |
| hp | number | **display only** (strength bar, victory, AI); no hit points in damage |
| crew | int | overwritten with seat count at load DM:41 |
| wt | t | mass (use as physics mass) |
| trk / whl / ht | flag | tracked / wheeled / half-track (ht also has trk) |
| w2, cw | flag | generation switches (many formulas) |
| brk | x | breakdown multiplier (default 1) |
| nv, stab, fc | 0-3, 0-3, x | night vision, stabiliser, fire-control dispersion multiplier (default 1) |
| cap | int | passenger seats |
| am | flag | amphibious |
| blow | flag | ammo compartment with blow-out panels (m1) |
| aa | object | AA mount, 1.3 |
| w | array | weapons, 1.2 |

### 1.2 Weapon entry `VEH[k].w[i]`
| Field | Meaning |
|---|---|
| k | `gun` (single-shot shell), `mg` (MG and autocannon burst), `msl` |
| g | key in `GUN2` (w2, cw). w1 guns instead use `cal` 57/37/75 and table GP below |
| p | [x,y,z] muzzle/pivot in **hull** frame at rest |
| a, h | mount yaw, half arc (3.2 = all round) |
| tur | 1 = on main turret, 2 = own small turret: keeps its own arc clamp, ignores ring jam |
| tie | coaxial / roof gun slaved to `w[0]` turret angle |
| r, c | max range m, cycle time s |
| nb, q, ap, cn, iv, sd | mg: hits rolled per burst, base hit factor (default .15 if absent, usual .20-.26), penetration mm (scalar), calibre mm if autocannon, visual shot interval, sound key |
| m, n, still | msl: `MSL` key, rounds carried, must be stationary |
| cal, he, ap | copied from GUN2 at load for guns (A2:100, A3:111); `ap` becomes `[p0,D]` |
| sl | on m10 only (.35); no reader found in the files read |

Factory defaults: w1 MG r420 c1.5 nb4 q.20; w2 MG r480 c1.35 nb4 q.21; cw MG r560 c1.3 nb4 q.21; cw 12.7 (`M50`) r760 c1.5 nb3 ap21; cw autocannon `AC` r900 c1.1 nb3 q.26; cw gun r1300; AAM (AA gun against ground) w2 r680 q.21, cw r900 q.24.

### 1.3 `VEH[k].aa`
`{g name, b barrels, r range m, p base hit probability per burst, d [base, random] damage, l decay length m, c interval s, n shown rounds, sh explosive flag, ca mm}` or SAM vehicle `{g, b, r, msl:'rapm', m:8, c:5.5}` (rap).

### 1.4 `GUN2[key]` (59 guns, GUN3 merged) A2:33-41, A3:40-47
`{n, cal mm, ap:[p0 mm at 0 m, D m], he:[kg, R m, kp] or 0, v m/s, ht? HEAT pen mm}`. `pen(d) = p0*exp(-d/D)`; `D = 1e9` means no decay = shaped charge. `gof(w)` (VS:6) lazily adds `kg,R,kp` from `he` (default `[.3,1.3,.35]`): call it for all keys before exporting.
w1 table GP (VS:4): 57 mm {ap28,kg2.7,R4.2,kp.6,v400}; 37 mm {13,.56,2.3,.45,367}; 75 mm {20,5.5,7,.75,200} (scalar ap, no decay).

### 1.5 `BOX[k]` measured outer boxes BX:1-
`h:[halfW,y0,y1,z0,z1]` hull; `t:[xIn,xOut,top,z0,z1]` one track (mirrored), absent for wheeled; `u:[[ringX,ringY,ringZ, halfW,y0,y1,z0,z1],...]` turrets, box in turret frame.

### 1.6 Crew string `CREW[k]` DM:8-22, A3:114-119
`s:'cL gL lR dL rR'` = role + side L/C/R (x sign +1/0/-1) + optional `h` hull / `t` turret 0 / `u` turret 1 + optional `@z`. `w[i]` seat index operating weapon i; `ld{weapon:seat}` loader; `en` engine F/M/R(default)/S; `op` open-top fraction 0..1.
Roles and priority RK (lower = more vital): g,cg 0; d,cd 1; l,lk,cl 2; m,r 3; b,c 4; f,k 5; e 6. Roles: c 车长, g 炮手, l 装填手, d 驾驶员, r 前机枪手, m 机枪手, e 机械师, f 副驾驶, b 后驾驶员, k 无线电员, cg/cl/cd combined.
`dr` = first seat d or cd; `cm` = first seat whose role starts with c.

### 1.7 Derived interior `LAY(k)` DM:27-38 (exported, memoised)
Returns `{S seats[{r,n,k,x,y,z,tu,s}], P{eng,fuel,trn?,amm?,ring?: [x0,x1,y0,y1,z0,z1]}, bus?, C crew entry, cal, ti, yt, U, h, en, dr, cm, op, k}`.
```
ti = track.xIn | .68*halfW ; yt = min(track.top, hullTop-.35) | .85 ; y0,y1 = hull y ; L = hull length
turret seats (roles c g l cg cl without '@' go to turret 0 if one exists):
   x = s*T.halfW*.42 ; z = g: .28*T.z1 | cg: -.05 | c*: .36*T.z0 | else -.10 ; y = max(y0+.12-ringY, T.y1-1.18)   (turret frame)
hull seats: x = s*ti*.55 ; z = '@z' | front-.95 (en F: front-1.9) ; y = max(y0+.14, min(yt+.1, y1-1.12))
engine z: F [z1-1.35,z1-.35] M [-.9,.6] S [z1-2,z1-.8] R [z0+.2, z0+.2+.24L] ; x +-.5ti (S: -.05ti..+.9ti) ; y y0+.1..min(y1-.15,y0+1.25)
fuel: x +-.95ti ; y y0+.1..min(y1-.15,y0+.75) ; z R [ez1-.1,ez1+.45] F [ez0-1.6,ez0-1.1] else [z0+.15,z0+.75]
trn (tracked): front drive (list SPF+SPF3 DM:40, A3:120) x+-.75ti y0+.05..+.5 z1-.75..z1-.15 ; rear x+-.6ti y0+.05..+.65 z0+.1..z0+.6
amm (gun cal>=37): x+-.95ti y0+.12..+.62 z c-min(1,.17L)..c+min(.9,.15L), c = turret ring z | (F -.2 else .3)
ring: thin slab +-.10 at ring height, +-.95 halfW ; bus (cal>=75 && turret z0<-1.3): x+-.6halfW y .15..y1-.15 z z0+.1..z0+.6 in turret frame
```
Check vector `LAY('tig')`: ti 1.02, yt 1.16, eng z -3.09..-1.592, fuel z -1.692..-1.142 y .57..1.22, trn x+-.765 z 2.20..2.80, amm x+-.969 z -.90..1.00, ring z -.831..1.031, bus x+-.588 y .15..0.87 z -1.62..-1.12; seats c(.412,-.16,-.619,tur) g(.412,-.16,.330) l(-.412,-.16,-.10) d(.561,.70,2.0) r(-.561,.70,2.0).

### 1.8 `AIR[key]` (92 keys: 13 w1 + 31 w2 + 48 cw, incl. 20 helicopters and the aliases b52g, vul8, ch47d, mi8m) A1:46-59, A2:102-119, A3:122-138
| Field | Meaning |
|---|---|
| v, turn | cruise m/s (**compressed**, jets 84-128), max turn rate rad/s |
| hp | damage budget, scaled by KK, section 8 |
| gun, am, ca, sap | gun count, seconds of fire, cannon mm, strafe penetration mm |
| bomb [kg,n], b2 [kg,n], rk [kg,n], aam/agm/msl [type,n], nap | stores; `nap` = bombs are napalm |
| span,len,seat | m, m, crew |
| bm,big,hv,low,dive,atk,jet | bomber, large, strategic high level, low level, dive bomber, attack aircraft, jet |
| alt,stk,rea,ct | bombing height, stick length, rearm s, aircraft per unit (overrides) |
| plt, fl, pc, nv | armour fraction 0-.8, flares, escape type (0 none,1 parachute,2 eject), night vision |
| w2, cw | generation. All A3 entries have **both** w2 and cw set |
| heli: hel,rr,cap,run,hw | rotor radius = span/2, seats, "only strafing passes", weapons: `{door:i}` or nose gun `{a,h half arc,nb,r,c,p base hit,cn,ap,R HE radius,y,z,sd,n}` |

Derived (AI:4-7,16): rearm s = `rea | hv 240 | big 118 | bm 96 | 78`; ALT = `alt | hv 430 | big 230 | low 70 | 150`; STK = `stk | hv 320 | big 120 | low 80 | 60`; `CAP = {a235,b180,y235,r560,t200}`.

### 1.9 `AB[k]` aircraft boxes AB:1-
`h:[halfW,y0,y1]` fuselage, `z:[tail,nose]`, `w:[halfSpan,z0,z1,y0,y1]` wing (absent on helis), `c:[wing break x, tail break z]`, `e:[[x,y,z],...]` engines, `s:` seats: plane `[x,y,z(head),yaw,open]`; heli `[x,yFeet,z,yaw,role P/C/G,anim]`.

### 1.10 `LAYA(k,AIR[k])` AD:12-18 -> `{S,e,T,q,H,er,cp,co}`
Seats: plane seat height -.38 from head; forward seat 0 = P, further forward ones O, yaw backwards = G with g:1; if none visible, P at (.38, h2-.45, nose-.2L). Big/hv with fewer visible than `seat` get co-pilot C at (-.38, same). Remaining crew are G spread along the fuselage at `z1 - L*(.10+.62*frac(i*.618+.35))`. Heli seat y = feet + .98 (gsit) or 1.25.
Tanks T `[x,y,z,r]`: heli one at (0,h1+.25,-1,.62); level bombers two at (+-.55*c0, wing mid, r .75); else one behind pilot (z-1.15, r .52). Engine radius er: jet .62, big/hv .72, else .55. `cp` pilot index, `co` co-pilot index or -1.

### 1.11 `MSL[key]` (28) A3:49-57
`{n, ca mm, r[min,max] m, v m/s, pen mm, kg, R m, g guidance, sg sigma m, f dud prob, top, pk[heli/prop, jet], asp rear aspect only, d damage, s model}`; g = `mclos | saclos | las | fnf` (ground), `ir | cmd` (air).

### 1.12 Infantry anti-tank data used against vehicles
`FST[nat]` disposable launcher `{heat,v,kg,R,sd,r,s}` A3:37; launchers `ARM[].t==='atl'` `{heat,v,kg,R,sd,r,c,ml}`; `HG[nat].vt` anti-tank grenade `{r,pen}` A2:28, A3:33; AT rifles have `ap`.

### 1.13 Unit kinds: `veh(key,{label,pair,w,slow,cap})`, `air(key,..)`, `hel(key,..)` (E8:9-10, E10:11-12, E11:17-19)
Morale 110/115/118 veh, 100 air; `def:2`, n=1 for vehicles. `pair`: every second unit of the kind on a side uses the other model (mk5/mk5f, ft/ftm). `slow` speed factor (captured Mk IV .9). **`k.cap:1` on wd_mk4 means "captured", passenger capacity is `V.cap`.** Aircraft count n: w1 big 1, bm 2, else 3; w2+ `ct | hv/bm/atk/hel 2 | 3`; `hel()` atk 2 else 1; per-kind overrides `n`.

---
## 2. Ground vehicles: state, orders, movement

### 2.1 Runtime state
`vk` model, `V`, `L`=LAY, `cr[]{i home seat, s 1 fit|.5 wounded|0 dead, n, r, at seat}`, `hd[seat]=crew index|-1`, `rd[seat]` time when ready, `pt{L,R tracks 0/1/2; eng,trn 0/1/2; fuel,amm 0/1; ring 0/2; opt 0/1}`, `wp[]{w, ang, pa, up, gu, tm cooldown, e target, j man, n bursts, ko, op, ze/zn zeroing, mn missiles, mis}`, `sp` signed speed, `imm` immobile, `stT` stuck/breakdown timer, `inT`, `odo`, `mob` 0..1, `stun` s, `out` bail time, `fir/fs/fby/fq` fire, `rep/fix` repair, `abn`, `pen` accumulated penetrations, `hol[]`, `soot`, `lastHit`, `lp` last small-arms ping, `but` buttoned, `car[]`, `unl[]`, `rev`, `fdir`, `hw=wid/2+1`, nav class `nk`.
Pitfall: `u.hd` is first set to half depth, then replaced by the seat map (VS:13, DM:47). Use two fields.

### 2.2 Nav cost classes (NV:6-16), 4 m grid 300x300
Classes: 0 infantry, 1 big tracked (tr>2.6), 2 tracked, 3 wheeled, 4 artillery/horse teams. Cost = 1/VT[code][class], rows `[c0..c4]`:
`0:[1,1,1,.55,1] 1:[.74,0,0,0,.4] 2:[.9,.85,.8,.35,.7] 3:[.5,.55,.5,.2,.35] 4:blocked 5:[.5,.38,.36,.12,.2] 6:[1.06,1.05,1.05,1.9,1.3] 7:[1,.8,1,1,1] 8:blocked 9:[.5,.8,.7,.15,.25] 10:[.66,.62,.55,.15,.25] 11:[1..] 12:[.8,.7,.8,.5,.6] 13:[.68,.4,.4,.2,.3] 14:[.95,.45,.4,.3,.6] 15:[.3,.5,.4,.1,.12]`.
Woods with churn>.5 are passable for vehicles at .45. Slope: `*(1+max(0,sl-.12)*(veh 5: inf 3) + (sl>.55&&veh ? 8:0))`; churn `ch`: wheeled off road `*(1+2.4ch)`, class 4 1.2, others .45, inf .25. Wire (0-4 samples)/4 * [9,.4,1.2,40,30]. Trench deeper than 1.3 (within 3.2 m): +[.8,2.2,7,INF,14]; shallow <-.7: +[0,.6,1,3,3]. Building box INF, within 3.4 m: +3 vehicles, +.6 infantry; ruins: inf +1.2, class 1 +6, others INF. Wrecks block. Map edge >592 blocked. A* 8-neighbour with string pulling; grid updated locally by `touch(x,z,r)`.

### 2.3 Orders (`vehCmd` VS:14-16)
| order | behaviour |
|---|---|
| halt | clear path, hold |
| move / garrison {x,z,dir,rv} | path; at end rotate to `dir` (tracked only); `rv` drive in reverse |
| attack {target,charge} | every 4 s: R = charge?0:vehR; if d>R and not (d<1.4R and visible): path to point at .85R from target; if d<=R stop |
| bomb {x,z,r?,h? building} | needs a gun; range limit w2+: .85*gun range, w1: 380 m; if beyond or no LOS drive to .87*limit (or .6 d), then fire at the point |
| pick {target infantry} | drive towards them if >24 m, wait, then they board |
| unload | see section 10 |

### 2.4 Preferred stand-off `vehR` (VS:12)
```
cw: AA without gun 420 ; has missile left and target veh -> .62*missile range ; no gun: veh 260, else carrying troops 190, else 250
    target not veh: arm.front<180 ? min(430,.45r) : min(360,.36r)
    target veh: first f in {.72,.55,.42,.3,.2} with pierce(best round, d=f*r) > .5 -> f*r ; else 130
w2: no gun: wheeled 170, half-track 190, else 120 ; vs inf: wheeled 300, else min(280,.4r) ; vs veh f in {.72,.55,.4,.28,.18} pierce>.55 -> f*r ; else 110
w1: wheeled 110 ; main gun 170 ; MG tank 90
```

### 2.5 Movement step (VS:17-33)
```
may drive if path && !imm && stT<=0 && driver efficiency dv>0 && !out && not unloading
waypoint reached at 4 m (last: 1.4 m); last -> fdir=order.dir, order hold
h = bearing; for every live vehicle and wreck: h = dodge(h, R) with R=(len+len')*.62 (wreck .6)
  dodge: d<=R+3 and abs(bearing diff b)<=1.1 : h += (b>0?-1:1)*(1.15-abs b)*min(1,(R+3-d)/4)
e = wrap(h-a)
reverse: (wheeled || cw&&order.rv) && (already reversing || abs e > (rv?1.5:2.1)) -> reversing while abs e>.9, e=wrap(e+PI), speed*-.5
tv = (road?v:vr) * k.slow * {woods .45, 13 .6, 3|5 .4, else 1} * (1-churn*(whl .72 : .32)) / (1+2.2*slope)
     * (trenchDepth<-1 ? .45:1) * mob * (.6+.4*dv)       slope = max(0,(y(+3 m)-y(-2 m))/5)
turn = V.turn * (whl? clamp(abs sp/1.4,.15,1):1) * (pt.trn?.6:1) ; a += clamp(e,+-turn*DT)
tv *= whl ? max(.35,1-.6abs e) : (abs e>.5 ? 0 : 1-1.4abs e) ; if last waypoint tv=min(tv,.35+.5d)
sp += clamp(tv-sp, -2.2*DT, +(whl 1.3 : .7)*DT)
no path but fdir set, tracked: rotate in place to fdir (stop at .03 rad)
```
mob = (eng damaged .5)(trn damaged .6)(a track state 1 .6). Track state 2, eng 2 or trn 2 -> `imm`.
Collisions: blocked nav cell -> slide along the free axis with sp*=.9, else stop; blocked >1.5 s -> re-path. Vehicle/vehicle: stop if d<(wid+wid')*.62 and approaching. Tracked crush wire (radius .7). Entering depth <-1.35 (once per trench): stuck chance `mk5 .02 mk5f .02 whi/ft/ftm .07 sch .17 a7v .2`, w2+ .06, others .3 -> `stT = 28+45r`. Every 100 m: breakdown chance w2+ `.0022*brk`, a7v/sch .035, other w1 .018 -> `stT = 30+50r`.
Run-over (VS:38): infantry whose centre is inside (wid/2+.45, len/2+.4), not in a trench deeper than 1.2: enemy prone and abs X<wid/2 dies r<.05 per .1 s; everyone else is pushed sideways max .28 m per .1 s.
Fear (VS:37): each 1 s, enemy infantry within 45 m and visible, not `foeV/at/gun crew(non MG)`: morale loss reason 'tank' .8 tracked, .25 wheeled.

---
## 3. Turrets and gunnery

### 3.1 Per-tick weapon loop (VS:35)
`op = (ko||out) ? 0 : man_(seat)`; no operator -> weapon idle. Vehicles with `aa`: vehAA first; if it is busy skip ground fire; SAM vehicles have no ground fire. `msl` -> vehMsl; others -> vehGun. Crew skill `man_(seat)` = 0 if empty/dead/not ready, else (own seat 1 : .72)*(wounded .75).

### 3.2 `vehGun` (VS:40-46)
State locks: `stun>0` counts down (web: only inside vehGun, split over weapons; **PORT**: once per tick) and blocks; turret weapons frozen .25 s after a missile guidance tick; ring jam (`pt.ring>1`) freezes turret angle (not tur:2).
Target choice every .7 s with commander, 1.9 s without (no target: every tick / .9 s). Candidates: visible in `near`, d<=r, bearing inside arc `h + (e.hw/max(8,d))*.5`. Score:
```
g = 100 - .22d - (rout 60)
  + veh target: gun: GUN2 -> 40+150*pierce(best round) ; w1 gun 160
                mg : has ap -> 120*pierce([ap,900]) - 10 ; else arm.front>9 ? -400 : +20
  + other target: gun: emplaced gun 70 | cover>.6 20 | 0 ;  mg: 50*cn - (cover>.6 ? 25:0)
  gun and friendlies within 7 m of target: -500 ; keep current +25 ; ordered target +80 ;  accept if best > -150
```
Out-of-arc targets are considered only for hull guns (or jammed turret), stationary, non-wheeled: if best in-arc <= -20 and that score >10 and still>1.5 s -> set `fdir` so the hull turns.
`pierce(ap,e,X,Z,d) = clamp((p0*exp(-d/D)/(A*1.03) - .82)/.42, 0, 1)`, A = (D>1e8&&ah ? ah : arm)[face] ; face by bearing in target frame: <.8 front, <2.3 side, else rear (VS:10,50).
Traverse rate `(tur ? .7 : .5)*(.6+.4op)` rad/s (constant for every vehicle); idle return .4 rad/s. Fire when aim error <.03 (gun) / .08 (mg), `tm<=0`, `u.will`, LOS from weapon height to 1.5 m (veh) or eye height; blocked LOS -> retry in .4 s.

**MG / autocannon burst**: `tm = c*(.85+.4r)/(.55+.45op)`; every 14th burst +3.6 s (w1 +5). `ac = cw && cn>=20`; `fq = ac ? clamp(.8/fc,.6,1.35)*(night&&nv<2 ? .75:1) : 1`.
`beam(nb, p0 = q*(moving ? (ac ? (stab>1?.48:.24) : .36) : .6)*fq*(.5+.5op), L=190 m, suppression 15, ap)`. Autocannon vs non-vehicle also makes one HE burst: scatter `(3+.006d)/fq*(moving&&stab<2?2:1)`, R 2.6 (cn>28) or 2.2, kp .42, kg .4.
**Coax `tieMG`** VS:48: fires at w[0]'s target if within `.12 + hw/max(8,d)*.5` rad and range; vs vehicles only if ap >= .85*arm; moving .36 / still .6; every 14th burst +3.4 s.

**Gun shot**:
```
sk = (1.5-.5op) * (optics broken 1.45) * (no commander 1.12)
sd = sk * [ cw:  moving ? [.016,.012,.0085,.0068][stab] : .0062, * fc, * (night&&nv<2 ? 1.3 : 1)
            w2:  moving ? .016 : .0062
            both: * same target & still ? max(.45, 1-.2*n) : 1      (n = consecutive shots on it)
            w1:  moving ? .028 : .011 ]
azimuth A = dir + tri*sd*.6 ; range D = d + tri*d*sd*1.6 ; muzzle 1.7 m ahead of pivot
flight T = D/(w2+: v*.62 ; w1: v) ; ballistic arc g=9.8 to aim point height +1.2 m (veh) or +.1 (else)
reload tm = c*(.9+.3r)*(moving ? (stab>1?1.1:1.35):1)*(loader lq ? 1.35-.35lq : 1.85)      (no loader seat -> lq=1)
```
No target lead: shells aim at the present position. Round choice vs vehicle: HEAT if `ht` and pierce(HEAT) > pierce(AP)+.04 (`rnd_` MS:46) -> `{ap:[ht,1e9],R3,kg<=3,kp.4}`; else AP `{ap,R1.4,kg.4,kp.3}`; other targets HE `{R,kp,kg}` of the gun.

---
## 4. Projectile vs vehicle

### 4.1 Collision (SI:279-284)
Sub-step length <=1.5 m. Vehicle hit when the point is inside the outer rectangle (+.1 m) and below `ground + hgt`, more than 5 m from the muzzle. Own-side vehicles: direct shells pass through, lobbed ones hit. Woods stop shells below +10 m with p .012 (lob .018) per sub-step.

### 4.2 Shell dispatch (VS:55-58)
```
vehShell: ap is array -> vehPen
  blast first: kg>30 full boom else boom with kg<=2.9 (no building damage)
  shrapnel: open top -> each man .35*op chance hitOpen ; else 12%: near_(kg8,R5,d0)
  equivalent penetration of HE: scalar ap (w1 tank guns) | w2+ target: lob ? 2.2kg : 9+2.6kg | w1 target: lob ? 2.6kg : kg>4 ? 42*exp(-d/1500) : 6
  scalar ap and kg<1 (37 mm) -> hitAP(ca37,bu4) ; else hitHE(kg, ap, top point if lob)
vehPen: p = p0*exp(-d/D)*(.92+.16r) ; heat = D>1e8 ; plunging (top) if lob and -vy > .5*horizontal speed
  small external boom kg<=1.4,R<=3 ; AP filler rays bu = !heat && ca>=45 && shooter is a vehicle ? round(3+ca/14) : 0 ; hitAP
```
Small arms (SI:206): weapon with `ap`: `hitAP(pen = ap*exp(-d/900), ca = dm>11 ? 20 : 13)`; others only hurt open-topped crews: p `.05*op*nb*exp(-d/170)`.
`beam` on vehicle (SI:270) per round: with ap: `A=arm[face]*(.85+.4r)`, 50% and `ap*exp(-d/900) > .8A` -> hitAP(ca = ap>25 ? 20 : 13, bu 1 if ap>25); without ap: arm<9 and r<.05 -> hitAP(9.5 mm, ca 8); plus hitOpen `.05*op*exp(-d/220)`. Note autocannon calibre is always treated as 20 mm, never "big".

### 4.3 `trace` (DM:66-69): where it lands
Ray (direction in hull frame) vs boxes: upper hull (+-halfW, yt..y1), lower hull (+-ti, y0..yt), both tracks (y .03..top; wheeled: ti..halfW, .03-.9, z0+.2..z1-.2), rotated turrets. Nearest entry wins. Result `{E entry point, D direction, z 'h'|'t'|'k', s index/side, f 0 front 1 side 2 rear 3 top/bottom, cs = abs(D.n)}`.
**The impact point is re-rolled, not taken from the shell**: lateral `tri*w*.95` (w = projected half width), height `hgt*(.10+.86*mean(3r))`, up to 4 tries, top faces rejected. Only plunging hits use the true x,z.
**PORT**: use the real impact point and real direction; then dispersion must reproduce the same hit distribution (centre-weighted height, mean .53 hgt).

### 4.4 `thick` (DM:71)
`base = f==3 ? .45*arm.rear : track ? 1.05*arm.side : arm[f]` (ah for HEAT); `A = base*(.90+.24r)/max(.28,cs)^.85`. Penetrates when `pen > A`.

### 4.5 `punch`: inside effects (DM:73-79), en = residual fraction 0..1, `big = ca>=37`
```
rays: main: direction jitter .22, length HEAT .8+2.6en | KE .5+4.6en
      spall n = round(clamp(ca/12*(.6+en)*(heat ? (cw&&ca<100 ? .42 : .7) : 1), ca>=12?2:1, 12) + 5*ov), jitter 1.15, length 2.3
      filler burst bu rays, isotropic, length 2.0, from .5-1.1 m inside
crew = vertical cylinder radius main .24+.0008ca | spall .22, y -.05..+.98 above seat
order hits along the ray by distance:
 crew: spall 45% harmless; else hitCrew(dead p = main big .80, main small .55, spall .26 ; otherwise wounded, wounded again 40% dies)
       main ray continues (-.3 m), spall ray stops
 components (ring ignored; fuel and ammo ignored if abs x<.42 ti):     main big        main small   spall
   amm: detonate flag                                                  .66 (sm .48)    .12          .12
   fuel: fire                                                          .62 (sm*.38)    .14          .09
   eng: dead | damaged ; fire                                          .62(sm .38)|rest ; .45(sm*.38)   .28|rest ; .07   10% damaged
   trn: dead | damaged                                                 .55(sm .35)|rest   .15|0     -
 main ray loses 1.1 m per component, spall ray stops.     sm = target cw && heat && ca<100
turret hit by big: ring jam .20, gun knocked out .13 ; casemate (no turret) front hit: gun out .14
```

### 4.6 `hitAP` (DM:87-92)
```
track zone first: p(break) = big .30+.004ca | ca>=20 .10 | .02 ; severity 2 with (big&&.8) or (wheel&&.35) else 1 ; then A += big?6:4
ok = pen>A ; stun += big ? .012ca (cap 3 s) : .15 (cap 1.2)
ok: pen counter += big 1 | ca>=12 .2 | .1 ; ov = heat&&ca>=100 ? clamp(1.15-A/80,0,1) : 0
    punch(en=clamp((pen-A)/pen,.03,1)) ; passengers: cargoPen ; big && no fire: fire p .15 (cw small HEAT .07) + .22ov
not ok: big turret hit ring jam .03+.0005ca ; front gun out .035 ; optics .06
```
### 4.7 `hitHE` (DM:94-99)
`A = thick*(track 1.2)`, ok = pen>A; stun += .4+.1kg (cap 5). ok: pen counter +1, punch(en .5, ca 40+2kg, bu clamp(7+1.1kg,8,34)) + cargoPen(40+3kg). Not ok and kg>12: each man (kg-8)*.0045 hit, 25% of those dead. Externals: tracks near side low `.16+.03kg`, near high `.03+.01kg`, far `.02+.006kg` (wheels *1.2), severity 2 if kg>5 or 50%; optics .05+.012kg; turret ring .011kg; front gun .009kg; engine from its own end .02kg (then 20% fire).
### 4.8 `near_` near miss (DM:101-106), called by every boom with `d = max(0, dist - .6wid) < max(2.4,.35R)` for enemy vehicles
`k = max(0,1-d/max(2.6,.45R)); q = kg*k` (hand grenade kg 1.2); stun += .05q (cap 4); track p min(.75,.013q*(wheel 1.5)); fragments `ap=(5+2.1kg^.55)k` vs `.85*arm.side` (fully open: rear): n = round(clamp((ap/A-1)*3+.05kg,1,9)) fragments -> trace+punch(en .35, ca 12); open top: each man `op*(air burst .8 : .45)*k*min(1,(grenade .35 : .25)+.05kg)`, 50% dead; kg>90 and d<1.2+.42kg^.4 and r<.85k: overturned: 70% of crew hit (75% dead), both tracks off, gun out, bail p .95.
### 4.9 Fire weapons `burnHit` (DM:108): each man .05op+.012 (50% dead), engine fire p*(1+op), p=.10 per flamethrower burst / napalm cell.
### 4.10 `hitOpen` (DM:110): one random exposed man (driver only if op>=1), 55% dead else wounded.

### 4.11 Consequences `after` (DM:112-119)
1. eng 2 or trn 2 -> immobile. 2. ammo hit with `blow`: only the main gun is lost. Otherwise 26% **catastrophic**: 93% of crew die, vehDie('amm'), else fire 'amm'. 3. New fire: `out = t + (amm .8 : 1.6) + 2.2r`. 4. Refill seats, update condition. 5. No crew left -> vehDie('fire'|'crew').
6. Bail-out roll (once per hit): `lost=1-n/N`
`p = ok&&big ? (sm .06:.24) + (sm .12:.20)*max(0,pen-1) + .55lost + (imm .14) + (no gun .22) : (someone died ? .55lost^1.4 + (imm .12):0) + (ok ? .05pen : 0)`; last man of a crew >2: >=.9; overturned .95. If r<p: `out = t+1.2+2.5r`.

### 4.12 Crew tasks
Seat refill (DM:52): seats in priority order; take the living man from the least important seat (prefers same compartment); ready after 5 s (9 s when moving hull<->turret) + 5r. Seats without weapon/loader/driver/commander duty and seats of dead weapons are skipped.
`crewStep` DM:121-126: engine fire is extinguished once with p .22 (engine dead). At `out`: burning -> each man dies .20 (amm) / .09 (*1.8 wounded), then vehDie; else abandoned ('out').
Every **1.5 s**: hopeless counter `abn += .5` if (all weapons dead and (immobile or <2 men)) or (1 man left of >2) or (engine/trn dead, enemy visible <70 m, pen>=1); leaves when abn>6 (no weapons, about 20 s) or >14 (about 44 s).
Track repair: needs not hit for 12 s, no visible enemy <140 m, >=2 men; `rep += .5*(>3 men 1.25)` per 1.5 s until 85 tracks / 60 wheels (*1.8 if both) -> about 255 s / 180 s real time, 204 / 144 s with 4+ men. Buttoned `but` if visible non-vehicle enemy <150 m, hit <14 s or pinged <10 s ago (visual, commander only).
Condition for UI: `hp = V.hp*clamp(.10+.42 crew + .22 mobility + .26 guns, .05, 1)`.

### 4.13 Death, wreck, cook-off (VS:60-64)
`vehDie(why amm|fire|crew|out)`: passengers killed fraction amm .92, fire .34, abandoned .04, else .22; survivors spill out; crew bails unless amm. Burning if fire/amm, or 25% when killed otherwise. Wreck `{x,z,a,w,l,h,vk,kind,fire until t+90+120r,ab,wp angles,pt,ko,hol,soot,tb turret blown,why,cook,cal}` becomes nav obstacle and cover. Delayed cook-off: why fire, cal>=37, 38%: after 5+40r s. Cook-off: visual boom kg9; 30% of infantry within 6 m die; turret tossed. Friendly infantry within 70 m: morale 'tankl' 4.

### 4.14 Bailed crew `bo[]` (DM:128-134)
Out of side/rear hatches one by one at `.4 + n*(.55+.5r)` s; run to own rear 70-140 m (path class 0) at 3.5+.5rn m/s, wounded 2.1; states s: -1 waiting, 0 running, 1 crouching (arrived / 45 s / blocked 6 s), 2/3 dead. Each 1 s every eligible enemy unit <200 m with LOS: p `.022*exp(-d/75)*(mg 2.2)*(crouching .35)*(shooter in the open and d>=120 ? .7)`. Blast: `kp*(1-d/R)` within R*1.1.
Rear direction `back0()` is computed for side 0 vs the rest: replace with a per-faction home vector.

---
## 5. Guided missiles (w3_msl.js)

Missile state `{k,M,u shooter,i man|-1,p0 aircraft,wi weapon, x,y,z,h yaw,el pitch,v,t, e ground target|p air target, ax,ay,az aim, ex,ey offset, lost,wild,past,ok,ft, hit, dk[3]}`.
Launch (MS:8): `v = .35*M.v` (ir/cmd) or .45; dud if r<=f, goes wild at .4+2.2r s; `ac = (1+.012 sup)/k.acc`.
Ground: `ex = g3*sg*ac*(mclos 1+.6*min(1,targetSpeed/4))`, `ey = g3*sg*.72*ac`.
Air: **result decided at launch**: `pk = M.pk[jet]*(1-.35(d/r1)^2)*(ir: asp ? .55+.55max(0,as) : .80+.25as)/(1+.01sup)`, as = cos(target heading - line of sight) (1 = tail chase); target on the ground *.45 (ir) / .8; helicopter with `fl` ir *.8; flares (6 planes/helis after arming, default 5): spend one, *.25 (asp) / *.48.
Step (MS:14-18): `run=r1/v`; until 1.05run: v += (M.v-v)*rate, rate 1.9/s ground, 2.6/s air; then drag v -= .22v/s. Sub-step 1.6 m with mslTouch: ground, enemy vehicles (own side only after 60 m), buildings, trees p .010 below +9 m. Ground impact spawns a shell with `ap [pen,1e9]`, speed<=220, `lob` if `top` (hits roof armour). Lifetime 1.7run+2.5 s, abs coord <1000.
Guidance (MS:22-26):
- validity `mOk`: aircraft alive; vehicle weapon and operator alive; team ok, man alive, `sup < 46 mclos / 72`.
- all but fnf: every .3 s check mOk && shooter vehicle speed<.6 && LOS from launch point (heli: current position) to target +1.6 m. Lost time limit mclos .7, saclos 1.1, las 2.4 s -> wild; >.25 s nose drops .05 rad/s.
- mclos: OU noise on ex,ey, theta .55/s, sigma `sg*(1+.014sup)`, factors .8/.55.
- terminal `d<min(14,.05 d0)` or passed: fly straight, dive .12 rad/s.
- vertical: top attack loft `clamp((d-70)*.16,0,85)`, else `clamp((d-60)*.012,0,2.2)`; launch climb during first 1.5 s; terrain look-ahead 16 and 34 m (+1.1 m).
- turn rate .8 (mclos) / 1.25 rad/s, pitch same.
Air target (MS:27-29): lead by d/max(80,v), turn 2.6 rad/s; `cmd` needs operator every .3 s; if !hit aim offset `dk` (+-24,-14..-30,+-24) inside 240 m and goes wild near; if hit and d<v*DT*1.05+2.5: `airHurt(d*(.75+.5r), from missile, ca22, n6, fl)`. Miss explodes (visual).

Launchers:
| user | rules |
|---|---|
| ATGM team `shootM` MS:41 | range r0..1.02 r1, LOS 1.2 m -> 1.6 m, reload `k.reload*(.9+.25r)` (mclos 15, else 11), 6 rounds, waits while its missile flies (not las) |
| vehicle `vehMsl` MS:42-44 | needs speed<.6 (still: <.25); every .6 s pick veh with pierce>=.2, score `60+60pk-.03d+(ordered 90)+(current 20)`; not if own gun (d<.8r) pierce>.6; slews turret 0 at .8 rad/s, fires at error<.06; moving >.4 m/s during flight loses it |
| infantry `launchM` MS:47 | only vehicles, one missile in the air per man |
| MANPADS `aamStep` MS:34 | every .5 s, sup<=58, `aan|5` rounds, elevation ratio >=.05 (ir), lock 1.4+1.8r s, per-man reload `ml`, unit gap .35c |
| SAM vehicle `vehSam` MS:39 | 8 rounds, slew .9 rad/s, stationary (<.5), interval 5.5 s, reload 45 s stationary |
| towed AA `aagStep` MS:36 | data `k.fa{r,l,p,c,n,sh,d,ca}`, lead d/820, slew 1.15*(.4+.2*min(3,crew)), burst p `p*exp(-d/l)*(big 1.5)*(heli 1.25)*(1-.006sup)`, every 12th burst +3.2 s |
`skyTgt` MS:32: nearest enemy aircraft in range, height <=420, score d+90 if leaving, -120 current, +320 per missile already on it, LOS needed.
Also here: AGS `rakeG` MS:49 (scatter `(2+.02d)(1.5-.2adj)(1+.008sup)`, T d/62), rocket salvo 12 tubes `salvo` MS:50 (interval .42-.54 s, spread .05, T 2.4+.0036d).

---
## 6. Anti-aircraft fire

**AA vehicle `vehAA`** AI:73-76: re-target .6 s; height<=345, d<=1.15r; cw needs LOS below 70 m or vs heli; score d -90 current +70 leaving. Lead time d/760. Slew (.75+.75op) rad/s, elevation .8 of it, -.05..1.45 rad. Fires at error<.10: `tm = c*(.9+.2r)/(.5+.5op)`, every 11th burst +1.7 (loader) / 3.6 s. Hit `p*exp(-d/l)*(.4+.6op)*(moving .6)*(big 1.5)`, damage `d0+r*d1`, ca = aa.ca | sh?20:13.
**88 mm (`k.aa`)** AI:71: slant 60-1000 m, every 3.2-4.2 s, p `.24*exp(-d/900)`, damage 14+22r as flak (isotropic, 6 fragments, ca 20).
**MG / LMG / rifles vs planes** (each aircraft every .5 s, height<=345): MG (or squad LMG *.33), stationary, 50% chance to try, d<=520: `.036*exp(-d/230)`; rifle squads d<230: `.0011*n*exp(-d/150)`; *1.7 big, *1.1 bomber; damage 2+6r.
**vs helicopters `flakH`** HE:90-93, every .5 s, d<=720: speed factor `sl = landed 1.25 | clamp(1.15-.75*sp/v,.4,1.15)`, big 1.5. Vehicle roof MG (h>1 and mounted high, d<=560, 55%): `.13*op*exp(-d/260)*sl`, dmg 3+5r or 7+8r (ap>=20). MG d<700 / LMG(.36) d<430, 60%: `.16*mg*exp(-d/250)*sl`, 3+5r or 6+8r. Rifles d<330: `.0042*n*exp(-d/150)*sl`, 2+5r. RPG at a heli below 30 m, <5 m/s, 12-150 m: 10% per man -> real rocket (`rpgAir`, leads target, sd*1.5). Units busy with a closer ground target skip 70%.
`helBall` HE:96: any enemy shell/rocket inside local box abs x<1.7, abs z<.42len, y -.2..4.4: damage (ca>=60 or kg>2 ? 30 : 16)+14r. `helBlast`: radius max(5,1.1R), p 1.15-d/r, damage min(34,4+1.6kg)*(1-.7d/r).

---
## 7. Fixed-wing aircraft (w1_air.js)

### 7.1 Unit state machine `u.as`
`ready` -(call/attack/bomb/cap)-> `in` -(all planes left or lost)-> `rearm` (rearm s *1.35 if one is <50% hp, *(.92+.16r)) -> `ready`; no planes left -> `gone`. Off-map while not `in`. Plane phase `ph`: app, run, ext, cap, out. `mis {x,z,dir,t,e target id,cap,st,cw,al}`.
Call (AI:22-25): coordinates clamp 585; default direction h (0 or PI from side) + clamp(-x/900,+-.35); level bombers with direction pointing home flip 180 deg. hv aiming error for the whole stick: along g*62, across g*34, g=(r+r+r-1.5). While on CAP an order re-targets the flight in the air. Units entering within 9 s of each other are spaced 150 m back, +14 m up.
Entry: fighters 900 m behind (y 190), bombers 1000 (ALT+25, low +105), hv 1250, dive 330 m high; spawn must be on the own half side (abs z>=620) else moved to home edge. Level bombers: `entry()` AI:18 samples start poses on the home edge and side edges and takes the cheapest Dubins path (R = v/(.8 turn)) to the initial point `REL+LEAD` before the target; `REL = max(.96v*sqrt(2ALT/9.8)+STK/2, rockets 330)`, `LEAD = 90+.9v`.
Check: lan RAD 500 m, REL 735.6 m, LEAD 147.6 m. Exit: heading to z=+-1050, removed at abs z>900 toward home or 150 s.

### 7.2 Flight model `steerP(tx,ty,tz,k,dive)` AI:34
```
k *= kt (handling damage) ; *.25 while nobody has the stick
e = bearing error ; w = clamp(1.6e, +-turn*k) ; h += w*DT ; bank -> clamp(1.05w/turn,+-1.15) at 1.5 rad/s
g = max(ground here, ground 60 m ahead) ; pitch target = clamp(atan2(max(ty,g+24)-y, max(30,dist)), dive?-1.32:-.62, w2?.42:.30)
pitch rate dive 1.5 | w2 .75 | w1 .55 rad/s ; if y<g+(w2 34:22) and pitch<.12: pitch += (w2 1.7:.9)*DT
v -> D.v*kv*(1-.35 pitch) at 6 m/s^2 ; integrate
```
Friendly separation `airGap`: within .62*(span+span'), up to 13 m/s sideways, 9 up/down.
Retire (`out`) if `bad` or hp<.38 max.

### 7.3 Air combat (AI:38-39)
Fighters with ammo look for enemy aircraft within 460 m (CAP: anyone within 560 m of the station, prefers unassigned, stops chasing beyond 900 m). Aim point: lead T = d/420 *.8. Shoot when d<170 and abs e<.16: per second `(.7*min(4,gun)+.15)*exp(-d/130)*aspect`, aspect by cos(heading difference): >.8 1, >.3 .45, >-.6 .16, head-on .3. Damage cw 6+8r (ca20), w2 3+5r (ca14), w1 (ca8). Victim breaks (60%, at most every 3 s) for 1.6-3.2 s: hard turn, -25 m. Without CAP a plane dogfights at most 45 s per sortie.
Rear gunners of bombers every .5 s, d<170, target in rear half: `(hv .02+.012gun | big .075 | .03+.007gun)*gunnersAlive*exp(-d/110)`, 3+5r.
CAP: leader flies an ellipse 235x180 m at +235 m, wingmen slot 1.9 span / 2.2 len; lasts 200 s on station or until guns empty.
AAM `airAAM` AI:59 each .5 s: range r0...85r1, cone .5 rad (asp .24 and as>=.35), one missile per target, 7-11 s between shots. AGM `airAGM` AI:61: vehicles <=900 m, cone .3, within 190 m of mission point, LOS, score prefers ordered (-600), AA (-300); 4.5 s.

### 7.4 Attack profiles
- **Dive bomber** AI:46: cruise +330 m to over target; roll in when d<max(60,.42h+.9v); per-pilot aim error tri*20 m; corrects with predicted impact below 250 m; v up to 1.25D.v; releases everything below 118 m, then out.
- **Level bomber** AI:47-52: leader follows Dubins line, formation offsets 1.9 span*.8; aligned (abs lateral<16 m, abs heading<.09) -> run; if off (26 m or .13 rad) before first bomb: go around alone. Releases from `along < fallD + STK/2`, spacing STK/(n-1); b2 bombs interleaved. low types also strafe 110 m ahead (w1 60) and fire rockets 330..70 m.
- **Fighter / attack** AI:54-56: F = w2 1.55 : 1. app: pick target within 75 m of mission point (ordered -80, vehicles +40), first pass via an initial point; run when d<330F and aligned .22: aim slides from -34 m to +34 m through the target; rockets 300..90 m (abs e<.2); guns 285F..45F (abs e<.35); bombs one per .16 s when d<fallD+5; break off at 95 (w1 38) m; ext climbs to +120 until 620 (390) m; max 4 (5) passes or empty.
### 7.5 Weapons effects
`fallD` AI:64 = cos p*v*.96*(vy+sqrt(vy^2+19.6H))/9.8.
Strafe AI:66 per .1 s: aim jitter +-2.5 m (6.5 under AA fire <1.6 s ago). Men within 5 m: `.030*gun*[1,.8,.75][stance]*(pillbox/house .05 | trench .42)*(woods .5)`; vehicles: open top `.007*op*gun` hitOpen, else p .03 (.11 if ca>=30) hitAP(pen sap|17|9, ca|20|8, steep). Suppression 4.2*min(4,gun).
Rocket AI:68: one rocket every .16 s, alternating left/right wing, scatter tri*.045d, V 230, `R=3kg^.4, kp.7, ap [kg>20?90:45, HEAT]`, lob.
Bomb AI:69: `R=3.1kg^.40, kp .8`, inherits .96v, random +-2.4 m/s (*3 under AA). Napalm: replaces with kg9 R6 + `napalm` SI:296: 13 fire cells along 36 m x 11 m, r 3.4 m, burning 9-18 s, 34% kill in 3.6 m (indoors *.45), burnHit on vehicles, suppression 46.

---
## 8. Aircraft component damage (w1_adm.js, not in the task list but indispensable)

`airHurt(i, d, by, {from, ca, n, fl})` AD:30: splits `d` over n rays (d<9: 3-5, else 3; explicit n). Direction from shooter +-1 m jitter or isotropic (`fl`). Each ray `airShot` AD:34-48:
1. Zone by projected area: 0 fuselage, 1 left wing(+x), 2 right wing, 3 tail, 4 main rotor (heli: `.55 + .05*ay*rr^2`). Random point in the zone.
2. Budget `hp = D.hp*KK`; `KK = heli .62 | hv .23 | hp>60 .38 | w2 1.8 (bombers *.93) | cw .46/.38 | w1 2.6` evaluated **in that order** (so cw fighters get 1.8; the cw branch is never reached). `st = ca>=18 ? 1 : .62`; `wk = cw|heli|hv|hp>60 ? 1 : 2.6`; `arm = ca>=18 ? 1 : 1-plt`; `sz = min(1.4,.6+d/7)*(big|hv .7)*(cw 1 | w2 .6 | w1 .36)`.
3. Structure: wing `d/(1.45hp)*(1.25-.6*x/halfspan)*st*wk`; tail `d/(1.45hp)*st*wk`; heli tail rotor `d/(.26hp)*(near rotor 1 : .35)*st`; main rotor `d/(.42hp)*st`; fuselage `d/(2.4hp)*st`.
4. Ray passing (zones 0-2): crew within .22 (w2+) / .17 (w1): hit p (ca>=18 .88 : .66)*arm, dead .72 : .42 (already wounded: a further .6 chance), the ray then keeps .65 : .2 of its effect; engine within er 85%: `+= d/(hp*.17*2/(1+nEng))*arm*(jet 1.1)`, fire p (.17:.10)*(jet 1.2)*sz; tank within r: leak `+= d/(.24hp)*(w2 .7)*arm`, fire p (.36:.17)*(w2 .85 : 1.15)*(heli .6)*arm*sz. Passengers 50% cargoHit.
5. Any budget >=1 -> `airKill(why)`: wing, tail, fuse (heli: trot), trot, rot, all engines: glide (heli auto, burning: fire); pilot dead without co-pilot: pilot. Co-pilot takes over in 2.2-3.7 s (no control meanwhile).

`dmSum` AD:28: hp fraction `1-(.62 max wing+.40 tail+.42 fuse+.55 eng+.30 leak+.62 rotor+.55 tailrotor+.35 crew)`, `kt = 1-.35wing-.45tail-(wounded pilot .25)` (min .35), `kv = 1-(multi .55 : single .4)*eng` (min .45), `bad` thresholds wing/tail>.6, fuse>.7, engine dead, leak>.6, wounded pilot, fire, rotor>.55, tail rotor>.6, hp<.38.
Fire AD:51-53: lasts 4-12 s; extinguished with p engine .42 (w2+) / .18, fuel .10 after 2.5-5 s (engine dead); at the end 30% boom, 20% wing loss (planes), 50% fire crash. Leak>.5 grows .012 per 5 s; beyond 1.25 5% engine stop.
`mk` bitmask of missing parts: 1 left wing, 2 right, 4 tail, 8 main rotor, 16 tail rotor.
Fall models `airFall` AD:62-71: glide (v .62/.66, sink .12v+1.5, belly slide decel 9-12 m/s^2, survivable), auto (-8.5 then -3.2 m/s below 9 m), trot (yaw spin to 7 rad/s, -9.5 m/s), pilot/fire (nose drops, bank to 1.25), others ballistic with drag vt 80 / 95 big / 48 heli and tumbling W.
Escape AD:59 (each living man rolls once; default `pc` when absent: jet 2, heli 0, w2 1, w1 0): `pc` 2 eject p .82 (alt>25; else .2; boom *.35), 1 parachute alt>=55: min(.72,.30+alt/900)*(wing/fuse .6, boom .2), 0 none; not in 'glide'. Canopy vt 5.6 m/s, wind (1.4,.6), landed men become `bo`.
Crash `airHit` AD:73: boom kg 22 (bombs aboard) / 6 / 3, wreck with `air:1`, survivors: ok landing .93, heli .28, plane .04. Rearm repairs damage to 35%, engines 30%, crew replaced (`dmFix`).

---
## 9. Helicopters (w3_heli.js)

Always on the map (start landed), unit `as in|rearm|gone`; job `u.hj.t`: gnd, hov{x,z,dir}, land{lz[],dir,un unload,nxt,em}, atk{e | x,z,sp:1,T}, orb{e}. Cruise height 26 (atk) / 44. Ammo: nose gun 28 bursts (nb>5) else 30, rockets, missiles, 6 flares. Rearm 75 s (*1.4 hurt) off-map at z=home*735, returns to `bk|bs`.
**helTo** HE:48-56: accel A = (big 2.5 : 3.6)*kt; wanted speed min(vm*kv, sqrt(1.24*A*d)); separation (rr+rr')*1.5 up to 9 m/s; yaw rate turn*(fast .7 : .95), yaw accel 1.6; pitch `clamp(-fa/9.8*.95 - .13*fs/v, -.42,.36)` at .7 rad/s; bank `sa/9.8*1.05 + yawrate*fs*.028` +-.55; terrain look-ahead 0/22/48/85 m (+11 woods, building h+3, +4); vertical `clamp(.62*err, -min(7.5,.55+.34h), big 6.5 : 8)`, accel 4.6/4.2.
Take-off when rotor rpm>.97 (spool .14/s) and ramp<.55; land when d<3.4, h<.16, v<2.2. Landing zone search `helZone` HE:17: 330 spiral samples, radius rr+.8 (big +3.2), no woods/water/14, no building, wreck, tree; slope <=.34r; spacing 2.25r between ships.
Orders: move (transport: land and unload; `hov` hover), attack (atk or rockets -> atk, else orbit R125 at 40 m), bomb (area 40 s), land, unload, lift, pick, home, halt.
**Attack** HE:74-80: `run` types: app (46 m) -> run (d<620, aligned .2; height 24+.055*(d-150)) -> brk at 150 m to a point 560 m out -> app. Hover types: stand-off R = ATGM vs veh clamp(.62 r1, 1.25 r0, 930); nose gun with HE 520, other 340; height `pop` 12-68 m (raised 4.5 per .5 s without LOS, lowered .8 with); hit within 1.2 s -> sidestep 62 m (every 7 s).
Weapons `helShoot`: missile abs e<.3, speed<9 (run any), pierce>.25, LOS, reload las 6 / mclos 13 / 8.5 s; rockets 95-470 m, abs e<.13, soft targets (arm.side<45), no friend within 30 m, 8 then 3.2 s pause.
Door guns: arc 1.12, 470 m, burst 5 at p .052*(>14 m/s .6 : .95), L220, 1.25 s*(.8+.5r). Nose gun: arc H.h, `beam(nb, p*(fast .8), L 420 (cn) / 240, ap)` + two HE R 2.6 bursts if `R`; vs other helis `.34*exp(-d/330)*(fast .7)`, damage 16+12r (cn) / 5+6r.
Heli sight `helSee` HE:71: day 1500 m (vehicles 1450, others 900*cn), night [.5,.8,1.3,2.3][nv]*S.
Damaged (`bad`): with passengers emergency landing nearby and unload, else fly home. Losing height etc. see section 8.

---
## 10. Boarding, riding, dismounting (w3_car.js)

Who rides: inf, gen, and light art teams (mg, mo, msl, ags; not horse drawn, not aag). `capOf` = V.cap or A.cap. Fits: seated+boarding+n <= cap, or empty carrier and n <= cap+3.
Doors: tracked rear `[0,-len/2-.75]`; wheeled sides `[+-(wid/2+.65), .1]`; helicopters table `EXIT`; ramp ships `RAMP` need rm>.8 (speed .55/s).
Board: carrier stops (or drives to them with `pick`), heli lands near (`helPick`, rr+9 m); men run 2.9 m/s, queue spacing .72 m, enter at <.75 m, one per door every .42 s (big .24)*(.8+.4r); ready when speed<.25 or landed. All in -> `inV`. In carrier: suppression -5/s, morale +.6/s up to cap; not targetable.
Dismount: one per door same interval; then follow-up order `nxt` or scatter to cover (12 m, heli 21 m).
Orders to a riding unit (`rideCmd`): vehicle stops and unloads first; heli flies: lands near destination (150 m short if attack).
Casualties: `cargoPen` 22% none; expected m = HEAT ca/85 | ca>=37 1.9 | >=20 .9 | .45. `cargoHit` (bullets into heli) .8 (ca>=18) / .6 one man. `spill` on destruction: fractions 4.13; heli crash .08 ok / .72 (`cargoCrash` CA:68 acts only when the unit has no aircraft left or consists of one); survivors suppression +34, morale 'cas' 9.
Initial loading (AI): `embark` instantly in deployment.

## 11. Horse teams for guns (w1_tow.js, limber.js)
w1/w2 types `TWW` (LI:20): `{h horses, f 2 abreast, v walk, r trot, lg}`, others `TW` (pre-1914; uses LIM methods in sim.js). Team: leader pulls along a breadcrumb path, pairs every 2.75 m, limber, hook .28, turn radius 4.2 m, accel 1.1/2. Works if horses >= ceil(.34h); pace clamp(.3+.85*alive/h,.4,1).
Hitch decision TW:22: path length > `clamp(34/(1/a-1/teamSpeed),48,95)` (a = push speed .85 lob / 1.05), no enemy within 75 m, sup<=60. `u.tw` 0 parked/pushing, 1 hitching (timeout 55 s, enemy <38 m aborts), 2 moving. Parks 20-44 m behind the gun preferring dead ground. Mud speed .62/.7/.8. Horses die from blast within 1.1R: `min(.85,1.1kp)*(1-d/(1.15R))`.

---
## 12. Infantry against vehicles (interface, SI:226-235)
- `tubeAT`: lateral tri*sd, range tri*1.3sd, `sd*(target>1 m/s 1.5)*(1+.01sup)/acc` (default .017), flight d/v, shell `{ap:[heat,1e9], ca: fst 95 | heat>200 85 | 75}`.
- `closeAT`: disposable launchers: d<F.r, pierce>.08, p per call .30 (<.6r) / .14; w2 铁拳 `fst` heat 200 v 52 up to 58 m, .34; anti-tank grenades `vt` within r, .4, thrown with scatter, `ap [pen,1e9], ca 80`; vt.r>40 = rifle grenade.
- Morale: 'tank' .8/s, friendly tank lost 'tankl' 4.
- Victory strength of a vehicle = cost*(.4+.6 hp/V.hp); counts as 5 men on objectives (SI:311-313).
- AI use of vehicles (G3, brief): APCs unload when enemy visible <250 m (<420 veh/gun) or hit; tanks (arm>=180) keep K=210 m from launcher infantry, lighter 320 m, reverse out; gunships avoid AA "heat"; transports land 90-320 m beside the objective.

---
## 13. Export from the browser (run in the console of the loaded game page, paths relative to the page: `await import('./js/x.js')`)

| What | Call | Shape / size |
|---|---|---|
| Vehicles | `w1_arms.js` `VEH` | 98 objects, ~60 kB JSON |
| Guns | `w2_arms.js` `GUN2` after `for(k in GUN2) (await import('./js/w1_vsim.js')).gof({g:k})` | 59, ~8 kB. w1 `GP` is not exported: copy 1.4 |
| Aircraft | `w1_arms.js` `AIR` | 92, ~25 kB |
| Missiles, launchers | `w3_arms.js` `MSL, FST`; `w1_arms.js` `ARM, HG, RG, BURST, AAV, crewKd` | 28 + tables, ~40 kB |
| Boxes | `w1_box.js` `BOX`; `air_box.js` `AB` | ~20 kB |
| Vehicle interior and crew | `w1_dmg.js` `LAY(k)` for k in VEH (contains `C` = CREW entry; set `s` may stay as string) | ~120 kB |
| Aircraft interior | `w1_adm.js` `LAYA(k,AIR[k])` for k in AIR (drop field `q`, equals AB[k]); `pltKd(kind,D)` | ~60 kB |
| Air constants | `w1_air.js` `REARM, rearm(D), ALT(D), STK(D), CAP`; `w3_heli.js` `CRZ(D), HREA` | small |
| Doors, door guns, ramps | `w3_car.js` `EXIT, DG, RAMP` | small |
| Horse teams | `limber.js` `TW, TWW, RIDE, SIDE` | small |
| Building-hit table | `ruin.js` `PH` ([kg, calibre m, v, filler kg, type]) after a WSim was created | small |
| Seats / hatches for visuals | `v_veh.js` `SV`; `w3_hel.js` `PAX, CRW, ROT, RMP, GEAR`; `w1_veh.js` `HT` (filled after building parts), `w2_veh.js` `gunAt(k,i), EX2(k)`; `w1_pln.js` `PROPS, rack(k)`; `w3_pln.js` `NOZ`; `w2_pln.js` `RKP` | small |
| Vehicle meshes | `w1_veh.js` `pose(k, I, {nat, ang:[]})` -> list `[partKey, matrix, trackPhase, mud]`; `part(partKey)` -> mesh | per part 1-60 k vertices; all vehicles x liveries: some 100 MB raw, bake once per quality |
| Aircraft meshes | `w1_pln.js` `pose(k,I,{run})`, `part(key)`; damage: `v_acut.js` `body(k,mask)`, `piece(k,bit)` bits 1,2,4 | same format |
Mesh object from `B.out()` (w1_geo.js:54): `{p Float32 xyz, n Int8x4 normal*127, c Float32x4 linear rgb + material id, u Float32x4 plate u,v,w,h (rivets), d Float32x4 decal u,v,radius,kind or track direction, i Uint16/32, nv}`. Material ids `M` w1_geo.js:5. Camouflage colours come from `camo(key)` (shader pattern), not from vertices. Segment count depends on quality `BQ.seg` (bevel.js): set it before building.

**Damage baseline for calibration** (very valuable, needs no scene):
```js
const {VEH}=await import('./js/w1_arms.js'),{DMGSIM}=await import('./js/w1_dmg.js');
const S=Object.assign({},DMGSIM,{t:0,tick:0,kills:[0,0],units:[],wrk:[],r:Math.random,say(){},w:{y:()=>0},vehDie(v,by,ab,why){v.n=0;v.why=why}});
const mk=k=>{const V=VEH[k],v={id:0,o:0,vk:k,V,k:{},n:1,side:1,x:0,z:0,dir:0,name:k,wp:V.w.map(w=>({w,ang:w.a,ko:0}))};S.crewInit(v);return v};
// front shot: d=[0,0,-1]; side: [-1,0,0]; rear: [0,0,1]
const v=mk('tig'),ok=S.hitAP(v,[0,0,-1],140,75,null,{bu:8}); // read v.pt, v.cr, v.fir, v.out, v.why
```
Run 2000 shots per (gun, target, range, face) and store P(pen), mean dead, P(catastrophic), P(fire), P(immobile), P(gun out), P(bail). The C# model must match within a few percent. (Snippet written from the code read; it has not been executed.)

## 14. Must be rewritten by hand
Everything in VEHSIM, DMGSIM, AIRSIM, AIRDM, MSLSIM, CAR, HELI, TOWW, Team, Dubins; visuals in v_veh.js / v_air.js (crew figures, hatches, bullet holes kinds 0 gouge 1 AP 2 HEAT 3 HE pen 4 HE scar, smoke, turret toss 1.5-2.1 s up to 3.2-7.4 m, detached aircraft pieces, parachutes). w2_mount.js, w2_aa.js, w2_bmb.js contain geometry only: bake.

---
## 15. PORT: mapping to the one physics model
1. **Plates.** Per vehicle generate plates from BOX: hull upper F/S/R, lower F/S/R, tracks, each turret F/S/R, roof and belly. Resistance `tKE=arm[f]`, `tHEAT=ah|arm`, roof/belly `.45*arm.rear`, tracks `1.05*side` outside the lower side. The axis-aligned box normal is the reference: do not add design slope again; keep the obliquity factor `1/max(.28,cos)^.85`. Any projectile (sling stone .. APFSDS) uses the same test pen > t.
2. **Penetration of table guns.** Keep `p0,D` as calibrated anchors. To drive it from speed: `pen = p0*(v/v0)^1.43`, drag `v = v0*exp(-x/(1.43*D))`. Small arms AP: D = 900. HEAT: constant, independent of speed. For projectiles without a table entry (round shot, bolts, arrows, lances, axes) use a De Marre / energy-density formula from the physics spec and add a minimum so that muscle weapons cannot pass 2-3 mm steel, but can hurt open-topped crews (`op`), hatches, engines of cloth aircraft, tyres, horses.
3. **Interior.** `LAY` seats, components and `punch` rays are already generic: input = entry point, direction, residual energy fraction, calibre, filler. Use for every projectile with `ca` and mass. Replace the `big = ca>=37` switch by a smooth function of residual energy but keep results at 13, 20, 37, 75, 120 mm.
4. **HE.** Overpressure and fragments: calibrate the equivalent penetration `9+2.6kg` (contact) and `5+2.1kg^.55` (fragments at zero distance). Black-powder shells: scale kg to TNT equivalent.
5. **Aircraft** as the same target type: zones as thin shells (skin), components as spheres; budget table KK/SH stays as structure strength. Use the true hit point on boxes instead of area-weighted choice. Old-era fire (volley, bows) reaches only what its ballistic height allows; web filters `height<=345`, rifle range 230 must be replaced by physics limits.
6. **Missiles**: keep guidance; replace predetermined `hit` by seeker noise + proximity fuse tuned to the same pk, or keep the roll (cheaper, exactly balanced).
7. **Dispersion**: lateral sigma of a tank gun = `.408*.6*sd*d` = .245 sd d (still, w2: 1.5 mrad); range sigma .653 sd d. If true muzzle velocity is used (web flies at .62 v) moving targets need lead; web has none, crossing targets are missed by geometry. Decide lead + error so hit rates stay equal.
8. **Collision body** from BOX and `wt`; ramming/trampling formula of the common body-collision model replaces runOver; keep the outcome "prone enemy .4 per s".
9. **Speeds** of aircraft and AA ranges are compressed to a 1200 m map. Keep them for balance, or enlarge the air box; do not mix real aircraft speed with these AA numbers.
10. Era switches (`w2`, `cw`, `sm`, `wk`, `sz`, WW1 HE rules) are target or shooter properties: attach them to the type data (e.g. spallLiner, dieselFuel, structureFactor, fuelSafety, opticsQuality), never to the scenario, otherwise cross-era fights break.
11. Vehicles in pre-industrial battles: classes `foeV`, `at` do not exist there; fear 'tank' needs a rule for all infantry, and target choice needs a "can I hurt it" test via `pierce` or `op`.

Suggested C# types: `VehicleType{Plate[] plates; Seat[] seats; Component[] comps; WeaponMount[] w; Mobility m; float mass; Flags}`; `VehicleState` SoA of ~200; `AircraftType{Shell[] zones; Component[]; Stores}`; `MissileType`; `DamageEvent{projectileType, pos, dir, vel, massLeft, shooter, faction}` queued per thread and resolved in id order for determinism (seed per tick + shooter id).

Regression numbers: pen k36 at 500 m = 145.3 mm; f34 at 500 m = 78.3 mm; pierce(k36 -> t34 front, 500) = 1; pierce(f34 -> tig front, 500) = 0; pierce(f34 -> tig side, 500) = .25; TOW `run` 6.98 s.

---
## 16. Two-side assumptions (must become N factions)
| Where | Assumption |
|---|---|
| DM:55, AD:55, SI kills | `this.kills[1-side]`, `kills` array of 2: credit the shooter's faction |
| VS:61, DM:113-117, AD, HE, CA, MS messages | `good: 1-side`: message audience |
| VS:63 | cook-off kills credited to `1-side`; AD:74 crash explosion owned by `1-side` (spares nobody correctly in FFA): use a neutral owner that harms everyone |
| CA:63,65,67 | passenger deaths fallback credit `1-side` |
| DM:129, AD:81 | `back0()` rear direction side 0 vs all others |
| AI:18,20,22-25,35,40; HE:38-39,57,60,78; TW:28; LI:95; SI:30 | `sides[side].home>0`: home edge is only +z or -z; entry, exit, rearm, retreat, flee, default attack direction. Needs a home edge point + direction per faction (2-8 around the map) |
| SI:96 | flares loop `[0,1]`, `flN` two timers |
| SI:36-37,72 (buildings) | `B.n[1-side]`, `B.tot[1-side]` |
| G3:10-40 | AI front line `zm`, `f = +-1` along z only |
| Objectives, victory, strength | arrays of 2 |
Enemy tests are `side !== u.side` everywhere in vehicle, air, missile code: already fine. Target choice does not balance between several enemies.

## 17. Pitfalls and quirks
1. Impact point on vehicles re-rolled (4.3); direct shells pass through friends. 2. Armour already slope-equivalent. 3. All autocannons count as 20 mm for damage. 4. `stun` only decays while vehGun runs (AA vehicles firing at the air stay stunned longer). 5. KK order (8.2) makes cw fighters use the w2 factor. 6. A crew member's `at` seat, `hd` map and `rd` time must stay consistent. 7. `PH` and `GUN2` are mutated at run time. 8. `tur:2` semantics. 9. `near_` never affects own-side vehicles and is also called for the vehicle that was hit directly. 10. Repair times are 3x longer than the constants suggest (gate 1.5 s). 11. Infantry inside carriers are not in the spatial hash results used for blasts (`any` skips `vin`), casualties only via cargo functions. 12. `VEH` keys and `ARM` keys overlap (`m16`, `m60`): separate namespaces. 13. Helicopter `alt` comment exists but height comes from CRZ. 14. Aircraft use 3-D distance for AA, but strafing and bombs aim on 2-D points.

## 18. Not read or unsure
Geometry modules w1_veh, w2_veh, w3_veh, w3_vehs, w1_pln, w2_pln, w3_pln, w3_hel only partly (interfaces); w2_bmb.js lines 41-78 (geometry); matrix layout of `M4` (w1_mat.js); mapping unit prefix -> `nat` livery key (w1_view.js); names of terrain codes 9,11,12,14,15; naval aircraft (nv_air.js, nv_airv.js) and naval AA; w1_ai.js only grepped; sound and UI. JSON sizes are estimates.
