# 千年战阵 - simulation core (pre-1914 land battle) - port spec

Source root `D:\Claude\Test1-main\game\js\`. `Lnnn` = `sim.js` line. Other files are named (`tac:77` = `tac.js` line 77, `big:`, `limber:`, `guns:`, `ruin:`, `land:`, `skirm:`, `wat:`, `data:`). Lines are long; one line often holds a whole function.
Everything below was read from source. Nothing was executed. Items marked **[derived]** are my arithmetic; **[advice]** are porting suggestions, not source facts.

Scope: `sim.js` (all), `tac.js` (all), `big.js`, `limber.js`, `ruin.js` where the core calls it, `wat.js` (scenario). AI (`ai.js`, `ai2.js`), post-1914 (`w1_*`), rendering and terrain generation are other subsystems.

Contents: 0 conventions - 1 enums/ground - 2 state - 3 tick order - 4 visibility - 5 formations - 6 commands/paths - 7 unit step - 8 soldier locomotion - 9 collision - 10 melee - 11 charge - 12 shooting - 13 重标枪 - 14 artillery - 15 casualties/morale/rout - 16 elephants/chariots - 17 limbering - 18 terrain rules - 19 buildings/forts - 20 victory/scenario - 21 KIND dictionary - 22 exports - 23 rewrite list - 24 two-side assumptions - 25 10→20 Hz - 26 mapping to universal physics - 27 pitfalls.

---
## 0. Conventions

| item | value |
|---|---|
| units | metres, seconds, radians; `DT=0.1` s (10 Hz, L5) |
| axes | x east, z south, y up (right-handed, same as Godot) |
| heading `dir` | 0 = +z (south), π = −z (north). forward `f=(sin d, cos d)`; lateral `l=(cos d, −sin d)` = the man's **left** |
| Godot yaw | `dir` equals `rotation.y` for a model whose front is +z (add π if front is −z) |
| slot → world (L52) | `x=u.x+c*a+s*b; z=u.z−s*a+c*b; dir=u.dir+p[2]` with `c=cos u.dir, s=sin u.dir`; `a` lateral(+left), `b` forward |
| playable | 1200×1200 (±600). Orders clamped x ±590, z ±600. Routers vanish beyond ±640 |
| wrap | to (−π, π] ; `clamp(x,a,b)` |
| side | 0 south (home z=+680), 1 north (home z=−680) |
| `hw`,`hd` | half frontage, half depth of the unit block |

RNG (L40) mulberry32, state `s` uint32 (seed, 0→1):
```
t = s += 0x6D2B79F5; t = imul(t ^ t>>>15, t|1); t ^= t + imul(t ^ t>>>7, t|61); return ((t ^ t>>>14)>>>0) / 2^32
```
One shared stream for everything: call order is part of the result. `tri() = r()+r()−1` (triangular, −1..1, sd ≈ .408). `ruin/skirm` tools use other small RNGs (not needed in sim).

---
## 1. Enumerations

**Soldier animation/action state `st`** (L6): idle0 march1 run2 ready3 aim4 fire5 reload6 guard7 melee8 kneel9 charge10 dead11 cheer12 push13 ram14 thr15; `20` = cavalry gallop while not charging; `99` = not on the map (not yet arrived, or fled).

**`alive`**: 0 dead/gone, 1 alive, 2 = mad elephant (not counted in `u.n`, hostile to all).

**Step mode `mo`** (L211): 0 stand; 1 walk/run along body heading (turns first, never strafes); 2 small step forward; 3 side step left (`dir+π/2`); 4 side step right; 5 step back.

**`u.state`**: `ok | rout | gone | wait`. **`u.form`**: `line | column | square | skirm | garrison | battery`. **`u.order.t`**: `hold | move | attack | bomb | garrison | rout`.

**Kill cause `how`**: `m` musket/rifle/MG bullet, `a` arrow/javelin/stone arriving, `x` melee (also elephant crew/tusk), `c` cannon ball/canister/shrapnel/burst/fire, `t` trampled/scythed, `k` forced (driver's chisel, wrecked scythe chariot).

**Morale ledger keys** (`dm(u,key,v)`): `cas` casualties, `gun`, `melee`, `tram`, `flank`, `rear`, `charge`, `sq` bounced off, `cav` cavalry near, `out` outnumbered, `rout` friend routed, `gen` general killed, `fire` (pilum stop, burning fort), `he` HE shell, `ele` horses fear elephants, `mad`, `guard`, `pru`, `ammo` (Waterloo script). UI only; the value itself is subtracted from `morale`.

**Ground code `gc`** (u8, 350×350 cells of 4 m, origin −700; tac:4) with speed factor TV (tac:7) and hit multiplier COV (tac:9):

| code | name | inf | skirm | cav | art | ele | chariot | COV |
|---|---|---|---|---|---|---|---|---|
|0|空地|1|1|1|1|1|1|1|
|1|树林|.74|.92|.5|.42|.72|.3|.58|
|2|灌木|.9|1|.84|.7|1|.6|.86|
|3|浅水|.5|.55|.55|.35|.75|.35|1|
|4|深水|0|0|0|0|0|0|1|
|5|沼泽|.5|.6|.34|.2|.4|.18|1|
|6|道路|1.06|1.06|1.05|1.3|1|1.15|1|
|7|桥|1|1|1|1|1|1|1|
|8|房屋|0|0|0|0|0|0|1|
|9|矮墙|.5|.7|.45|.25|.85|.15|.68|
|10|乱石坡|.66|.85|.42|.25|.5|.2|.72|
|11|院落|1|1|1|1|1|1|.9|
|12|冰面|.8|.85|.65|.6|.5|.5|1|
|13|水田|.68|.75|.5|.3|.7|.25|.95|
|14|疏林|.95|1|.8|.5|.95|.5|.8|
|15|工事|.3|.4|.15|.12|.5|.1|.5|

Column index `cls(u)` (tac:69): ele 4, chariot 5, art 3, horse 2, form skirm 1, else 0.

---
## 2. State

### 2.1 Per-soldier arrays (L26; tac:73). `N` = sum of scenario head counts; index range of unit = `[u.o, u.o+u.n0)`, fixed forever

| field | type | meaning |
|---|---|---|
| x,z / px,pz | f32 | position / position at previous tick (render interpolation) |
| dir / pdir | f32 | body heading / previous |
| v | f32 | speed along the step direction, m/s |
| alive | u8 | see §1 |
| un | i16 | unit id |
| slot | i32 | index in `u.slots` |
| st, t0 | u8, f32 | action state, time it began |
| tm | f32 | timer: aim/fire countdown, reload count-up, throw countdown |
| load | u8 | 1 = loaded (starts 1) |
| sw | f32 | melee swing cooldown (big: crew stab) |
| foe | i32 | nearest enemy soldier index or −1 |
| rnd | f32 | personal constant [0,1); `jx=rnd*97.31%1−.5`, `jz=rnd*41.93%1−.5` slot jitter; `pc=.93+.15*(rnd*17.77%1)` pace factor |
| fall | u8 | death animation 0/1/2 |
| spd | f32 | rout speed multiplier .82..1.18 |
| mo | u8 | step mode |
| wt | f32 | accumulated wish to shuffle |
| tw | f32 | accumulated wish to turn / "just turned" |
| ng | f32 | no-go timer (s) after a shuffle or jam |
| dl | f32 | time at which this man hears the current command |
| dg, dh | f32 | dodge until time, dodge heading |
| hp | f32 | big only: `k.hp*(.85+.3*rnd)`; `sw` starts `rnd*1.5` |
| mt, mh | f32 | mad elephant: start time, heading |
| bt, bh, bg | f32,f32,u8 | elephant: next attack time, hit moment, type (0 right,1 left,2 stomp) |
| bs | f32 | big: next missile release time |
| sd | u8 | seat on limbered gun: 0 none, 1 limber chest, 2 off-horse, 3 trail |
| bk, bx_, bz_ | f32 | stuck timer and reference position |
| vt, vk, vx, vz | i32,u8,f32,f32 | personal nav cache: valid until tick, detour?, waypoint |

### 2.2 Per-unit fields (L27 and scattered)

| field | init | meaning |
|---|---|---|
| id, side, kind, k, cls | | `k` = KIND record; cls `inf|cav|art|gen` |
| hs | cav, or gen without `walk` | mounted |
| pk, sp | `k.pike`, `k.spear` | |
| ha | cav && range && big≠ele | shoot-and-kite unit (becomes false when missiles run out) |
| big | `'ele'|'ch'|undefined` | |
| o, n0, n | | first soldier, initial, current count |
| x,z,dir | | anchor (centre) and front |
| form, files, ranks, slots, hw, hd | | `slots[i]=[a,b,relDir,rank]` |
| order | {t:'hold'} | |
| run, charge | false | |
| will | true | free fire on (UI toggle 自由开火) |
| volley, vol, volT | false,0,0 | volley mode toggle, volley being released, cooldown |
| morale | k.mor | |
| fat | 0 | fatigue 0..1 |
| ammo | 48 art / 60 | only artillery consumes it |
| darts | `jn*n` | thrown missiles left for whole unit |
| pila | `k.pil` | heavy javelin volleys left |
| spent | 0 | missile weapon gone → melee only |
| rds | n*13 only for units with scenario `w` and fort index 1 (拉海圣 garrison) | rounds |
| recent | 0 | recent loss %, decays ×.985/tick |
| fire, cd, shock | 0 | small timers; `shock` ×.97/tick (UI/AI only) |
| still | 9 | seconds since anchor last moved |
| dis | 0 | mean distance of men from slots (m, each capped at 8) = disorder |
| engaged | 0 | 1 while in contact, then −.7/s (big: up to 3) |
| tgt | null | fire target; `edge` 1 if only a corner is in the arc |
| canFire | | |
| seen | 9 | seconds since any enemy unit saw it; hidden when >4 (L102) |
| hid | 0 | if >0: only visible within this distance |
| gv, gc, gw, g0 | | terrain speed, dominant code, wood fraction, centre code |
| lastHit | −99 | time |
| shT | −99 | last shot time |
| speed | 0 | smoothed anchor speed |
| chargeT | 0 | s of charge bonus left |
| shocked | null | id of unit already shock-tested |
| kite, kT, kd | 0 | kite time left, next allowed, heading |
| want | | facing to hold when idle |
| tc, tn | | face() cooldown, command counter |
| sqT | | time square was ordered |
| sn | 0 | bola entanglement 0..1 |
| pin, pinN, pinU | | shields spoiled until t; number of throwers; last thrower |
| thT, thN, thW, thE | | throw drill left, next allowed, contact time while holding pila, target |
| scare | 0 | s of cavalry fright |
| gen/genN, genDead | | general within 115 m; own general killed |
| routT, rallied, fled | 0 | |
| mT | 0 | 0..30 s fight time of a sarissa block |
| thru | null | chariot run-through point [x,z,timeout] |
| sqz | null | {f,q,p}: narrowed for passage p; form/files to restore |
| path, ap | null | waypoints of move; cached attack path {x,z,t,P} |
| bc | [[x,z]] | breadcrumbs (≥5 m apart, ≤90) |
| yl | | [ordered x,z, given x,z] from room() |
| guns, gs, tw, twT, sp_ | | artillery, §14/§17 |
| ml, mt, mp | | ledger, trend |
| w, at, grp | | scenario extras |

Gun record: `{x,z,px,pz,dir,pdir, tm (s to next shot, init 4+8r), t0 last shot, crew, bt MG burst left, roll moving?, T team, hk hook time, rv trail speed}`. 6 men per gun: gun index = `(i−u.o)/6|0`.

### 2.3 Sim fields
`w` world, `sc` scenario, `t`, `tick`, `units`, `balls` (flying shells), `arr` (arrows: `[tHit, victim, shooter, unit]`), `ev` event queue, `forts[]`, `farm=forts[0]`, `near[id]=[{e,d,l}]` sorted by d, `kills[2]`, `hold`, `over`, `str[2]`, `fires[]`, hash `head[360²]`, `next[N]`, `own` (A* budget per tick).

---
## 3. Tick order (L91-97)

```
step():
  if over: t+=DT; tick++; balls.clear(); teams(all with sp_); moveMen(); return
  t+=DT; tick++
  hash()                          // 360×360 cells of 4 m, origin −720; all alive (incl. mad)
  if tick%5==0: vis()             // 2 Hz: ground() for all, then near lists, seen, hid
  for u in units (id order): if u.n>0 unitStep(u) else if u.sp_ && !wait teams(u)
      unitStep = decay → closeUp → (rout? teams,routStep,moraleStep,return) → auto attack → pilum
                 → order goal → nav/narrow/fit → garrison? fight,morale,return → facing → tow
                 → speed → turn → advance anchor → fatigue → fight(target choice) → moraleStep
                 → guns() → teams() → fear() (elephants, 1 Hz)
  moveMen()                       // soldier locomotion AND melee kills, unit by unit
  shots()                         // small-arms state machine, kills immediately
  fly()                           // due arrows kill; shells integrate and explode
  if tick%10==0: burn(); objectives()
```
Outside (main.js:59): after `step()` → `ai[0].step(); ai[1].step()` → drain `ev`. Main loop runs up to 10 steps per frame.

Kills take effect at once, so lower unit ids get first strike. **[advice]** in the C# port collect damage per phase, then apply (removes the bias and allows threading).

---
## 4. Visibility, hiding, night (L99-102, tac:77-79, land:140, hours.js)

vis(), 2 Hz, for each living unit u, each enemy e with n>0 (d = centre distance):
```
u.seen += .5
if d > (sc.sight||900) and not (sc.nt && d<430 && !e.k.proj && t−e.shT<3): skip     // muzzle flash at night
eye(u)= inf 1.7 | art 1.6 | else 2.7 ; target height = inf 1.2 | else 2.0
l = d<45 || los(centre→centre)
if !l && d<420: l = los to e centre ± .8*hw along its front, target height 1.4
if l && e.hid && d > e.hid*(u.k.skirm?1.2:1): l=false
if l: near[u].push({e,d,l:true}); e.seen=0
else if d<120: near[u].push({e,d,l:false})      // "known close" - used for contact, not for fire
sort by d
```
`sc.sight`: mist by day 290; night 190 sun /165 clear /120 dull /85 mist (else 150). `hidden(u,side)` = `u.side!=side && u.seen>4` (AI and view).

Base-world LOS (Waterloo, L16): terrain only, `n=clamp(d/9|0,2,40)` samples. Land LOS (land:140): `n=clamp(d/8|0,2,60)`, straight line from `y0+e0` to `y1+e1`; blocked if terrain above line; cumulative length through code 1 with line < ground+10 m exceeds 44 m; through code 14 with line < +5 m exceeds 130 m; any non-`thin` box hit in plan (`slab`) with line below its top (and not inside its `lo` gap), unless the box centre is within `r+1` of either end.

ground(u) (tac:77): 5 samples at lateral `h*{−.85,−.42,0,.42,.85}`, `h = hw`, or `min(hw,5)` for column/general; codes 4 and 8 are replaced by the centre code. `gv = 5/Σ(1/max(.1,TV))`; `gc` = most frequent non-zero code (1 if ≥3 samples wood); `gw = nWood/5`; `g0` = code at centre.

Hiding `hid` (tac:79): `q=1` if ≥4 of 5 samples wood (horse needs `gc==1` first). Else foot non-artillery: `q=2` if (any wood or crop >1.38 m at centre) and all of −.8,0,+.8·h have crop >1.38 or wood. `hid = (q1:70, q2:85)*(speed>.4?1.7:1)` if state ok, engaged≤0, no shot for 7 s, not charging; else 0.

---
## 5. Formations

### 5.1 Files (L43, L50)
| unit | line | column | other |
|---|---|---|---|
| big | max(3,n) | 3 | |
| cav | ceil(n/2) | max(4,ceil(n/6)) | |
| inf | ceil(n/k.ranks) | clamp(round(√(2.4n)),6,24) | skirm ceil(n/2) |
| gen | 5 | | |
| art | 4 | | (unused, gun layout) |

At layout: `F=clamp(files, inf?4:3, n)`, `R=ceil(n/F)`.

### 5.2 Spacing (sx lateral, sz depth)
foot .78/1.05; horse 1.55/3.1; elephant 7/9; chariot 5.4/8.5; general on foot 1.5/1.9; skirm 2.6/5.0 (skirm overrides).

### 5.3 Slot generators (L44-50)
Block (line, column, skirm), rank `r=i/F|0`, file `c=i%F`, `m` = men in this rank:
```
a = ((m<F ? floor((c+.5)*F/m) : c) − (F−1)/2)*sx           // last rank spread evenly
b = ((R−1)/2 − r)*sz − gap*((r/3|0) − ((R−1)/3|0)/2)*2     // gap=.55 for column, else 0
skirm: a += ((i*.618034)%1−.5)*1.5 ; b += ((i*.754878)%1−.5)*2.6
hw=F*sx/2 ; hd=R*sz/2 + gap*R/3
```
Square: `rk = pk&&n>=60 ? 4 : n>=90 ? 3 : 2`; `side=max(3,ceil(n/(4rk)+rk−1))`; `h=(side−1)*.72/2+rk*.45`; ring r: `hh=h−.95r`, `e=max(2,round(2hh/.72))` men on each of 4 sides facing 0, π/2, π, −π/2; leftover men random within ±h/2 (rank 9). `hw=hd=h+.5`.
Battery: guns 13 m apart (gun order `gs`); crew offsets (lateral, fwd): (−.95,.9)(.95,.9)(−1.15,−1.1)(1.15,−1.1)(−1.6,−3)(1.6,−3.2). `hw=6.5*guns`, `hd=4`.
Garrison: men evenly along the inner perimeter of the fort rectangle inset 1.15 m, facing outward; near the N/S gate centre (|a|<2.1) moved to ±(2.2+2rnd). Unit placed at fort centre, dir 0. (Waterloo farm has hand-coded coordinates L49 - `tac=false` branch only.)

### 5.4 Slot assignment (L54-60)
init: sequential. Battery: fixed index. Square/garrison: sort men and slots by angle `atan2(a,b)` and pair. Otherwise: sort men by forward position, cut into ranks, in each rank sort men and slots by lateral position and pair. Then `tidy`: pairwise swaps while they save cost; cost = √distance (plain distance when called from face()); skip pair if current sum <.9; accept if new sum < old −.02; at most 4 sweeps; only n≤260. O(n²).

### 5.5 Reactions
- **face(u,d)** (L62): front changes instantly (`u.dir=u.ld=d`), guns renumbered left-to-right (`regun`), men re-assigned to nearest new slots, orders spread by `call`, `tc=3`, `still=min(.2)`, `dis=max(1)`. The block never rotates as a rigid body.
- **call(u)** (L63) command delay per man: `dl = t+.12+.75*hash01(u.id, group, u.tn)+.5*rnd+min(1.2,|slot.a|*.018)`; group = files in bunches of 7 (4 for horse), deeper than 4 ranks also bunches of 4 ranks; artillery by gun. `hash01 = fract(sin((id+1)*12.9898+g*78.233+c*37.7)*43758.5453)`.
- **closeUp** (L65-67), when `needForm` and `tick%8==id%8`: each hole (front ranks first) is filled by a man of a deeper rank with the same face, within R = 5 cav /4.2 skirm /2.3 m, minimising `(1.5Δa)²+Δb²+.8(Δrank−1)`; his place becomes the next hole (≤400). Then: line/skirm if unfillable front holes ≥ max(2, 7% of front) → `files −= (gone>>1)*2` and re-layout; column if speed>.3 and missing >2·files; square if n<70% of slots; garrison if missing ≥2; big always.
- **reform(u,f,files)** (L69): artillery never; square only inf without `nosq`; skirm only with `k.skirm`. `sqT=t` on new square; `still=0`; `dis=max(1.5)`. Leaving a garrison puts the anchor 26 m outside the home-side gate.

---
## 6. Commands and paths

### 6.1 cmd(u,o) (L78-84) - accepted only when state ok, n≥1, battle not over
| o.t | fields | effect |
|---|---|---|
| move | x,z,dir?,run?,files?,id? | garrison → column + leave; square → column; `charge=false,tgt=null`; `dir` default = bearing; `files` clamps to [inf6/other4, ceil(n/(column?3:1))]; AI units (`u.ai`) pass through `room()`; path by route() |
| attack | target,charge?,run? | garrison only sets `tgt`. `charge = o.charge || cav&&!ha || gen || inf&&(!range||spent)`; `run = o.run || charge&&!inf`; square → column |
| bomb | x,z,r=9,h house?,F fort? | artillery, not MG |
| halt | | order hold, run/charge off |
| form | form | reform (if narrowed: stored for later) |
| garrison | fort index | inf only; walk to nearer N/S gate ±9 m in column, then enterFarm() (refused if an enemy garrison is ok) |

Direct setters used by UI/AI: `u.will`, `u.volley`, `u.run`. Deployment: `put/shape/lodge/settle` (L73-76).

room() (tac:86-90): for AI moves. Collects friendly footprints within 140 m of the goal, tests overlap, searches rings r=1..8 behind/left/right/diagonal with step (lateral .7L+4, depth 2hd+7), needs `snap` ≤5 m, `clear` line and not in a fort. Returns 1 when already standing at the yielded place.

### 6.2 Global path (tac:16-62)
Cost grid 176×176 cells of 8 m, origin −704, one per movement class k (lazy, cached in `W.nv`):
```
|x| or |z| of centre > 646 → INF
avg of 1/TV over the 2×2 ground cells; any impassable cell → INF unless a road / dry bridge cell is present (then 1.1)
× (1+3*max(0, slope−.12))      slope = |∇h| by ±5 m differences
near a box (margin e = bar 3.2, k>2: 3, else 1.5): bar or k>2 → INF, else +2.5
inside or <3 m from a fort → INF
passages (gate/breach) carved: C0×1.2 (breach ×1.8, ×3.2 for k>2)
cells with 1-2 INF 4-neighbours ×1.35
```
Passages `pas[] {x,z,nx,nz,L,w,k,g}`: 桥 (L+5, bridge width), 渡口 (only `deep` rivers; L=1.2hw+7, w=width−6), 门 (gaps between city-wall/palisade ends 5-70 m apart, or gate building), 缺口 (breached wall ≥3.6 m; w=l−1).
route(): snap both ends to passable cells (≤26 cells); if D<10 or straight cost <1.12·D → direct; else A* 8-neighbour (step 8/11.31, no corner cutting, h=.93·distance, binary heap; unreachable → best cell reached). If straight cost < 1.05·path → direct; string-pulling: skip up to 40 nodes if straight cost ≤1.05·path+1. Passages crossed get an entry waypoint `[x,z,pass]` and an exit waypoint `[x,z,0,pass]` at ±L on the centre line (gates wide >28 m keep the lateral offset).
flee field (tac:64): Dijkstra from the home edge (|z|>636 on own side cost 0; side edges cost 260+max(0,300−s)), on class-0 costs; `home(x,z,hz)` returns heading 3 cells ahead.

### 6.3 Unit nav helpers
- crumb: breadcrumb every 5 m. way(): cached path for attack/bomb/kite, replan when older than 7 s or goal moved > max(10, .18d).
- narrow() (tac:83): next waypoint is a passage (or the one after, within 25 m) and distance < L+34+hd, unit wider than w−.5, not art/gen/garrison/engaged → becomes a column of `max(3|big1, floor((w−.5)/sx))` files; restored when past `L+hd+3` with no further passage (or stopped >3 s / engaged).
- fit() (tac:111): once halted (speed<.15, still>.4) slots in water/walls/forts/unreachable move to free grid places behind the last rank; slots on tree trunks are pushed aside.

---
## 7. Unit step (L103-144)

### 7.1 Order → goal (gx,gz), wanted facing gd
```
attack e:
  cancel (→hold) if e dead/gone, or e routing && u inf && (!charge || !range && engaged<=0)
  e in garrison: goal nearest point of fort rect until dist ≤ (charge: .6hd+1.2 | art: seen? range*(mg .6 : .9) : 120 | else 46)
  charge: goal = e centre; gap = d − hd − min(e.hw, e.hd+3)
      chariot: goal = through() point (§16)
      cav && !thru && wall(u,e): if gap<9 → bounce(u,e)
      else if gap<30 && shocked==null: shocked=e.id; shockTest(u,e)
      if gap<14: chargeT=5 ; if shocked!=e.id && gap>60: shocked=null
  horse archer (ha): J=(jn?.45:1)*(big?1.35:1); near=(e not art && ok) ? (e.speed>3?62:44)*J : 0
      trigger = (e.hs&&e.speed>3 ? 115*(jn?.55:1) : near) + e.hd
      if kite>0: kite−=DT
      else if d<trigger && (e.hs&&e.speed>3 || t>kT): kite=5.5; kT=t+9; kd = bearing away + (r−.5)*.7
      kite>0 → goal 40 m along kd, run ; else if not seen or d > .72range+(still>1?16:0) → goal e, run ; else stand & shoot
  other shooters: rg = art ? range*(mg?.8:.95) : (range>150&&!proj) ? .62range : min(.66range, 80)
      goal e if not seen or d > rg+(still>1?14:0)
bomb: finish if target house gone / fort ruin>.97 / ammo<=0 ; goal if d > .96range+(still>1?14:0)
move/garrison: waypoint reached at .6 m (last), 2.5 m (passage), 9 m (other). Last → hold, want=o.dir, run=false
      near the end (column <2 m; else < max(18,1.5hw)) gd=o.dir
```
Standing horse archers (order hold, `will`, foe seen, not art, ok, not engaged) with `foe.d < (foe.hs&&speed>3?110:38)*(jn?.55:1)*(big?1.3:1)` start a non-charge attack by themselves (L110).

Automatic facing when no goal (L129): `gd=want`; if `will`, not art, not square, nearest foe seen within 95 (inf) / 30 (other), not engaged, and off by >.6 rad → face it; else inf with a fire target .6..1.25 rad off → face target.

### 7.2 Speed maxV (L103), m/s
| | walk | run | charge&run | kite |
|---|---|---|---|---|
| foot | 1.75; column 2.0; skirm 2.2 | 3.4 | 3.9 | |
| horse | 2.6 | 5.6 | 8.6 | 8.6 (needs run) |
| elephant | 1.4 | 2.7 | 4.8 | |
| chariot | 2.1 | 5.4 | 8.6 | 5.6 |
| artillery by hand | 1.25 | 1.25 | | |
| artillery limbered (tw==2) | sp.v | sp.r | | |

All (except limbered) × `k.spd`. Square: fixed .5. Then multiply: `(1−.35fat)`, `(1−.55sn)`, slope `clamp(1−1.6*sl,.55,1.12)` with sl = rise per metre over 4 m ahead, mud `(1−.08M)` (`M=sc.mud(t)`; Waterloo 1 before 300 s, then .45; none in skirmish), `gv`, crop `(1−.12*min(1,cropHeight))` (skipped for `sc.bio` other than 'mx'), Ohain sunken road (Waterloo only; Land sets it at z=1e5) inf .62 else .5.
```
vt = min(maxV, distance/DT*.5+.15)
vt *= big ? clamp(1.55−.2dis,.12,1) : (inf || !(charge||kite)) ? clamp(1.45−.32dis,.12,1) : clamp(1.5−.10dis,.4,1)
limbered lag m>7: *clamp(1.75−m/14,.08,1) ; hand-pushed lag m>9: *clamp(1.6−m/15,.1,1)
thT>.35 → 0 ; engaged: inf *.35, others *(charge?.75:1)
```
### 7.3 Turning (L136-141), da = wrap(gd−dir)
```
square: none
engaged>0 or general: |ω| ≤ clamp(1.5*max(vt,1.2)/max(hw,4), .10, .9) rad/s, continuous
marching column, |da|<1.9: ≤ .22 rad per tick (snake follows)
|da| > (moving .35 | has tgt && not cav .45 | .14): if tc<=0 or (|da|>1 && tc<1.8) → face(gd)
moving otherwise: |ω| ≤ .8vt/max(hw,4)
```
### 7.4 Advance and fatigue (L142-143)
Anchor moves straight to the goal by `min(d, vt*DT)`; `still=0`, else `still+=DT`. `speed += (vt−speed)*.25` per tick.
```
work = 1/max(.45,min(1,gv)) * (inf ? (run .0088 : vt>.2 ? .0006 : 0) : (run ? (charge .010 : .0035) : 0))     // per second; run counts even when standing
fat = clamp(fat + (work + (engaged>0 ? .007 : 0) − (vt<.2 && engaged<=0 ? .0045 : 0))*DT, 0, 1)
```
Fatigue effects: speed −35 %, men speed −30 %, attack −50 %, defence −25 %, shot accuracy −35 %, reload +35 %, gun reload −25 %, shock −70 % (all × fat).

---
## 8. Soldier locomotion moveMen() (L212-263)

Per unit: anchor velocity `(wx,wz)` and `om` from anchor deltas; zeroed if >14.1 m/s, |om|>1.3 or routing; smoothed `.5` per tick. `us=|w|`; "going" on above .3, off below .12 (`goT`). `close` = any near enemy with `d < hw+e.hw+16`. `seek = charge || engaged>0`.
Top speed of a man: `vm = (rout: cav7.5/3.5 | cav: (charge|kite)&run 9.6, run 6.6, 3.4 | foot: run 4.5, 2.7)*(1−.3fat)`.
Calm units (not close, still>4, not routing, no needForm, nobody moving, `nmv<t`) are processed every 3rd tick (`dis*=.98` on skipped ticks).

Constants by type:

| | cav | skirm | garrison | square | art | other |
|---|---|---|---|---|---|---|
| JX lateral jitter × jx | .5 | .7 | .2 | .12 | .2 | .2 |
| JZ depth jitter × jz | .9 | .9 | 0 | .12 | .3 | .3 |
| T0 idle tolerance | .6 | .8 | .26 | .2 | .45 | .26 |
| T1 × (rnd*5.3%1) | .5 | .9 | .24 | .14 | .24 | .24 |

`W0 = (sq|gar .3:1)*(run|charge|close .45:1)*(cav .6:1)`.

### 8.1 Per man, in priority order
0. Seated on a limbered gun → placed by seat(), skip.
1. Foe search if `close` and `(tick+i)%(hasFoe?2:3)==0`: radius = seek && !sq && !gar ? (cav or storming a fort 11 : 7) : (cav 2.9 | gar 4.4 | pike 3.7 | 2.2). Distance to a big target is reduced by its radius BR (ele 1.7, ch 1.6).
2. Dodge (`dg>t`): run along `dh` at cav 4.2 / foot max(3.1,v).
3. Rout: heading from flee field + `(rnd−.5)*.8 + sin(.45t+50rnd)*.22`, skirt boxes, leave yards by the gate; speed `vm*spd`.
4. Otherwise target place = slot + jitter (in the rank frame, §8.3). While marching (us>.5, not sq/art): depth wave `b += (sin(.33t + a*(cav.16:.24) + 2.1id)*.5 + sin(.55t+40rnd)*.24)*(cav1.7|skirm1.6|1)`. `td` = wanted body heading = frame dir + slot face + `fa` (up to ±.6 toward the fire target for standing foot). Before `dl` a man keeps what he was doing.
   - throwing (st thr): stand, face target.
   - foe within reach → §10. A charging cavalryman with unit speed>4 keeps riding at vm along u.dir while striking. Foot adjust distance: closer than .8 (pike 1.6) and rnd*31%1<.7 → step back; farther than 1.45 (pike 3.1) → step forward.
   - foe known, out of reach, seek, not sq/gar: run to him at `min(vm, 1.6e+.55*speed)`; detour by via() if e>2.4; when storming a fort go to the wall face .7 m outside.
   - else go to the slot (8.2).
5. `dis` sum: men in reach 0, men busy 1, others min(8,d).

### 8.2 Going to the slot (L233-242)
```
detour needed (yard/round/via) → walk to waypoint at vm
busy (firing or aiming while halted, not horse archer) → stand
slot moving (sv>.3) and (already walking | us>.3: (t−goT>.6rnd or d>.9) | d>.55):
    u = slotVel + delta*(cav.55:.8); if progress along slotVel < .35sv && d<4 → coast along slotVel at that component
    else heading of u, speed = min(max(vm,1.15sv),|u|)*(cav1 : .97+.06rnd)
walking (mo 1): stop when d< cav.5/art.3/.17, or d<(cav1.4:.45) and bearing off >1.1
    speed cap = run or (sq&&d>2): vm | d>11 foot: max(vm,3.25) | d>9: max(vm,cav4.6) | d>4 or gar: min(vm,cav3:2.3) | cav2.2:1.45
    speed = min(cap, max(cav1.1:.7, d*(cav.9:1.25)))*pc
standing: if d>T0+T1*rnd': wt+=DT; when wt>(.08+1.25rnd'')*W0 → d>1.25 or cav/art: walk; else side/fwd/back step by larger component (lateral if >1.1×)
```
### 8.3 Rank frames rows() (L202-209)
Artillery: each crew uses its own gun's position/heading (or the limber when hooked: SIDE/RIDE offsets, §17). Marching column (`snake`): each rank r gets its own frame on a polyline = future path ahead + trail behind (points ≥.8 m, ≤90, seeded 30 m straight behind); position at arc length `oz` of the rank, heading from points ±min(3.2,.6hw); lateral velocity taken along that heading. All other units: one frame.

### 8.4 Integrating (L243-263)
Walk (mo 1):
```
soft avoidance: press() ahead: if blocked factor bk>.35: q *= max(.12, 1−am*bk*(cav1.7:2.4)); steer heading by push*(cav2.2:3) unless it turns the man back
turn: step = clamp(.65*da, ±tr), tr per tick = cav: V>5 .17 | V>2 .22 | .26 ; foot: V>2.6 .30 | .36
speed factor k = 1 if |da|<.4 ; 0 if >1.25 ; linear between ; cav with V>3 at least .45
V += (q*k−V)*(cav .2 | foot decelerating .45, accelerating .32)
pos += forward*V*DT
```
Small steps (mo 2/5/3-4): .85/.66/.55 m/s × pc (×1.35 square moving), V lerp .4, turn .5·da clamp ±.13. Standing: turn when |da|>.13 (or >.03 once turning) after a wait .5·(rnd*23.1%1) s; clamp foot .27, cav .2 (.05 if squeezed) per tick, gain .6; residual speed ×.5 per tick (cav .78, below 3.6 m/s .6).
Then (tac maps): V limited toward `(cav8.8:4.3)*max(.3,TV)` with lerp .4; `keep()` (deep water, boxes, trunks), `fence()` (yard walls); second press() pushes the man out by at most `V*DT*1.15+(cav.06:.02)`; if pushed backwards V×.8.
Jam: walking while the unit stands, not seeking: every `2.2+rnd` s, if moved <.8 m → stop, `ng=3+6rnd`.
End of unit: `dis=Σ/m`; `engaged = eng>max(2,.03m) ? 1 : max(0,engaged−.07)`; sarissa `mT` += DT engaged, −.5DT otherwise, 0..30.

Animation state choice at L262: push, charge (V>2.9 foot), run, gallop(V>7), march, reload, ram, kneel (front rank of square or of a pike block with horse <95 m), guard (charge/engaged/pike<60 m/shield wall<150 m), ready (target or seen foe<190 m), idle.

---
## 9. Body collision press() (L265-269)
Man = circle r .265; horse = capsule half-length .80, r .40 along `dir`. Contact distance = sum of radii (+.12 between enemies). Looks at 2×2 hash cells. Returns summed push vector (unit normal × overlap) and max overlap `am`; between two standing friends only the higher index yields unless overlap>.12. Ignores elephants/chariots and artillery units. Purely positional: no mass, momentum or knock-down anywhere.
Elephant/chariot neighbours: separation radius `(BRu+BRe)*1.12`, handled in moveBig.

---
## 10. Melee (L227-230, tac:132)

Reach (centre to centre, minus BR for big): cav 2.7 (lance with chargeT>0: 3.4); either side in a garrison 4.4; pike 3.5; spear 2.25; other 1.95.
Each man in reach swings when `sw<=0`; next swing in `(cav && unit speed>4 ? .55 : 1.35) + .7r` s. One swing kills with probability **`P = .15*at/df`** (no hit points, except big → wound()).

```
at = k.atk*(1−.5fat) ;  df = e.k.def*(1−.25e.fat)       // facing test below: |wrap(bearing+π−e.dir)| uses the enemy UNIT front
chargeT>0: at *= cav ? (lance 2.1 : 1.5) : (fury 1.55 : 1.35)
e.pin>t && e.shd: df *= .88
if attacker pike:           at *= e.hs ? 1 : dist>2.1 ? (sar 1.38 : 1.3) : .5
elif e.sar && !cav && e.dis<2 && e ok && frontal<.9: at *= min(1, .80+.012*e.mT)
elif e pike && e on foot && attacker shd|steel:      at *= steel 1.3 : .8
cav vs inf, first match:  square&&dis<2 .13 | garrison .05 | pike&&dis<2&&ok&&frontal<1.05 .3
                          | (spear|staked)&&dis<2&&ok&&still>2&&frontal<1 .5 | !e.acav 1.35
foot vs horse: attacker in square 1.7 | pike&&|bearing−u.dir|<1.05 1.9 | acav 1.55 | spear 1.1 | .62
vs elephant: cav .4 | pike .85 | (jn|pil) 1.25 | 1
vs chariot:  moving >2.2 m/s: (acav|pike .9 : .5) ; else 1.7
swall(e) && frontal<1.1: df *= 1.22
e garrison: df *= 2.3−1.1*ruin
e routing: at *= 1.6 ;  attacker ground >.35 m higher: at *= 1.12
terrain mel(): attacker on 3/5/13: ×(defender same .9 : .72); on 1: horse .6, pike .6, spear .85; chariot off 0/6 ×.7;
               defender on 9 (attacker not) ×.82, on 15 (attacker not) ×.72; attacker on ice 12 ×.9
```
**[derived]** equal men: one swing per 1.7 s → .088 kills/s per man in contact.
swall(u) = `k.wall && line && still>2.5 && ok`; staked(u) = `k.stake && line && still>16 && ok` (L159-160).

---
## 11. Charge (L155-162, tac:134)

wall(u,e) - formation horse will not enter: false if attacker is elephant or scythed chariot, or `e.dis>=1.4 || e.morale<=32 || !ok`. Square: true once `t−sqT>5`. Ridden horse vs unit centred on works (15): true. Otherwise e not skirm and frontal angle f: pike f<1.05; spear still>2.5 && morale>(u.atk>2.3?52:42) && f<.95; staked f<.95.
bounce: dm(`sq`,9), order = run 130 m away (±.45 rad), charge off.

shockTest (once per target at gap<30 m); skipped if e not ok, or e big while u is not:
```
p = (horse 17:12) * clamp(u.n*(big 9:1)/max(20,e.n)*(horse&&!big 2.4:1), .5, 1.6) * (ele 1.35 | scy 1.45 | 1) * (morale/85) * (1−.7fat)
e square/garrison: *= horse .15 : .7      else rear (fl>1.9) *1.9 ; flank (fl>1) *1.5
horse vs inf skirm *1.6 ; lance *1.3 ; *(1−.6sn) ; u pike *1.15
e pike && fl<1.05: *(horse .3:.75) ; else swall(e)&&fl<1.05: *(horse .4:.7)
horse: e.acav&&fl<1.05 *.6 ; e.nosq&&!spear *1.15
foot with spd>1.1 *1.25 ; fury *1.25 ; e kiting *.2 ; e.dis>1.6 && not kiting *1.35 ; u ≥1.5 m higher *1.2
* dash(u,e)
dm(e,'charge',p) ; e.shock+=p ; horse: e.scare=3
```
dash: wood under either centre: horse .42 / foot .8; else bush/open wood at e: .8/.95; u on 3/5/13 ×.5; works at e or 2 m before its front ×(horse .28 : .62); wall 9 ×(.5 : .8).
Kinetic effect of a charge = only this morale hit + chargeT attack bonus (5 s).

---
## 12. Small arms (L163-180)

### 12.1 Arc, blocking, target choice
fan half-angle: inf .75, art .62 rad. `R = range + (art?0:e.hd)`. Returns 2 if centre in, 1 if one of 9 outline points (FANP, L18) is within `range` and arc, else 0 (never for garrisons).
blocked(u,e): a friendly unit f (not garrison) whose projection t on the line is in [6, d−4] and perpendicular distance ≤ .75·f.hw (+2 art). Javelin throwers exempt if `t < hd+f.hd+11`. Artillery passes over if the straight line is >3.4 m above ground at f, or t<1.
fight() every 4 ticks, if engaged≤0 and (`will` or order attack): among seen enemies with `d ≤ range+e.hd+(garrison?40)` or edge; bearing ≤.75 unless square/garrison (ele 1.35; horse archers any if still<1, else 1.3); not blocked. Score `200−d + (big ? jn60/ele20/ch25 : cav25) − rout70 − garrison35 − edge30 + ordered90`.
`canFire = tgt alive && (still>.9 || ha&&speed>.9&&!charge || garrison) && dis<(ha 9:2.2) && engaged<=0`.
Volley mode: every 5 ticks if loaded fraction of eligible men >.86 and volT≤0 → `vol=1, volT=2`.
Eligible men: garrison rnd<.8; skirm all; else rank < (`fd` || (ha?4:2)).

### 12.2 Soldier fire cycle shots()
ready → (chance per tick: free fire .055; volley released .6; requires loaded, state ready/idle/kneel, v<.3, mo 0; ha: anything but melee; square/garrison: target within .85/1.2 rad of the man's face) → **aim** `.75+.45r` s (volley `1.0+.45r`) → shoot → **fire** .6 s → **reload**: `tm += DT*(speed>.3 ? (ha .75:.25) : 1)*(gc 3|5 .65:1)` until `reload*(.86+.28rnd)*(1+.35fat)`; no progress while engaged or not ok.
**[derived]** mean cycle ≈ reload+3.4 s.

### 12.3 shoot() - hit probability
Victim: 4 random living men (14 if edge), take min of `dist*(1+.4r)`. Costs: load=0, `darts--` (0 → dry), `rds--`. Beyond range+25 no effect.
```
bullet range<=150:  p = .36*exp(−d/38)+.012
bullet range>150:   p = .17*exp(−d/95)+.02
missile (k.proj):   p = (.30*exp(−d/52)+.012) * (e.parr??1)^(k.pen??1) ; swall&&frontal<1.1: *(jn .68:.42) ; ha moving>1: *.72
bullet: *= e.pbul||1
p *= k.acc*(1−.35fat)*(morale<40 .72)*(volley 1.06)
form:  column, or line with k.ranks>4: 1.22 | square 1.35 | skirm .42 | garrison .20+.30ruin | 1
class: ele .9, chariot .8, else cav 1.12 ; art .55 ; gen .35
bola: *(e.hs 1.35:.5); horse and not big: with chance 1.6p  sn=min(1,sn+2.4/max(16,n))
cover: *COV[code at victim] (not garrison) ; shooter on 3/5/13 *.82 ; Waterloo Ohain road *.70
```
(`u.smoke>1 → ×.85` is dead code: `smoke` is never set.)
Hit bullet: dies at once. Hit missile: dies after `d/speed` if still alive - speed m/s arrow 46, bolt 62, javelin/heavy javelin 21, stone 38, bola 19.
Reference p for acc 1, line, open ground **[derived]**:

| d m | 20 | 40 | 60 | 80 | 100 | 120 | 150 | 200 | 250 |
|---|---|---|---|---|---|---|---|---|---|
| musket | .225 | .138 | .086 | .056 | .038 | .027 | | | |
| rifle | .158 | .132 | .110 | .093 | .079 | .068 | .055 | .041 | .032 |
| arrow (parr 1) | .216 | .151 | .107 | .076 | .056 | .042 | .029 | | |

dry() (L180): `spent=1, ha=false`, attack without charge → hold, skirm → line, melee only.
Visual muzzle heights (view): musket 1.42 (garrison 1.75), arrow 1.5, javelin/stone 1.75, rider 2.3, elephant 2.9 (tower 4.1).

---
## 13. Heavy javelins 重标枪 pilum()/hurl() (L182-186)
Unit has `k.pil` volleys. If in contact longer than 4 s in total with pila left: drop them (`pila=0,spent=1`).
Throw when: engaged≤0, dis≤2.4, not garrison/square, t≥thN, nearest foe seen, `will` or attack order. Target: ordered unit first, else nearest; must be ok, not garrison, not general; `gap = d−hd−(hit on flank ? .6e.hw : e.hd)` in [3, skirm 11 | e.speed>2.4 30 | 20]; bearing ≤.75; horse not charging this unit is ignored unless ordered; at most 2 throwers per target (`pinN`, 1.6 s window).
Effect: `pila--`, `e.pin=t+45` (shields spoiled), unit halts (`thT=1.9`, `thN=t+2.3`); ranks 0-3 throw at .73+.35rnd s. After the last volley `spent=1`.
hurl: min of 5 picks by d*(1+.3r); range 42 m; `p = .40*exp(−d/34)*parr^.45*(1−.35fat)`; skirm ×.42; target sar ×.7; big ×.45 or horse ×1.1; thrower rank>1 ×.62; ×COV; flight 21 m/s. Every throw: `e.recent+=.10`; charging foot: 5 % → `chargeT=0`, dm(`fire`,1.4).

---
## 14. Artillery

### 14.1 guns() (L272-277)
Target every 5 ticks: seen, fan()≠0, d≥`near`, not blocked (unless `lob`). Score: column 160, square 190, garrison (lob 150 : −150), else 80; −.35d; +160 if d<190; rout −150; art −15; gen −130; ordered +400; current +25. With a `bomb` order enemy units are only considered at ≤130 m, ok, not garrison; otherwise it bombs if range ok (`B.no` = far/near/own friend in the way).
Hand moving: gun rolls toward its place at 1.75·max(1,spd) m/s, trail-first if target behind and <17 m, only when aligned (cos>.8). Traverse ≤ .045 rad/tick (.45 rad/s).
Reload clock runs only when unit speed≤.15, engaged≤0, tw≠1: `tm −= DT*(.35+.65*min(1,crew/5))*(1−.25fat)`. Fire if tm≤0, aim error<.06, still>2.5, ammo>0: `tm=reload*(.85+.3r)`, `ammo −= (mg .5:1)/guns` (start 48 → about 48 rounds per gun, 96 MG bursts).
MG (加特林, 米特留雷, 马克沁): burst `bt=1.5+.7r` s; each tick 3 picks: `p=(.17*exp(−d/120)+.018)*acc*(column 1.5 | square 1.6 | skirm .4 | garrison .15+.35ruin | ranks>3 1.3)*(cav 1.15, art .5, gen .3)*COV`.

### 14.2 Shot selection shot() (L291)
`d < (k.can??175)` and target not garrison → canister. Else random by mix `k.am`; shrapnel vs house/garrison replaced by he/shell/ball if carried.

### 14.3 cannon() (L292-295)
Muzzle 1.9 m ahead of axle, height 1.05 (lob 1.5). Aim at a random man (lead by unit speed × d/V) or random point in the bomb circle / on the house wall. `V = lob ? clamp(√(9.4d),30,95) : 240` m/s (gameplay speed, not real muzzle velocity).
```
canister: 40 balls (sm: 14); azimuth tri*.085 (sm .05); L=d*(.7+.9r); man within 1.15 m of the point dies with .42*exp(−d/200)*COV
other:  azimuth += tri*(lob .030 : .0095)/acc
        D=max(20, d−(shr 13)); t=D/V; vy=(ty−my)/t + 4.9t + tri*(lob 1.5/acc | shr 1.1 | 2.4)      // ty: ground+.9, shr +5
        energy e = pen_ || 7
        shr fuse T = max(.1,(D+tri*1.6*(fe||12))/V)
        non-ball: chance dud → behaves as ball; chance tf → half dud, half early burst T=max(.1,(d−18−60r)/V)
```
### 14.4 fly() (L297-301)
Substeps `max(2,ceil(v*DT/1.6))`, g=9.8, no drag. In order per substep:
1. fuse reached → spray (shr) or burst.
2. ground contact (y<ground+.08): shell/he/shr → burst; ball bounces: `vy=(.32|vy|+.022v)*(1−.35M)`, horizontal ×(.62−.10M), `e−=2`, mud: chance .34M stops; stop when >4 bounces, v<45 or e≤0.
3. below ground+26 m: wood cell and <10 m high: `e−=.05`, 1.7 % per substep hits a tree (shell bursts, ball stops). Boxes → ruin.smack().
4. inside a fort rectangle below wall height (`h` or 5 m; overshoot ≥1.6 m travels 1.5+r*.75*min side first): fortShell(); garrison: tries he 7 / shell 2 / ball 1, each 55 % kills a man within 9/7 m; he dm 3; shell ends.
5. man within .5 m and y<ground+2.3: shell/he bursts; ball kills (above 1.75 m only non-infantry), `e−=1.5`, v×.965, continues until e≤0.
6. |x|,|z|>1200 or 14 s → removed.

### 14.5 burst and spray (L285-289)
burst: `R = k.R||4.6` (shr grounded 3), `kp = k.kp||.36` (.22). Every enemy within R (3-D distance, height above 1.2 m counted): dies with `(kp*(1−d/R)+.03)*√COV`. HE: every enemy unit with a man within 1.9R: dm(`he`,1.5).
spray (air-burst shrapnel, cone along velocity): `big=nb>150`; L=34|25 m; slope sl=.17|.25; `q=(.23|.34)*(nb/200)^.6*clamp(1.3−.09|h−4.5|,.2,1)`; man at forward f, lateral ratio `o=|lat|/(1.7+f*sl)`≤1: `q*(1−.72f/L)*(1−.6o²)*(garrison .05+.35ruin)*COV`.

### 14.6 ARM table (guns:8-40): am mix, R, kp, nb balls, fe fuse error m, tf time-fuse failure, dud, can m
| kind | am | R/kp | nb/fe | tf/dud | can | notes |
|---|---|---|---|---|---|---|
| br_art | ball.8 shr.2 | | 44/15 | tf.12 | 175 | br_art6 nb 32 |
| bc_art | ball.6 shr.4 | | 44/14 | .1 | | |
| rs_art | ball.62 shell.38 | 5.4/.36 | | .15 | | |
| us_art | ball.4 shr.4 shell.2 | 5.2/.36 | 78/13 | .12 | | |
| cs_art | ball.45 shr.35 shell.2 | 5.2/.36 | 78/15 | .25 | | |
| pk_art | shell1 | 6/.33 | | dud.07 | 140 | bl |
| fi_art | shell.85 shr.15 | 5.7/.37 | 85/15 | .27 | 150 | |
| ah_art | shell.65 shr.35 | 5.6/.35 | 80/12 | .1 | 150 | |
| bx_art | shr.6 shell.4 | 5.6/.36 | 63/11 | dud.06 | 150 | |
| qg_art | shell1 | 6/.36 | | dud.3 | 140 | |
| jp_art | shr.55 shell.45 | 5.4/.35 | 95/11 | dud.08 | 140 | |
| bw_art | shr1 | | 200/8 | | 120 | smokeless |
| bw_how | he1 | 10.5/.38 | | dud.13 | 0 | near 80, lob |
| ru_ein | ball.35 shell.65 | 5.0/.34 | | .16 | | |
| fz_art | shr.55 he.45 | 6.4/.36 | 260/8 | dud.04 | 120 | |
| fz_how | he1 | 10.5/.38 | | dud.10 | 0 | near 80, lob |
| gz_art | shr.72 he.28 | 5.6/.35 | 220/8 | dud.06 | 120 | |
| gz_how | he1 | 9.6/.38 | | dud.08 | 0 | near 80, lob |
| uz_art | shr.6 shell.4 | 5.6/.35 | 160/10 | .08/.08 | 140 | black powder |
| mi_art, qb_tq | ball1 | | | | 130, 120 | pen_ 3, sm |
| all others | ball1 | | | | 175 | |

### 14.7 Physical shell table PH (ruin:7-13): [mass kg, calibre m, v0 m/s, HE-equivalent kg, elongated] - used for walls only, directly reusable
| kinds | m | cal | v0 | HE | long |
|---|---|---|---|---|---|
| fr pr px au fk ge ao ru us cs rs am `_art` (S12) | 6.0 | .118 | 430 | .10 | 0 |
| br_art bc_art (S9) | 4.1 | .103 | 425 | .07 | 0 |
| ep_art (S8) / ep_art4 (S4) | 4.0/1.95 | .102/.081 | 425/430 | .07/.04 | 0 |
| fr br pr ao am `_art6`, default (S6) | 2.75 | .090 | 430 | .05 | 0 |
| am_big 10.9 .142 450 0; sw_art 1.5 .075 380 0; hr_art 10.9 .145 390 0; es_art, pt_art 3.8 .105 360 0 | | | | | 0 |
| fv_art 4.0 .105 380; sp_art 4.6 .110 390; fb_art 4.2 .105 400; mg_art 2.6 .100 200; te_art 4.0 .105 370; ec_art 4.0 .105 380; nd_art 4.4 .108 390 | | | | 0 | 0 |
| fq_art 3.8 .105 370; ot_art 5.0 .115 360; mi_art .6 .048 300; mi_big 4.1 .090 320; qb_art 3.4 .098 320; qb_tq .055 .022 400; bk_art 2.9 .090 370 | | | | 0 | 0 |
| ru_ein | 7.2 | .120 | 340 | .20 | 0 |
| pk_art 4.3 .0785 340 .10; fi_art 4.0 .0865 325 .10; ah_art 3.6 .081 335 .09; bx_art 4.1 .076 425 .11; qg_art 4.3 .075 430 .10; jp_art 3.5 .075 385 .09; uz_art 6.0 .081 510 .10 | | | | | 1 |
| bw_art 6.4 .076 480 0; bw_how 22.7 .127 240 4.5; fz_art 5.4 .075 550 .80; fz_how 18.3 .120 285 4.2; gz_art 6.8 .077 465 .45; gz_how 15.7 .105 300 2.0 | | | | | 1 |

Drag: `v = v0*exp(−s/Λ)`, `Λ = 2m/(1.225*A*Cd)`, Cd .38 elongated / .8 round. Penetration (Poncelet): `depth = m/(2*A*a*b)*ln(1+b*v²)` with wall material (a, b) §19. The table has no fragments, no canister ball mass, no small arms, no arrows, no blades: those must be authored.

---
## 15. Casualties, morale, rout

### 15.1 kill(j, shooter, unit, how) (L188-191)
Big victims go through wound() (§16). Else: `alive=0`, `u.n--`, `lastHit=t`, `needForm`, killer `kills++`. Artillery victim → `hurt()` may kill a team horse.
Angle rel = |bearing victim→attacker − u.dir| (unit front):
```
s = 100/n0 * (how=='c' ? 1.55 : 1.25) * (1+.012*recent)
not square/garrison && rel>1.15: s *= rel>2 ? 1.75 : 1.45          // rear : flank
general near *.72 ; big *.72 ; trampled *1.1
morale −= s ; recent += 100/n0
```
Death of the general himself (first soldier of a `gen` unit): every friendly unit −14, `genDead`. n<1 → `gone`.

### 15.2 moraleStep (L192-194), every tick
```
cap = mor*(1 − .55*(1−n/n0))
if morale<cap: morale += DT*( (t−lastHit>7 ? .55 : .05) + (general ok within 115 m ? .45 : 0) + (kills>.3n0 ? .05 : 0) )
scare>0: foot, not pike, not square/garrison: −2.2/s for 3 s
engaged: f = Σ enemies engaged within 60 m n*w , g = own n*w  (w inf 1, big 12, other 2.6); f>1.4g: −1.3*min(2.5,f/g−1)/s
morale < 14 (garrison 5) → breakUnit
```
All morale losses in one table:

| source | value |
|---|---|
| each death | s above |
| charge shock | §11 (typically 5-35) |
| bounced off a wall of men | 9 |
| HE near / HE in fort | 1.5 per shell / 3 |
| friend routs within 100 m | 5.5 |
| enemy routs within 130 m | +4 (≤mor) to every unit of any other side |
| own general dies | 14, all units |
| cavalry fright, outnumbered | per second, above |
| pilum stops a charge | 1.4 |
| elephant smell (horse of a side without elephants) | 1.2/s, 2.4/s when gap<8; charge refused 5 |
| elephant wounded | d*36/(n0*hp) |
| elephant goes mad | 48.4/n0 |
| burning fort | .10/s |
| Waterloo script | §20 |

Easy difficulty lowers AI units' start morale by 12 (AI side).

### 15.3 Rout and rally (L195-197)
breakUnit: state rout; inf → form skirm, art battery; run; friends/enemies effects above; per man `spd=.82+.36r`; garrison leaves the fort at the home side.
routStep: men beyond ±640 vanish (counted `fled`); anchor = centroid; `dir` = home; `fat+=.001/s`. `d` = nearest known enemy (999 if none).
Rally if `routT>14 && d>150 && n/n0>.34 && morale>30 && rallied<2` → state ok, inf column / others line, facing the enemy side, order hold. Else if `d>140`: morale = min(60, +.9/s).

---
## 16. Elephants and chariots (big.js)

One soldier slot = one animal/vehicle. BR (radius to flank) ele 1.7, ch 1.6. Body for trampling: half-width W ele 1.3 / chariot 1.25 / scythed 2.35; front reach F ele 3.0 / ch 3.3.

**wound** (big:13): damage d = cannon/forced 99, bullet 1.5, else 1; attacker is an elephant (not its arrow) 3.4; javelin/pilum 1.6; pike 1.3. `hp−=d`; not dead: `recent+=.4`, dm(`cas|melee`, d*36/(n0*hp)). Amok check (ele): lost fraction f>.38 and `r < d*(arrow .085:.05)*f*(1.35−morale/130)`.
**amok**: alive=2, `n--`, dm(`mad`,48.4/n0); heading away from the pain, bent toward home by 25-75 %, ±.55 rad; speed 4.6 (3 after 34 s, then toward the nearest edge); wander `sin(.8t+60rnd)*.055` per tick. `k.chis`: after 5 s, .012 per tick if a friend is within 16 m → driver kills it.
**fear** (1 Hz, elephant units with n>1): horse units of a side owning no elephants, `g=d−min(hw,20)−.6min(e.hw,14)` ≤26: dm 1.2 (2.4 if g<8); if charging this unit and g<14: −5 more and run 110 m away.
**lanes(e)** trample factor: e not ok 1.25; skirm .22; column 1.25; square 1.3; horse/big .8; line .45 if still>2.5, engaged≤1.5, mor≥90, morale>52, dis<1.6; else 1.
**bigShots**: ele needs speed<2.3, engaged≤0, not charging fast; chariot not charging, engaged≤0. First release at `t+rel+rnd*reload*.8`, then every `reload`; `nsh` missiles each through shoot().

moveBig top speeds: ele rout 4.3 / charge 5.1 / run 3.1 / 1.7; ch 7.4 / 9.4 / 6.6 / 2.4; ×spd×(1−.3fat). Foe search radius ele 11.5 charging or mad, 7; ch 7 charging, 4.4. Charging ele goes for a man within 11.5 m and 1.5 rad; charging chariots hold their own lane 16 m ahead.
Trample, per tick and per man in `fw∈(−1.4,F), |lat|<W`, when V>.7:
```
kr = (ele .62 | scy .78 | .62) * V*DT/(F+1.2) * (ele 1 : clamp((V−1.5)/4,0,1.15))
P  = kr*lanes(e)*(friend .55; only if routing/mad)*(e.hs .6)*(formed pike, front within 1 rad .35)     and for a routing beast vs friends ×.75
V  = max(.5, V − (ele .10 | scy .22 | ch .30)) per victim ; scythe chariot loses .34 hp per victim
```
Dodging: men at `fw<F+1.2+.42V`, |lat|<2.4 (ele) / 2.3, not engaged pikes, jump aside at ±(1.05+.35rnd) rad from its heading for .35+.3rnd s.
Crowd: count of enemies just in front (men 1, horse 2, big 4-5): chariot speed target /(1+crowd*(scy.10:.16)), ele /(1+.13crowd). Ele facing a formed pike front (dis<1.8, morale>34, <5.6 m) ≤.25 m/s.
Tusk/trunk (ele): every 1.75 (stomp 2.1)+.9r s vs foe within 4.7 m (6 big), |angle|<1; hits at +.55 (.8) s, centre 3.1 m ahead r 2.1 up to 3 victims (stomp 2.1 m, r 1.7, 2 victims); `P=(big .85:.80)*(skirm .4)*(pike .45)/(.6+.4def)`.
Crew: every 1.1+.8r s one enemy within 4.6 (ch 3.4) dies with `crew/def`.
Turning rad/s: idle ele .55 ch .42; moving ele .75 (V<.6) .85 (V<3) .55; ch .38+min(.62,.13V). Acceleration ele 1.2, ch 1.9; braking 2.4 / 2.8 (3.4 in a crowd) m/s². `u.dis` = mean/2; engaged grows .5/s up to 3.
**through** (big:81): when gap<2 or d<e.hd+7 a charging chariot unit gets a point `e.hd+(scy 52:66)` m beyond along its heading, 11 s limit; within 7 m of it the charge restarts (shock possible again).

---
## 17. Horse artillery teams (limber.js)

Spec `sp = {h horses, f abreast, v walk, r trot m/s, s harness n|o|m, seat}`; `N(h,v=2.4,r=3.6)` f 2, seat if r>3.8; `O(h,v=1.8,r=2.4)` f 1.
| kinds | sp |
|---|---|
| md rn ot `_gun` (looked up by model) | O4 |
| hr_art O6 1.6/2.1 f2; sw_art O1 2.1/3; mi_big O3 1.6/2.1 | |
| fk_art ge_art O4 2/2.8; px_art N6; au_art N4 | |
| fr_art ao_art ru_art am_art N6; pr_art N8; br_art N8 2.6/4.2; all `_art6` N6 3/5.4; ep_art N6 2.2/3.2; ep_art4 N4 3/5.2; ru_ein N4 2.7/4.4; am_big N8 1.8/2.6 | |
| bc_art N8 2.6/4.4; rs_art N6; us_art pk_art N6 2.7/4.6; cs_art N6 2.7/4.4; fi_art fi_mit ah_art N4 2.7/4.6; qb_art O2 1.7/2.2 | |
| bx_art jp_art uz_art N6 2.7/4.6; bx_gat N4 2.7/4.6; qg_art N6 2.6/4.2; qg_gat N2 2.4/3.6; bw_art fz_art gz_art N6 2.8/4.8; bw_how N8 2.4/3.8; bw_mg O1 2.2/3; fz_how N6 2.4/3.8; gz_how N6 2.6/4.2; uz_gat N2 2.5/3.8 | |
| no team (man-handled): mg_art mi_art qb_tq bk_art | |

Geometry: pair pitch 2.75, axle→trail eye 2.40 (LG), limber axle→hook .28, turn radius 4.2; length `len=(rn−1)*2.75+(f2 2.42:2.02)+.28+2.40`. Parked: leader 11 m behind the gun, facing front. Speed factor `pace=clamp(.3+.85n/h,.4,1)`; team usable if `n ≥ max(1,ceil(.34h))`. Team accel 1.1, brake 2.0 m/s².

Unit state `tw` (tow(), limber:74-81), rem = remaining distance:
```
engaged or no usable team: unhook all, teams flee, tw=0 (guns pushed by hand)
want = tw==2 ? rem>0 : rem > clamp(30/(1/a−1/b),50,170)     a=1.25*spd hand speed, b=team speed (never if b<=1.05a)
0 → 1: want, and no ok enemy (not gen) within 70 m (known)          unit waits
1 → 2: every usable team hooked, or >40 s (rest are left as stragglers 'tag')
1 → 3 / 2 → 3: arrived → setdown: each team drives in behind its gun place (curve + straight), unhooks at v<.1
3 → 0: all unhooked   (3 → 2/1 if a new move is wanted)
```
Hooking come_(): candidate Dubins curves behind the trail (3.2/6/9 m) or round either side (±3.7 m); hooked when hook within lg+.09 m and angle error <.12. curve(): 6 Dubins words, sampled .5 m, penalty 1.3 for turning the other way. follow(): `v ≤ min(vm*pace, √(2.4*rem)+.12)`, vm 2.6 (n) / 1.7 (o,m). steer(): pursuit with curvature ≤1/4.2. When the place is impassable the guns march in single file along breadcrumbs, spacing len+3.5. jam(): waits for lower-numbered teams 0.5-5.5 m ahead.
Crew: seat() - when `run` and sp.seat: men 0-2 on the limber chest, 3-5 on off-horses (or trail); board within 2.3 m. Walking offsets SIDE (limber:126), riding RIDE.
Casualties: when a gunner dies one horse dies too with chance .55 (hooked) / .07 (parked).

---
## 18. Movement constraints per man (tac:93-128)
- via(): detour cache; direct if d<20 and not in a hazard cell (16 m grid `hz`); clear line → skirt() boxes within the next 16 m; else newest visible breadcrumb (46 tried, lateral spread ±2.2); else personal A* (max 4 per tick); else straight. Cache life 2-22 ticks.
- skirt(): nearest blocking oriented box → best of 4 inflated corners (margin m+.5; m foot .55, horse .9, gun/big 2) by path length + penalties.
- keep(): never step into deep water (slide along the axis that is free; already in water → crawl .13 m/tick to the nearest bank); push out of boxes by radius r (foot .36, horse .75, gun 1.1, ele 1.7, ch 1.9); push off tree trunks (radius .14-.42 + .75r).
- fence()/yard()/ringTo()/round(): fort rectangles; the only openings are the centres of the N and S walls, half-width 1.9 m.

---
## 19. Buildings and forts (interface to ruin.js)

Hit order for a ball: box → smack(): real speed `speed(b)` from PH and drag, × remaining fraction `vf`; Poncelet depth d vs wall thickness t (scaled .3+.7·condition). `thru=d>t`. Hole radius `rk = cal/2 + (thru ? sp*min(t,1) : .8*sp*min(d,1))`. Pierced: `f=√max(.02,1−t/d)`, vf×f, v×(.35+.65f), e−=2, continues; else stops. HE/shell pierced → explodes 1.2-2.8 m inside.
Wall materials (ruinmat:4-14):

| mat | a Pa | b s²/m² | t m | bl blast m/kg^⅓ | sp | cr | fi | bs /s | wood |
|---|---|---|---|---|---|---|---|---|---|
| brick | 3.1e7 | 1.5e-5 | .36 | 1.45 | .62 | 1 | .07 | .006 | |
| stone | 4.4e7 | 1.5e-5 | .55 | 1.15 | .52 | .85 | .06 | .006 | |
| ashlar | 5.4e7 | 1.5e-5 | .95 | .95 | .42 | .7 | .03 | .005 | |
| frame | 2.0e7 | 1.5e-5 | .20 | 1.75 | .95 | 1.05 | .14 | .010 | 1 |
| clay | 1.05e7 | 3.5e-5 | .42 | 1.6 | .62 | 1.05 | .08 | .007 | |
| wood | 1.15e7 | 2e-5 | .06 | 2.1 | 3.6 | 1.1 | .20 | .013 | 1 |
| log | 1.15e7 | 2e-5 | .26 | 1.6 | .85 | .8 | .16 | .009 | 1 |
| reed | 1e6 | 2e-5 | .12 | 2.4 | 2.2 | 1.2 | .34 | .020 | 1 |
| cloth | 3e5 | 2e-5 | .02 | 3.2 | 12 | 1.6 | .22 | .030 | 1 |
| earth | 5e6 | 1e-4 | 1.2 | 1.1 | .35 | .6 | 0 | 0 | |

Blast radius on walls = `bl*HE^(1/3)*(inside 1.35)`. Wall panels 2.2 m wide with condition k; panel falls at k≤.34; house collapses when >45 % of panels (36 % without roof) or 2 whole sides are gone. Thick city walls erode by volume. Collapse rebuilds boxes, ground code 8 → 10, and paths (`reprep`).
Fort wall table FT (ruin:25): farm brick .42; usfarm stone .7; manor/villa/church/churchyard/cemetery stone .45; granary brick .42; castle/tell/teofort stone .8; temple stone .6; temenos stone .55; station brick .4; cntemple brick .45; shrinefort wood .12; honjin cloth .02; camp earth 1.3; rammed earth 1.1; mudfort earth .8; wagons wood .1; pali wood .24; redoubt earth 2.6; sandbag earth .6; incafort stone 1.2.
Fort `ruin = clamp(.6875*failedPanels/panels + .6*(1−core),0,1)`; protection used in combat: bullets/arrows .20+.30ruin; MG and shrapnel .15/.05+.35ruin; melee df ×(2.3−1.1ruin).
Fort: one unit per fort; `{x0,x1,z0,z1,x,z,k,name,owner,unit,ruin}`.

---
## 20. Scenario and victory

### 20.1 Scenario object
```
sc = { field? id, map, id, title, rule 'open'|'hold', time s, era, farm rect, forts[], point? {x,z,r,name,farm,def}, sight?, nt night, wx, tod,
       zones[2], mud?(t), cross? {x,z,r,name}, run?(sim),  sides[2]: { name, nat, home ±680, role 'meet'|'att'|'def', units[] } }
unit tuple = [kind, name, n, x, z, dir, form, fortIndex(1-based)|0, w?{g,G,job,at arrival s,dep,cx}]
```
Skirmish built by `skirm.build(W,c)` (skirm:50): men = art `max(2,round(4·size))*6`, else `max(big3|20, round(k.n*size))`; ≤16 units + one general unit of 9; funds 10000 default. Arrivals (`at>0`): `wait`, soldiers alive 0/st 99 until arrive().

### 20.2 field() - skirmish, 1 Hz (L311-321)
```
str[s] = Σ n*cost/k.n over ok units (no generals) / Σ n0*cost/k.n
point (rule hold): power in radius r = Σ n*(inf 1, big 9, other .8) of ok non-artillery units
   capture: garrisoned farm → instantly its garrison side; else ratio>1.7 and >30 for 20 s
   attacker owns it and defender power ≤ .4*attacker within r+30: hold++ ; else hold=0 or paused
end: both str<.34 → higher wins (<.02 apart: draw 2) ; one <.34 → loses ; hold>=60 → attacker ;
     t>=time: point → defender, else |Δstr|<.05 draw else higher
```
`over={win:0|1|2,why}`.

### 20.3 Waterloo (L303-308, wat:55-72)
Farm r 82 around (−22,−6): 1.6× and >20 for 18 s. Crossroads (17,−250) r 60: 1.7×, >30, 20 s, default owner 1. French win: both held 80 s uncontested (allied power ≤.4 within 100 m) or allied strength <.34 (weights inf 1, cav 2.2, art 2.5; arriving units count fully; Prussian job `pru` excluded). Allies win at 960 s or French <.34.
Arrivals s: 兰伯特 271, 内伊 300, 亚当 399, 近卫军 507, 普军 702 **[derived from the KEY clock table wat:6]**. Prussians: French −9 morale, allies +8. Two of five Guard units not ok: all French −26 (once). Farm garrison 13 rounds/man; at 0: `spent`, −22 morale. `mud(t)` 1 before 300 s then .45.
Waterloo ground has no `gc` (`tac=false`): terrain rules, keep/via/hiding are off and farm geometry is hard-coded. **[advice]** port only the `tac=true` branch and give Waterloo a ground-code grid.

---
## 21. KIND field dictionary (data.js, eras*.js, merged by data:53-57)

| field | type | used for |
|---|---|---|
| cls | inf cav art gen | |
| n, cost, tip, label, nat | | men per unit at size 1, price, text |
| ranks | int | line depth; >4 → easier to hit |
| range m, reload s, acc | | 0 range = no missile |
| atk, def, mor, spd | | melee, morale start/cap, speed factor (default 1) |
| skirm | 0/1/2 | 1 skirmisher type, 2 may also disperse |
| nosq | 1 | cannot form square (no bayonet) |
| pike, spear, sar | 1 | pike block, spear wall, sarissa (long pike) |
| wall, stake | 1 | shield wall, stakes |
| shd, steel | 1 | shield men; sword-and-buckler vs pikes |
| lance, acav, fury | 1 | lance charge; anti-cavalry weapon; wild charge |
| fd | int | ranks that can fire (default 2; mounted 4) |
| proj | arrow bolt jav stone bola | missile type; absent = firearm |
| pen | exponent | armour piercing: effect = parr^pen (.3-.8, default 1) |
| parr | .2-1 | arrow pass-through of armour+shield (lower = better armour) |
| pbul | .76-.95 | same for bullets |
| jn, pil, dryT | int,int,text | thrown weapons per man; heavy javelin volleys; message when out |
| big, hp, scy, crew, nsh, rel, chis | | §16 |
| walk | 1 | general on foot |
| mg, gun, model, set, look, noflag, bolt, ns, bl, rc | | MG; models/visuals; ns = smokeless |
| w, wv, vs, not, eras | | AI purchase weights and availability |
| am R kp nb fe tf dud can pen_ sm near lob shot | | §14 |

Typical ranges seen: inf atk .64-1.98, def .72-1.66, mor 58-130; cav atk 1.4-2.9, def 1.0-2.4. Class defaults: eras.js:3 (inf range 120 reload 15 ranks 3 mor 88; gun 560/18/.9; cav atk 2 def 1.5 mor 86; gen atk 1.6 def 5 mor 100), eras5.js:6 (ELE lance reload 4.5 rel 2 jav parr .8 pen .6; CHA reload 4.5 rel 1.9 parr .85).

Example records (data:6-40): fr_line 160 men, 760 cost, 3 ranks, 120 m, 15 s, acc 1.0, atk 1.1, def 1.01, mor 90; br_line 138/690, 2 ranks, 14 s, 1.06, 1.02, 1.02, 92; br_rifle 72/680, 185 m, 21 s, 1.55; fr_cuir 52/670, atk 2.15 def 1.95; fr_art 24/840 (4 guns), 680 m, 17.5 s, 1.03.

---
## 22. (a) What to export by running JS in the browser

The page must be served by the game's own origin (ES modules, relative imports). Everything here is DOM-free unless noted.

| call | gives | shape / size |
|---|---|---|
| `await import('./js/data.js')` → `KIND, NAT, ERA, FAME, kinds, nats, SCEN` | all unit stats after merging | JSON, ~several hundred records; includes ww eras; drop functions (`SCEN.run, mud, next, clock, hist`) |
| `./js/guns.js` → `ARM, SHOT, GUNS`; already merged into KIND | | JSON |
| `./js/ruin.js` → `PH, FT, HARD, pen`; `./js/ruinmat.js` → `WMAT, wallOf(W,h)` | shell/wall physics; `wallOf` per house on each map | JSON |
| `./js/tac.js` → `TV, COV, GNAME`; `prep(W)` then `W.nv.pas/hz/bar`; `route(W,x0,z0,x1,z1,k)` for golden path tests | | 16×6, 16; pas list; u8 88², u8 350² |
| `./js/limber.js` → `TW, TWW, towOf, PITCH, LG, HK, R0, SIDE, curve` | | JSON; curve() golden tests |
| `./js/big.js` → `BR` ; `./js/sim.js` → `A, DT, World, Sim` | | |
| `./js/maps1.js` → `desc(id), lid(w)`; `./js/land.js` → `new Land(desc(id))` for each `FAME[era][i]` | height `h` f32 n×n on `axis` f32[n]; `gc` u8 350², `crop` u8 350² (÷100 = m); `sf.*` f32 350²; trunks `tk` f32[3k]; boxes `bx[] {x,z,c,s,w,d,h,r,y,lo?,bar?,thin?,hs}`; houses `hs`; bridges `bd`; fords `fd`; rivers `rv`; walls `wl`; forts `fts` | ~1-2 MB binary per map |
| resampled height: loop `L.h_(x,z)` (no bridge/wall hop) and `L.y(x,z)` on a regular grid | simplest for Godot | e.g. 1401² f32 at 1 m |
| `./js/skirm.js` → `build(W,c), fill, deploy, men, zone, point, mapOf` | scenarios and deployment golden data | JSON tuples §20.1 |
| calibration runs: `Sim`, `commander` (ai2.js) | results | see below |

Calibration harness (pattern of eramat.mjs, duo.mjs, ladder.mjs; run in browser or a Web Worker):
```
const s=new Sim(W, scen, seed); [A0,A1]=[0,1].map(k=>commander(s,k,'std',1));
while(!s.over && s.t<1300){ s.step(); A0.step(); A1.step(); s.ev.length=0 }  → s.over, s.str, per unit n,morale,kills,state,fled
```
Record at least: (1) duels per era for every kind pair class: shoot at 50/80/110 m, charge vs stand, mutual melee (duo.mjs style: `still=20`, seeds s*7+1, stop at 300 s or first rout): time, losses, morale, winner; (2) shots fired and hits per distance bin per kind (count `ev` k `shot`/`die`); (3) full AI battles: nation-pair win table, equal funds; (4) shell effect: kills per round vs form and distance; (5) march/turn/form-change timings (drill.mjs); (6) time series at 1 Hz of n, morale, fat, dis, engaged for ~20 reference battles.
No numeric results are stored in the files I read; they must be generated.

Event stream `s.ev` (consumed by view/audio): shot{i,d,u,p,r} aim die{i,how,d} cannon{x,y,z,d,can,u} mg dirt burst{t,s,x,y,z} hit fall raze roof core fire heat pila charge{u} hurt mad gore seat hdie mor{u,w} msg{side,s,good,u,big} over{win,why}.

## 23. (b) What must be rewritten by hand
All logic of §3-§20: SoA soldiers, hash grid, formations + assignment (replace `tidy` O(n²) by the same rank/lateral sort + local swaps), command delay, slot following and small-step behaviour, column snake, press(), melee, fire cycle, artillery and limber teams (Dubins), A*/flee fields, morale/rout, victory for N factions, destruction. Terrain generation can be skipped entirely by exporting Land.

---
## 24. Two-side assumptions (must change for 2-8 factions)

| where | assumption |
|---|---|
| L22, L303-321, skirm:50 | `scen.sides[0/1]`, `kills=[0,0]`, `str`, `hold`, `over.win` 0/1/2 with 2=draw, `1−def`, `1−win` |
| L305 | farm capture counter `F.cap` uses the sign for the side |
| L304-314 | presence arrays `[0,0]`, ratio tests between exactly two sides |
| L71, L196, L224, tac:64 | `home` = ±680: home edges only north/south; flee fields cached for 2 edges (`K=hz>0?1:0`); rout heading 0 or π; rally facing π/0; leaving forts north/south |
| L99-102 | one scalar `u.seen` / `hidden(u,side)`: being seen by any enemy = seen by all. Need per-faction bitmask/timers |
| L195 | enemy-rout bonus +4 goes to every unit with a different side |
| L178-191 | `side!==side` = enemy: no alliances, neutrals |
| big:10, 20, 38, 60 | `eles=[0,1]`, kill credit/`good` = `1−side` for mad beasts, chisel, wrecks |
| L180,190,191,195, ruin:84-87 | message `good:1−side` |
| skirm:12, 27 | two deployment zones, dir = π or 0 |
| ai/commander | `commander(sim,side)` compares own vs `1−side`; roles meet/att/def |
| L184 | pilum limit counts throwers per target over all enemies (fine, keep) |
| L193 | outnumbering sums all enemies within 60 m, even if they fight each other - should count only those engaged with this unit |

`near[u]` lists, target scoring, press(), at(), around2() already work with any number of sides.

---
## 25. Converting 10 Hz constants to 20 Hz
Decay/lerp a per tick → `1−√(1−a)`; decay factor f → `√f`; chance p → `1−√(1−p)`; per-tick clamps and per-tick displacements halve; "every k ticks" → double k.

| quantity | 10 Hz | 20 Hz |
|---|---|---|
| recent / shock decay | .985 / .97 | .99247 / .98489 |
| u.speed lerp | .25 | .13397 |
| anchor velocity smoothing, small-step turn gain | .5 | .29289 |
| V lerp cav / foot acc / foot dec / terrain cap, side step | .2 / .32 / .45 / .4 | .10557 / .17538 / .25838 / .22540 |
| turn gain walk / stand | .65 / .6 | .40839 / .36754 |
| fire start free / volley | .055 / .6 | .02789 / .36754 |
| chisel; tree hit per substep | .012; .017 | .00602; keep per metre (1.7 % per ~1.6 m) |
| turn clamps .17-.36, column .22, gun .045 | rad/tick | half |
| push limit `V*DT*1.15+.02/.06` | per tick | half the constant |
| crawl out of water | .13 m/tick | .065 |
| amok wander .055, edge turn .04 | rad/tick | half |
| vis, fight, guns, closeUp, calm skipping | 5, 4, 5, 8, 3 ticks | 10, 8, 10, 16, 6 |
| MG rake 3 picks/tick | | 1.5 → alternate 1/2, or real rounds |
| ledger ×.93, objectives, fear, burn | per second | unchanged |

---
## 26. [advice] Mapping to the universal physics model
The web game has no physics for small arms, arrows, blades, horses or bodies: only probabilities. To keep same-era balance, treat the web formulas as calibration targets.

1. **Target curves.** For each kind compute `P_web(d)=p(d)*acc` (§12.3) against its same-era opponents in line, with typical fatigue 0. Hits = casualties in the web game (no wounds).
2. **Dispersion fit.** With a man silhouette H≈1.75 m, frontal width ≈.5 m, file spacing .78 m, R ranks: `P ≈ q·[1−(1−.5/.78)^R]·erf(H/(2√2·σ·d))` for a wide line, times P(incapacitate | hit). Fit per kind `σ` (rad) and `q` (fraction of men really aiming/no misfire). A single σ cannot match both 20 m and 120 m; two parameters plus real drop/drag are needed. Check form factors: the geometry should by itself give column/square > line > skirm (.42); correct the rest in `q`.
3. **Armour.** `parr`, `pbul` become plate/shield coverage+thickness; `parr^pen` for same-era bows gives the required pass-through fraction; e.g. parr .42, pen 1 → 42 % of hits effective; shield wall frontal ×.42 (javelin ×.68); `pin` = shield removed for 45 s.
4. **Reload/fire rate.** Keep `reload` and the cycle in §12.2 as skill parameters.
5. **Melee.** Keep swing rate (1.35+.7r s; galloping .55+.7r) and tune hit×lethality to `.15*at/df`; matchup multipliers in §10 (pike reach, steel vs pike, square vs horse .13) should come from reach, mass and refusal behaviour; verify against the table.
6. **Artillery.** Real v0 from PH replaces V=240; dispersion: azimuth `tri*.0095/acc` (sd .0039/acc rad); web vertical noise is a velocity error `tri*2.4` m/s at 240 m/s (sd ≈.0041 rad, not scaled by acc). Energy budget "7 minus 1.5 per man" ≈ 4 men per ball: calibrate body retardation. Burst: `kp`, `R` → TNT+fragments fit; shrapnel `nb` balls in a cone of half-slope .17-.25, 25-34 m deep.
7. **Cover.** COV values may double-count if trees, walls and works physically stop projectiles. Use one or the other per ground code (bushes, rocks, paddies have no geometry → keep a factor).
8. **Morale is per unit and only sees deaths (100/n0 × 1.25-1.55)**; if the new model has wounded men, count incapacitated = web death.
9. **Friendly fire/obstruction.** Web: friends never hit, only the coarse `blocked()` test. With real projectiles keep blocked() as fire discipline and decide explicitly whether friendly hits count, or same-era ranks firing over each other will change balance.
10. **Elephants/chariots.** hp 1-damage units ≈ one melee/arrow kill; javelin 1.6, bullet 1.5, elephant 3.4, cannon = dead.

## 27. (c) Pitfalls
- Lateral axis: slot `a` positive = man's left (x right-handed world); `mo` 3 = left. Do not mirror formations.
- Changing a unit's front is a re-assignment, not a rotation; `still`, `dis`, `tc` gates control firing readiness (still>.9, dis<2.2) and shield wall/stakes. Losing these gates changes balance more than any damage constant.
- `run` causes fatigue even while standing (inf .0088/s): AI/UI clear it.
- `engaged` needs more than max(2, 3 %) men in reach; it blocks shooting, reload and gun service.
- `canFire` depends on `u.tgt`, chosen every 4 ticks by unit distance, but damage uses man-to-man distance with "nearest of 4" bias: effective range is shorter than the centre distance.
- Musket ammunition is unlimited; only guns, `jn` darts, `pil`, and one Waterloo garrison run out.
- Shots beyond range+25 m are fired but do nothing; hits are decided at launch (arrows are not dodged or intercepted).
- Shell speed 240 m/s in flight vs PH speed for walls: two inconsistent velocities on purpose.
- Unit-order bias, shared RNG and immediate kills: results are not reproducible after threading; compare statistics (many seeds), not traces.
- Calm units update every 3rd tick; `dis` of skipped ticks ×.98.
- Dead code: `u.smoke`, `u.nw_`. `u.ammo` 60 for non-artillery is never used.
- Hash cells exclude nothing for big; radius queries up to 11 m use a 7×7 cell window.
- Waterloo branch (`tac=false`) duplicates path, fence and garrison code; skip it.
- `World.y` uses triangle interpolation (split f+g<1) on a non-uniform axis: 3 m cells inside ±600, growing outside. Land.y adds bridge decks and up to .95 m over low walls; use the same surface for projectiles and feet or men will clip.
- File sizes are small but dense: magic numbers appear in many ternaries; keep them in one constants file with the same names as here.

### Suggested C# phase layout [advice]
```
Tick(20 Hz): 1 hash (parallel count sort)  2 perception (every 10)  3 unit orders/goals/nav (parallel per unit, read-only soldiers)
 4 soldier steer+move (parallel, reads prev positions, writes next)  5 contact/melee → damage list  6 fire control → projectile spawn list
 7 projectile substeps (parallel) → damage list  8 apply damage in (projectile/soldier id) order  9 unit aggregates: n, dis, engaged, recent, morale
10 rout/rally, objectives (1 Hz)      RNG: per soldier/projectile counter-based hash(seed,tick,id,purpose)
```
