# 千年战阵 port spec — AI commanders, controls, interface (ai_ui)

Source root: `D:\Claude\Test1-main\game\`. References are `file:line` (lines are very long; one line often holds several rules).
Read in full for this spec: `js/ai.js ai2.js w1_ai.js w3_ai.js aim.js input.js main.js setup.js ui.js w1_ui.js w3_ui.js grp.js strip.js hours.js skirm.js w1_sk.js wat.js data.js plan.js chart.js w3_car.js` and `index.html`. Naval UI (`nv_*.js`) was NOT read.

Items marked **[PROPOSAL]** are design advice for the port, not facts from the source. Everything else is what the source does.

---------------------------------------------------------------------------

## 0. Conventions

| Item | Value |
|---|---|
| Units | metres, seconds, radians |
| World | x east, z south, y up. Minimap/map image = 1240 x 1240 m square, x,z in [-620,620]; north (z=-620) is up |
| Order clamp | formation AI x±585 z±590; squad orders ±588; heli ±575 |
| Heading `dir` | forward = (sin dir, cos dir). 0 = +z (faces south), PI = -z (faces north). Godot node facing -Z needs `rotation.y = dir + PI`; a mesh authored facing +Z needs `rotation.y = dir` |
| Sides | 0 = south (home z=+680), 1 = north (home z=-680). `f` = forward sign on z: south -1, north +1. `fd` = PI for south, 0 for north |
| `wrap(a)` | to (-PI, PI] |
| Sim tick | DT = 0.1 s (10 Hz) in the source, target port 20 Hz |
| AI rate | exactly 1 Hz per commander. All `cd`, `hold`, `idle`, `back`, `ct`, `sq` counters below are AI steps = **seconds** |
| `skill k` | 从容 .55, 标准 1, 严酷 1.35 (main.js:23,32). 从容 also subtracts 12 morale from every computer unit at start (main.js:21,32). 副官代管 (autopilot of the player's own army) always k=1 |
| `style` | 'std'; 'rush' and 'passive' exist for tests only |

Unit fields the AI and UI read (names from the source):
`id, side, cls(inf|cav|art|gen|veh|air), kind, k(=KIND row), n, n0, o(first soldier index), x, z, dir, hw, hd (half width / half depth), form(line|column|square|skirm|garrison|battery), state(ok|rout|gone), order{t,...}, charge(bool), run, speed, still(seconds stationary), morale, mt(trend), ml{reason:amount}, fat 0..1, dis(disorder), engaged(>0 = melee), recent(recent losses), tgt, tgtD, canFire, will(fire at will), volley, spent(out of ammo), ammo, seen(seconds since any enemy saw it), pk(pike formation effective), sp(spear), ha(horse archer), hs(on horse), big('ele'|'ch'), guns[], wait(not arrived), ai{}`.
Squad eras add: `sup(suppression 0..100), cvr(cover 0..1), hin(house assigned), as(house assault state), hm(floor mode 0 all/1 upper/2 ground), mode('auto'|'cr'|'pr'|'st'), dgr, mv(moving), path, V(vehicle table row), pt(part damage), wp[](weapons), cr[](crew), hp, imm(immobile), fir(burning), inV(riding in), brd(boarding), car[](passengers), unl[](unloading), A(aircraft row), pl[](aircraft), as('ready'|'in'|'out'|'rearm'|'gone'), mis, rt(rearm done time), hj(heli job)`.

Era flags: `sim.ww` true for ww,w2,c6,c8 (squad sim); `sim.cw` true for c6,c8.

---------------------------------------------------------------------------

## 1. Battle loop and AI scheduling

main.js:59,63

```
frame(dt): dt=clamp(raw/1000,.001,.1)
  acc += running ? dt*(state=='over'?1:speed) : 0         // running = !(play && paused) && state!='setup'
  n=0; while(acc>=DT && n<10){ step(); acc-=DT; n++ }  if(n==10) acc=0   // drop time when too slow
  alpha = min(1, acc/DT)                                   // render interpolation px->x
  ui.tick() every 0.2 s real time; banners, tooltip every frame
step(): sim.step(); ai[0]?.step(); ai[1]?.step();
  for e in sim.events: view.event(e); audio.event(e) unless menu/setup;
     if play: 'mor'->chip on banner, 'msg'->log, 'over'-> state='over', result screen after 2600 ms
  every 10 ticks in play: watch() warnings, drop dead units from selection
```

AI step guard: `tick % 10 === (side ? 3 : 7)` (ai.js:13, ai2.js:30, w1_ai.js:12). Sub-cadences inside the squad AI, all derived from tick modulo:

| Source test | Real cadence | Used by |
|---|---|---|
| `tick%30===(side?3:27)` or T<2 | every 3 s | `guns()` |
| `tick%30>9` → skip | acts once per 3 s | vehicle move re-order |
| `tick%50<10` | once per 5 s | wave-1 squads reinforce |
| `tick%50>9` → skip | once per 5 s | loaded APC re-order |

Port rule: use `tick % 20 == phase` for the 1 Hz step and a per-commander step counter `n` for the 3 s and 5 s cadences. Do not keep raw tick modulo.

Commander factory (`w1_ai.js:5`): `sim.ww → WGen`; else `ai2.js:5`: `sim.sc.field → General`; else Waterloo `AI`.
Main menu background battle runs two Waterloo `AI`s without fog.

RNG: `General` and Waterloo `AI` draw from the sim RNG `S.r()` (changes the sim stream); `WGen` has its own LCG `seed = side*17+3; seed = seed*16807 % 2147483647; r = seed/2147483647` (w1_ai.js:7,9). Setup army filling uses `Math.random`. **[PROPOSAL]** one seeded stream per commander, separate from combat.

---------------------------------------------------------------------------

## 2. Orders a commander (human or AI) can give

`sim.cmd(unit, order) → bool`. Refused when state!='ok', n<1 or battle over.

### 2.1 Formation eras (sim.js:78-84)

| `t` | Fields | Meaning |
|---|---|---|
| move | x,z,dir?,run,files? | march; `files` = frontage in men |
| attack | target(id), charge, run | charge=false: close to fire range; charge=true: melee |
| bomb | x,z,r=9,h?(house),F?(fort),run | artillery only: fire on an area or a building |
| halt | | stop |
| form | form: line,column,square,skirm | change formation |
| garrison | fort(index, default 0), run | enter a fort |

Direct flags (no order): `u.will` fire at will, `u.volley`, `u.run`, `u.want` (heading to turn to while standing).

### 2.2 Squad eras (w1_sim.js:68-72, w3_car.js, w3_heli.js)

| `t` | Fields | Applies to | Meaning |
|---|---|---|---|
| move / garrison | x,z,dir?,run,face?,rv? | all ground | clamp ±588. If the point is a house with seen enemies → automatically a house assault. `face` = everybody faces `dir`; `rv`=1 reverse (vehicles) |
| attack | target,charge,run | all | squads close to a stand-off: art .8*range; sniper 330; AT man 72% of launcher range (ww 110, w2 150); assault 55; flamethrower 18; others 135 (w1_sim.js:75) |
| bomb | x,z,r,h | guns, tank guns, armed helis | moves up if d > .97 range, to .85 range |
| halt | | | re-post under cover within R=9 |
| stance | v: cr,pr,st | foot | toggles back to 'auto' if already set |
| floor | v: 0,1,2 | foot in house | whole house / upper / ground floor |
| call | x,z,dir | fixed wing | ground attack run |
| cap | x,z,dir | fighters | air patrol; ring radius 235, alt 235, intercept radius 560, time 200 s (`CAP={a:235,b:180,y:235,r:560,t:200}` w1_air.js:7) |
| load | v(vehicle id) | foot | board |
| unload | | carrier or passenger | get out |
| pick | target | carrier | drive/fly to a squad and load it |
| land | x,z,un | helicopter | land; un=1 unload everybody |
| lift | | helicopter | take off |
| home | | helicopter | fly back to rearm |

A riding squad that gets a move/attack order dismounts first, then executes (w3_car.js:49).

Deployment-only calls: `put(u,x,z,dir,files|{t})`, `shape(u,form)`, `lodge(u,fort)`, `embark(u,v)`, `disembark(u)`, `free(slot)`, `vis()`.

Query functions the UI needs (must exist in the new sim with identical results to combat code):
`near[u.id]` sorted `[{e,d,l}]` (l = line of sight now); `reach(u,e) → {d, gap(<=0 in range), los, arc, block(friend in the way), face 0 front|1 flank(>1.1 rad)|2 rear(>1.9 rad)}` (sim.js:150); `rays(u,x,z,dir,h,n,R) → per segment 1 clear | 0 terrain blocks (squad version returns 0 clear / 2 blocked) | 2 friend blocks`; `fan(u,e,d)`; `blocked(...)`; `swall(u)` shield wall ready = k.wall && line && still>2.5; `staked(u)` = k.stake && line && still>16; `fearful(u)` horses afraid of elephants; `lanes(e)`; `why(u)` morale reasons with amount>1.6, sorted; `hidden(u,side)` = u.side!=side && u.seen>4 (sim.js:102,148-164).
Fire fan half angle: .75 rad, artillery .62, square/garrison all round; garrison range +40 m.

---------------------------------------------------------------------------

## 3. AI generation 2 — `General` (skirmish, 14 formation eras) — ai2.js

This is the balance reference for same-era formation battles. Port 1:1 in a local frame (section 15).

Helpers: `shy(k)` = skirm===1 && (range>150 || proj) (fights dispersed); `far(k)` = range>150 && !proj; `worth(u)` = cost/k.n*u.n; `foot` = cls inf; `ok` = state ok && n>0.
Enemy list `E` = enemies with n>0 and `seen<8`; own list `M` = state ok.

### 3.1 Constructor (l.9-24)
```
role = sides[side].role ('att'|'def'|'meet'); pt = sc.point
mode = role=='att' ? 'adv' : 'hold'
u.ai = {hx,hz,hd (deployment place), cd:0, job, lane:x}
job (foot only): garrison->'fort'; shy->'skirm'; more than 38 m behind the foremost foot->'reserve'; else 'line'
no 'line' at all -> all reserves become 'line'
meet && sc.near(fort within 150 m of centre) && >=3 foot: one battalion gets 'farm'
        (k.skirm first, then smallest |hx+22|)
nation 'zu': foot with k.spd>1.1 sorted by x, if >3: outer max(1,count>>2) on each side horn=-1 / +1
gun  = Σworth(own art) - Σworth(enemy art)          // reads the TRUE enemy army
deep = some own foot has no range weapon
wait = own art && gun>350 ? 130 : own art && gun>=0 ? 55 : 18        // seconds before advancing (meet)
eras bz ia gp rr re em hm lm bx only:
  bow(L)=Σ over foot with proj: worth*(range/125)^2 ; bow(own)>1500 && >1.5*bow(enemy) -> wait>=150
  shooters>35% of own worth && enemy shooters<8% -> wait>=420
  har = horse-archer worth >22% of own && bow(enemy) < .62*horse-archer worth -> wait>=190
```

### 3.2 Per-step picture and stance (l.30-43)
```
T = t - t0 ; cd-- for every unit with cd>0
L = foot not garrison; F = L with job line|skirm; B = F or L or M
zf = median of z*f over B (index len>>1 of descending list); mx = mean x of B
K = E ok, not gen, not garrison; H = K without cav; Q = H or K
ec = {mean x, mean z, w = max|x-mean|} of Q; if none seen: centre of enemy zone, w=120
gap = min forward gap K to zf (9e9 if none); close = min distance any K to any M
att : mode = T>12 ? adv : hold
meet: lead = str[me]-str[foe]                                          // true strengths
      hold->adv if T>wait && (close>170 || T>wait+70 || lead<-.05)
      adv ->hold if K && lead>.12 && close<150 && some enemy foot order!=hold && T<600 ; wait=T+60
def : if close<118: cm=T+22 ; mode = T<cm ? adv : hold                 // 22 s counter-attack window
lost = def && point && (owner!=me || cap>4)
rush: every holding non-art, non-gen, non-garrison unit charges the nearest ok enemy
then per unit: inf / cav / art / gen
```
`go(u,x,z,dir,run,files)`: clamp; skip if already moving to within 9 m of it with the same run flag; skip if holding within 5 m and |Δdir|<.3; else cmd move.
`threat(u)` = nearest enemy ok cav within r: r = 165 if it charges or targets u; 125 if speed>2 and cos(angle to u)>.6; else 62.

### 3.3 Infantry decision list `inf` (l.45-71) — first match returns
Let `pk=u.pk`, `mel = !k.range || spent`, `hard = nosq ? -14 : atk>1.3 ? 14 : 0`, c=threat.

1. garrison: nothing. spent && job skirm → job line.
2. c && staked && not engaged: stay (keep shooting).
3. c && (pk or spear) && form!=square && not engaged: unless enemy foot <45 m, and only if c.d<135: halt; if !nosq and another enemy cav within 130 m from a direction >1.3 rad apart, and r()<.6k → square, sq=6; else face c (`want`). return.
4. c not big && nosq (no bayonets) && not engaged: P = nearest own pike/spear foot. P.d<150: if hide<=0 and c.d>34 → run to P + unit(c→P)*23 (behind P as seen from the cavalry), final heading back toward the cavalry, hide=9. No P within 150: if mel && c.d<66 && cd<=0 → charge the cavalry, cd=26, return. Then in both cases while hide>0: hide--, return.
5. c not big && not square: unless (enemy foot <70 && c.d>110), with probability .75k per step: halt + square, sq=6, return.
6. already square: c → sq=7; else --sq<=0 → form skirm (job skirm) | column (adv && !deep && no enemy <130) | line. return.
7. c is big, not pk, not skirm: slow = ele ? c.d<16+e.hd : e.speed<2.6 && c.d<34. slow && cd<=0 && morale>30 → charge, cd=24. c.d<95: column→line; halt (unless charging a target <40 m); face it; return.
8. engaged && charging: return.
9. N = nearest ok non-gen enemy; v = nearest visible (LOS) non-garrison non-gen.
10. Bayonet: !mel && N.d<78 && N foot && not garrison && fat<.6 && cd<=0 && N.morale < 44+hard && own morale > N.morale + 12 - .7*hard → charge, cd=25.
11. N.d<62 && N is art && cd<=0 → charge, cd=20.
12. charging && cd<8 → halt. Still charging → return.
13. job skirm → 3.7.
14. nosq shooters: back>0 → back--, return. N foot without range <46 m && cd<=0 && some own melee foot within 130 → run back 48 m, back=7, cd=20.
15. job farm → 3.8.
16. `lost`: the 3 nearest foot to the point + reserves: enemy e nearest the point, if e.d<P.r+40 && |e-u|<95 && morale>42 && cd<=0 && not garrison → charge cd=24; if P.farm && enemy in fort → storm; else unless visible enemy <85 → go (P.x+(id%3-1)*34, P.z-14f), run if >40 m away.
17. deep && nosq && !mel → `slot()`; if true return.
18. mel → `brawl()`; if true return.
19. mode hold → `stand()`; else `push()`.

### 3.4 `slot` — blocked musketeers look for a gap (l.73-75)
```
fs>0: fs--; if still moving return true
if tgt or engaged: blk=0, return false
e = nearest ok enemy (no gen, no garrison) within range+55; none -> false
if d<.95*range && !blocked(u,e): blk=0,false
++blk<4 -> false ; blk=0
search i in[-8,8], j in[-1,4], point = (x+11i, z+f*11j); d=dist to e
 reject d>.9*range; d<48 if e has no range; overlap with friends ((hw+hw)*.92, hd+hd+3); blocked from there
 score = move + |d-72|*.25 ; best < 70
found: job='line', hx,hz=there, fs=12, go (run if score>30), true
```

### 3.5 `brawl` — foot without missiles (l.77-79)
```
pike = u.pk||u.sp
target = enemy (ok, not gen/cav/garrison) minimising d + 30*(friends already attacking it)
hot = u.recent>6 ; hold = mode hold
R = (horn || !pike && far(e)) ? max(112,.8*e.range) : hold ? (pike?50:78) : (pike?92:112)
if hold && spear && shield wall ready && e has no range: hold=0, false          // wall waits
if d>R && !(hot && d<135): hold=0, false
hold++
go = !pike || holdmode || d<58 || hot || hold>14 || e.morale<66 || e is art || no own 'line' unit has range
if go && cd<=0 && morale>26 && (!pike || e.pk || fat<.85): column->line; charge(run = !pike || d<42);
     cd = pike?46:40; true
if !holdmode && moving: halt
return !holdmode
```

### 3.6 `stand` / `push`
stand (l.81-87):
```
reserve: a broken 'line' unit not yet relieved (rel) -> take its hx,hz, job='line'
meet first time (set): hx,hz = current place
v.d < (far? .92*range : max(92, proj ? .85*range : 0)):
   ensure line, halt
   def && v.d<80 && v foot && cd<=0 && morale>58 && fat<.5: hold++ ; hold>30 && v.morale<58 && own>v+8 -> charge cd 30
   return
def && nothing within 165 && morale>45: enemy foot within 330 that another friend has within 105 -> go 84 m from it on own side, run if >150
return to (hx,hz) if >9 m (run if >90); column holding -> line
```
push (l.89-100):
```
set=0
reserve: joins (job line) when a line unit broke, or close<110 && T>wait+(k>1?70:120), or no line left; else follow at zf-85 on its lane
att && fort of the point held by enemy: 3 nearest line units storm it (unless visible enemy <80)
fr = far? .86*range : 118
v.d<fr:
  not line && v.d<fr-6: halt, form line, face, hold=0, return
  line: hold++ ; halt if moving
     v.d > (far? .64*range : 90) && hold>8 && holding && dis<1.2 -> attack (advance firing)
     q = atk>1.3 ? 26 : 75 ; !nosq && foot && hold>q && morale>50 && e.morale<(q<50?84:62) && v.d<150 && cd<=0 -> charge, cd=30, hold=q/2
  return
hold=0 ; if order attack return ; line && !deep && no enemy <150 -> column
own forward > zf+45 && gap>60 && moving && no enemy <150 -> halt                 // do not outrun
horn, X=ec.x+horn*(ec.w+95), while |u.x-X|>40 and (ec.z-u.z)*f>-20: go to (X, ec.z-20f), run when (ec.z-u.z)*f<330, return
lane = ec.x + clamp(lane-cx, ±(ec.w+50)) ; x = u.x+clamp(lane-u.x,±70) ; z = ec.z
n = nearest ok non-gen non-cav non-garrison: n.d<260 -> x = deep ? u.x+clamp(±30) : n.x ; z = n.z
else att point not ours && (gap>120 || no E) -> (P.x+clamp(lane-cx,±90), P.z)
else no enemy at all -> z = clamp(u.z+180f, ±560)
point ours && !n -> (P.x+clamp(lane-cx,±80), P.z+22f)
deep: x += room(u)     // Σ over friends within 26 m in z overlapping in x: sign*(w-|dx|)*.8 , w=(hw+hw)*.95+3 ; clamp ±45
go(x,z, facing it, walk)
```

### 3.7 Skirmishers `skirm` (l.104-110), R = range
Form skirm unless enemy <70. back>0 → back--, return.
Big animal within 24+hd && cd<=0: run 46 m directly away, back 6, cd 5.
Foot closer than R*(jn .6 | .36) && cd<=0: run away 62 m (jn = javelin 36 m), back 9 (5), cd 6.
Visible within .88R: halt, face. 
Hold mode (except javelins in 'meet' after 4 s): go home if >14 m off, holding, no visible target in R (unless target at .85–1.5R).
ahead = own forward - zf; ahead > (jn 140 | 95) && no target within 1.6R → halt.
Target → stand at .72R from it, run if ahead < (jn 75 | 20). No target → (lane, zf+55).

### 3.8 storm / farm (l.111-112)
storm(fort garrison g): d = box distance. st++ while d<70. d<75 && cd<=0 && (g.morale<54 || g.n<.65 n0 || st>70) → charge, cd=60, st=20. Else attack-by-fire; d<62 && column → line.
farm: enemy inside: give up (job line) if ours, T>240, or enemy field unit <110 m; else storm. Empty → garrison (run).

### 3.9 Horse archers `bow` (l.114-118)
Charging: end when ct>24, or not engaged && ct>14 → ride 80 m away, back=9. back>0 wait. fat>.72 && nearest enemy ≥90 → halt/rest.
Pick max: `s = -.5d -13(foot outranging us) +24 foot|+10 art + .35(100-morale) -17*friends on it +18 current -14 shield wall +60 if d<48 +16*(parr??1)`; hold mode ignores d > (har?520:230).
None: adv → flank position (ec.x ±110, ec.z-90f). d<95 && own morale>55 && fat<.6 && e.morale<34 && not steady pikes → charge. Else attack (shoot).

### 3.10 Melee cavalry `cav` (l.119-126)
```
attacking: ct++ ; stop if ct>38 || fat>.8 || target foot (not art) >190 m beyond zf || target routed && ct>14
     -> ride to (mx±90, zf-75) running, back=26
back>0: back-- (‑2 more when holding) ; break early only if enemy cav <75
fat>.55: do nothing
hot = (har ? T>250 : close<150) || T>320 ; big = spd>1 (light horse)
candidates: not gen/garrison, d<=265 (art 340); horses afraid: skip targets with an elephant within hw+34; skip steady square (dis<2)
fl = angle off the target's front (0..PI)
s = {cav 70, art 86, inf 30} + .75(100-morale) + fl*(big?21:16) - .22d + 14 column + 34 skirm foot
    + rout(big? +4 : -14) + 18 engaged + 20*fat
  steady pikes / spears with morale>40 / stakes (dis<2): skip if fl<1.1 else -14
  nosq foot without spears: +22 (anti-cav weapon: +6)
  long-range foot frontal (fl<1.2, morale>40, not skirm): -42 ; horse archer: -26
  steady foot: skip while !hot && adv && not skirm ; morale>62 && fl<1.2: -(big?40:26)
  hold mode: skip non-cav >210 beyond zf
  art: -24 per ok non-gen non-art enemy within 75 ; !hot && T<60: -40
  lost && within 130 of point: +40
  enemy cav stronger (atk*def*n*(1-.4fat) < .62*theirs): -45 ; -22 per friendly cav already on it
charge the best with s>30
else adv: shadow the flank (mx + s*(90+line half width), zf-58) ; def: go home if >15 m off
```
beast (elephants, scythed chariots, l.128-130): attack ends at ct>(ele55|48), target gone && ct>4, fat>.9 → halt. fat>.8 rest. go = adv || close<(ele125|210) || !ele && T>25. range ele170/300. `s=60-d*(ele.4|.16)+.4(100-morale)+16 engaged+18 column-skirm(26|55)-pike front(46|80)-spear front 8`; target is an elephant: attacker ele −30 if the target has more hp per animal, else −6; attacker chariot −200. Target on horses: attacker ele +4 if the horses fear elephants, −20 if not; attacker chariot −60. −30 per own beast already on it; threshold ele 0, chariot −15. No target: adv → walk ahead of the line at zf+34 (ele) / +46, x drifting ≤30 m toward the nearest foot within 330; def → go home if >15 m off.
art (l.132): def holds until T=400. No target, holding, ammo: idle++; idle > (adv?16:45) && (zf - own > -30 || T>200) → if nearest enemy >230 advance 62 m and 15% toward ec.x.
gen (l.133): enemy non-art <72 → run back 72 m; else stand 42 m behind the mean of the 4 lowest-morale foot; move only if >30 m off, run if >90.

---------------------------------------------------------------------------

## 4. AI generation 3 — `WGen` (WWI, WWII, Cold War) — w1_ai.js

### 4.1 Constructor (l.7-8)
goal = point, else (enemy zone centre x*.4, zone centre z). Infantry sorted front to back: first 60% `ai.w=0` (wave 0), rest `w=1`. `ai={w,lane:x,nx:0,cd:r()*5}`. prep = att 14 s, meet 20+15r s, def infinite. hs = enterable houses. hx = mean own x. If any own carrier (capacity>0) → `cwInit` (5.1).
At battle start the enemy commander also runs `dig()` (main.js:23): moves units straight into houses inside its own zone: def = all infantry/MG within 70 m; others only MG, snipers, wave 1 within 34 m; def wave1/MG may use a house within P.r+45 of the point.

Lists: own `M` excludes aircraft, riders, boarding squads; foes `E` = not air, not riding, `seen<10`.

### 4.2 Stance (l.12-15)
```
zf = value at 30% of descending forward positions of own infantry ; zm = median
att : T<prep 'prep' ; own the point 'keep' ; else 'adv'
def : point lost or cap>3 'back' ; else 'hold'
meet: T<prep 'prep' ; p = enemy infantry moving within 130 m of one of my squads
      (lead<-.14 && T<900) || p > .45*|I| -> 'hold' ; else 'adv'
order of work: guns (3 s), air, hel, then each unit: aam->sam, inf, msl/ags->atm, mg, carrier->apc (if true stop), veh, gen->hq
```

### 4.3 Houses (l.17-32)
```
room(u,h): -1 if not enterable, gone, fire>.12, or a seen enemy inside; else count of free slots
worth: n=room; n<min(u.n,4) -> -1
   f = windows whose normal·threat > .35 ; w=min(1,n/u.n) ; q=min(1,f/max(2,min(5,.45*u.n)))
   = w*(.45+.5q) + (sniper|mg ? (multi storey .22 : .05) : 0) - (barn|hall ? .12 : 0)
den(u,R): best worth - .45*d/R , must exceed .42 , d <= R+h.r , optional forward limit
raid(u,e,h): G = Σ enemies inside (n_in/n)*n*atk*(mg1.25)*(1-min(70,sup)*.006)
   F = own infantry (no sniper/AT-rifle, not assaulting, sup<52, morale>40) within h.r+75, assault troops first
   A = Σ n*atk*(sto1.5) ; age = time since first raid try on h
   need = hold|prep 3.2 : age>70 1.45 : age>35 1.9 : 2.4 ; A<G*need -> no
   send up to min(3, F>2?F-1:F) squads, stop when sum>3.4G ; order attack charge run ; cd=8
```
`next(u,gx,gz,L)` — choose the next hop:
```
for angle in {-.75,-.38,0,.38,.75}, length in {.62L, L} (capped at d+6):
  reject |x|,|z|>580, nav cost>14
  bad = .35 per friend (or its move goal) within 15 m
  c = Σ quality of picked cover slots / u.n   (cover picker, R=15, needs firing slots)
  pr = (d - remaining distance)/L
  s = 1.15c + .62pr - bad - .0016|x-lane| - .5 if barbed wire
houses within 1.15L+r, pr>=-.25: s = worth*1.25*(enemy<330 ? 1 : .62) + .62*min(1.05,pr) - .0016|h.x-lane|
return best
```

### 4.4 Infantry `inf` (l.33-44), first match returns
1. Assaulting a house → leave to the squad leader logic.
2. Charging: stop (halt, cd=4) if no visible enemy, sup>70 or n<35%.
3. Visible non-vehicle enemy e at < (sto 62 | 42), sup<52, morale>34, not sniper/AT, cd<=0: e in house → raid; else F=Σ own inf n*atk within 70 m of e, G=Σ enemy n*atk*(mg1.6)*(1-.007sup) within 30 m of e (counts unseen ones too); need=(hold 1.5 | 1.12)/(sto 1.35|1); F>G*need && (e.sup>26 || sto || F>2G || routed) → charge, cd=6.
4. moving, cd>0, sup>46 or morale<36 → nothing.
5. hold/prep/keep:
   - enemy vehicle in LOS <55 while the nearest visible enemy is <30 m, and no AT weapon → stay put.
   - not in a house && cvr<.8, re-check every 16–26 s: den(R = 75 if not attacker and within P.r+90, else 42; in prep not more than 22 m forward) → move in, cd=6.
   - w==1, every 5 s, not prep: hot spot = nearest enemy that has one of my units within 90 m; if >120 m away hop (≤70 m) to 14 m behind the squad nearest to it, cd=8.
   - keep && w==0 && farther than P.r+30 → hop 55 m toward (P.x+.25*(lane-P.x), P.z), cd=5. return in all three modes.
6. (att and meet roles) wave 1 waits while zf - own forward < 46 and T<prep+75. Squad >72 m ahead of zm with no visible enemy <60 → cd=3 wait.
7. sniper: visible target <420 → stay; else only if >40 m behind zm hop 60 toward (lane, zm), cd 10; return. AT man (`foeV`): nearest enemy vehicle seen<9 → hop 60 toward it while >200 m, return; no vehicle: if ahead of zm-20 stay, else advance like normal infantry.
8. gx = P.x + clamp(lane-hx,±210)*(point .42 | .85), gz = P.z. Enemy h within 230 m (not behind by >40) replaces the goal: h<48 m and not sto → stop cd=2; if in a house and h<190: keep firing (16+10r)/k steps first.
   Reached (<22 m): no point → goal moves (x*.6, z+70f, |z|<=540); cd=6.
9. hop L = 44 if enemy visible else 62; cd = (5|3) + r*5/k. `run` = u.dgr || att && T<75.

### 4.5 Others
- mg (l.46): not adv, not in house, cvr<.8 every 25 s: den(38). Visible enemy <430 → idle=0, stay. adv/back: idle>14 && gap>55, or gap>150 (gap = zm - own forward) → next() toward (.7*lane+.3*goal.x, z+f*min(110,gap)), L=min(100,gap), cd=12. sup>45 → do nothing.
- hq (l.47): 52 m behind zm at mean x, if >45 m off; cd 8.
- AA vehicle `vaa` (l.50): stops for ground targets <260; stays 58 m behind zm; cd 7–11.
- veh (l.51-53): retire (once) 150 m behind zm when main gun (cal>=37) is out or half the crew is down, not immobile. AA→vaa, Cold War→veh3.
  Move re-order only every 3 s. hold/keep: attack an enemy that is within 110 m of a friend and 60–330 m from me, cd 10. adv: without infantry within 100 m do not go beyond zm+30 (except wheeled); target within 260 m (machine guns count as 70 m closer; guns and vehicles in LOS <330 first) → attack cd 12; else 70 m steps to (P.x+(lane-hx)*.35, P.z), cd 6.
- guns (l.55-57, every 3 s): visible target after T>8 → sim picks it (cancel bomb). ammo<14 stop. lob guns during prep and until prep+30, or running mission <26 s: bomb `known()` target r=9 or a house. adv: >260 m (mortar) / >520 m (gun) behind zm and no target → move 120/150 m, cd 30.
- known (l.59): trench points every 24 m on enemy half, pillboxes, seen enemies (double weight), the point; needs near+10<d<.95 range and no friend within 34 m; score = 60r - .22|dx goal| - .06|dz goal|.
- air (l.61): T>=16, one sortie per 9/k s. Per ready aircraft: fighter and enemy aircraft up: r<.35k → cap over them; else r<.16k: target `s = {art 70, veh (bomber 55|-20), n*4} + (cvr>.6 ? -14 : 24) + 30r + 14 per other enemy within 42 (heavy 120)`; no friends within heavy 205 / big or stick 82 / bomber 46 / 26 m; minimum 40 (heavy 78). Direction fd, fighters ±(.9..1.3).

## 5. Cold War additions — w3_ai.js (mixed into WGen)

1. `cwInit` (l.8-9): carriers sorted helicopters first; skip attack helis; def skips helis 60%. Best passenger = nearest squad that fits (heli: −160 m bonus for wave 1 / assault); def only wave 1. At t<.5 embark instantly; later (autopilot switched on mid-battle) only squads within 90 m without a visible enemy <300, by `load`. Capacity ≥22 takes a second squad. Never snipers, AT men, AA teams.
2. `hot(x,z,air)` danger = Σ: for air, AA weapons within 750 m: (1-d/750)*(AAA/vehicle 5 | shoulder missile 3); others within R (mg/veh 380 | 260): (1-d/R)*(mg 2.2 | veh 2 | 1.2).
3. `apc` (l.14-20), loaded: enemy LOS <420 (vehicle/gun) or <250, or hp<92% or immobile → halt + unload. Stuck >45 s → unload. prep wait. hold: drive to 45 m behind the squad nearest the hot spot (enemy within 140 m of a squad), unload when <70 m or after 90 s without any. adv: unload at 210 m (point) / 130 m from goal; never >130 m ahead of zm; 110 m steps, cd 5. Empty: go back for a squad <70 m away with >330 m to go and no enemy <430.
4. `at3(e)`: 2 = AT gun/missile team, 1 = infantry with rockets, 0 none. `veh3` (l.24-29): K = 210 (front armour>=180) / 320. AT infantry nearer than K*(.55 with >1 squads within 90 m | .8) and in LOS → reverse min(90, K-td+25), cd 5. hold: attack an enemy within 170 m of a squad if >K away, cd 12. Visible target (vehicle <900, else K+60) → halt and shoot up to 40 s. Advance limit zm-5 (tank) / zm-35 (IFV) while >1 squads; 75 m steps cd 6; do not enter K*.8 of rocket infantry unless a squad is within 90 m of it.
5. `gunship` (l.33-34) after T=18, cd 5: s = armour(side arm>=30) (missiles 85 | 0), vehicle 70, guns 62, SAM team 50, else 26+n; −18 in house; −9*hot(air); −.02d; +14r; −22 if another heli has it; needs >16 and no friend within 30 m of the target; commit 35 s. No target (adv/back): hover at (.7*lane clamped ±420, zm-90) when >150 m off.
6. `lift` (l.36-40), cd 6: loaded: leave at T = prep (+4 unless attacker) + 4..24 s; 26 random landing zones: hold/keep/prep → c.x±110, z = zm−40..110 where c = nearest enemy pressing a squad (<150 m) or the point/goal, and without such an enemy wait 150 s more; adv → x = P.x±(90..320), z from 170 m short to 20 m beyond; s = −1.5*hot + .5(friend<260) − .0022*dist + .3r; best has hot>3.4 in adv → (.4 goal.x+.4 lane, 55 m behind zm). Empty, not in prep, some airframe ≥45% hp: `pick` the rearmost squad >140 m behind zm with no enemy <450.
   **Source defect:** for role def `prep` = 1e9, so a defender's helicopter that was loaded at the start (40% chance each) never lifts off with its squad (w1_ai.js:8 with w3_ai.js:37). In the port use prep=0 for def here.
7. `sam` (l.43): 70 m behind zm, tolerance 50, hop ≤80. `atm` (l.47): AT missile/recoilless/grenade teams stay while a target is in .9 range; every 14 idle steps `over(R 130 adv | 90)` picks an overlook (46-point spiral, LOS votes: enemies ×3, forward grid .45, point 1; needs +1.3, |z| not beyond zm+15, nav<=5, no friend <16, hot<=1.6; not for grenade launchers), cd 10. adv/back: gap = zm-30-own forward; idle>10 && gap>70, or gap>220 → next() toward (.75*lane, z+f*min(120,gap)), L=min(110,gap), cd 14.

## 6. AI generation 1 — Waterloo script (`ai.js`, data `wat.js`)

Only needed for the 滑铁卢 historical battle. Jobs come from `wat.js` unit rows `{g,G,job,at,dep,cx}`. Waterloo-only coordinates (farm centre −22,−6, crossroads 17,−250, ridge `ohainZ(x)`).

- brief (l.6-9): ney hx+20,hz130; reserve hx=cx,hz−302; flank hx −505/−560 (odd br_lite), hz −268.
- plan (l.18-23): columns (same g+cx) sorted by dep, first standing one leads; T>400 and farm not French: up to 2 extra 'farm' jobs from nearest col/ridge (<420 m, morale>40); when `wf.g` (guard broken) allies go on general counter-attack (`adv`).
- inf (l.26-40): square chance per step (.10 jammed column within 26 m | .35 column | .75)*k; charge if enemy foot <75, fat<.6, e.morale<44, own>e+12 (cd 25); art <60 charge (cd 20). Column starts: 基奥师 6, 东泽洛师 10, 马科涅师 18, 迪吕特师 28 s; followers 15 m apart until the leader has fired 16 steps, then spread ±46 and become 'ridge'. Rallied before T380 re-form at z=215.
- push (l.42-46): fire range 118 (guard 82); deploy at range−6; advance firing if d>.78 rg && hold>8; charge after hold> 70 (guard 26), morale>50, e.morale<62 (72), cd 30. Goal z = ohainZ(lane)+12 (−16 once crossroads held and T>300); T>480 centre units converge on the crossroads. Prussian path [[470,−190],[380,−70],[300,130],[220,300]].
- hold (l.49-66): stay on reverse slope (hz), go to crest (ohainZ−3) when enemy foot within ±130 x and z<ohainZ+175; reserve fills gaps (|hx−17|<330) or retakes crossroads; 3 nearest battalions help the crossroads (help 20); odd ids shift 70 m toward a hot sector 120–320 m away after T220; 亚当旅 flanks foot at −260<z<−60 within 230 m from 78 m to its west.
- cav (l.67-83): end of charge ct>38, fat>.8, >620/640/330 m from home, target routed (defender, ct>14); heavy brigade 60% runs wild onto a gun within 430. Reach: ney 330, lanc 430, other attackers 260, pru 300, defenders 270. s = {72,80,30}+.75(100−morale)+16fl−.22d+14col+26skirm−12rout+16engaged+20fat, job modifiers l.75-77, −22 per friend, threshold 30.
- art/gen l.84-90 (battery to (74,44) after the farm falls; general behind his weakest wing battalions).
- Scenario script (`wat.js:48-69`): reinforcement times from clock map KEY, guard collapse (2 of 5 battalions not ok → −26 morale to all French), garrison ammunition limits.

---------------------------------------------------------------------------

## 7. Victory rules as the AI and HUD see them (evaluated once per second)

| Rule | Formation eras sim.js:311-321 | Squad eras w1_sim.js:311-316 | Waterloo sim.js:303-309 |
|---|---|---|---|
| Strength `str[s]` | Σ cost/k.n * n (ok) ÷ initial, no generals | Σ cost*(n/n0; vehicles .4+.6hp) ÷ initial, no gen, no air | men*(inf1,cav2.2,art2.5), no Prussians |
| Lose below | .34 | **.30** | .34 |
| Presence at point | men (inf 1, cav .8, beast 9), no art, within P.r | men, vehicle 5; no air/riders/guns except mg | same as formation, r 60 |
| Capture | >1.7x other side and >30, 20 s (garrisoned farm: immediate) | >1.6x and >5, 20 s | crossroads >1.7x, >30, 20 s; farm >1.6x, >20, r 82, 18 s, or garrison = immediate |
| Hold to win | 60 s; paused while defender in P.r+30 is >.4x | 60 s; P.r+20, >.5x | farm + crossroads 80 s |
| Time up | point: defender wins; else larger str, draw if <.05 | same, draw <.04 | allies win |

`over = {win: 0|1|2(draw), why: text}`.

---------------------------------------------------------------------------

## 8. Skirmish configuration, budgets, automatic armies and deployment

### 8.1 Config object (setup.js:11, saved as `sk`)

| Field | Values |
|---|---|
| era | bz ia gp rr re em hm lm dis tyw syw nap in bx ww w2 c6 c8 |
| map | battle name from `FAME[era]` (n,y,nat[2],field,g[2],rule,att,me,wx,no[],add[2],ax,hs,sn,fg) |
| rule / att | 'open' \| 'hold' ; att 'me' \| 'foe' |
| me | 0 south \| 1 north |
| time | 12, 20, 30 min |
| funds | 5000, 8000, 10000, 14000 |
| size | .6 精简, 1 标准, 1.4 加强 (hidden in squad eras) |
| tod | dawn 清晨, noon 中午, dusk 黄昏, night 夜晚 |
| wx | sun 晴天, clear 晴间多云, dull 阴天, mist 薄雾 (sight 290) |
| diff | easy, std, hard |
| nat[2], army[2] | index 0 = me, 1 = enemy; army = {kind: count} |

Defaults: nap, open, south, 20 min, 10000, noon, clear, std, fr vs gb. Budget of the attacker is multiplied by the map's `ax` (else 1) (setup.js:31). Unit cap per side 16 (squad eras 26). Night sight sun190 clear165 dull120 mist85 m; muzzle flash visible 430 m; flare radius 130 m (hours.js:5).
Default nation pairs (setup.js:7): bz eg/ht, ia ji/cu, gp gk/pe, rr ro/ca, re ri/de, dis es/az, tyw sw/hr, syw px/au, nap fr/gb, em nm/ag, hm cr/ay, lm en/fq, in us/cs, bx bx/zu, ww wb/wd, w2 xb/xd, c6 va/vn, c8 za/zr.

Men per unit (skirm.js:16): squads k.n; art max(2,round(4*size)) guns × 6 crew; others max(big?3:20, round(k.n*size)).

### 8.2 Army filling (skirm.js:19-22; w1_sk.js:9-11)
Formation presets [inf,cav,art]: 均衡 .62/.20/.18 (nation may override with mixE/mix), 步兵 .86/.04/.10, 骑兵 .44/.46/.10, 炮兵 .55/.10/.35, 随机. Missing classes move into infantry.
```
per class budget B = funds*w/S: repeat up to 30: best of kinds with spent+cost <= 1.04B by
   wt*(preset has w ? 1 : .3+1.4r)/(1+already)
   wt inf = k.wv[foe] ?? k.w ?? (skirm .42 : cost>850 .38 : cost<500 .35 : 1.25) ; cav beast k.w else 1
rest (<=9 picks): inf (+cav if random mix) by cost/funds*2 + .5/(1+count) + .2r
```
Squad presets [inf,wpn,art,veh,air,hel]: default .52/.16/.13/.11/.08, Cold War .41/.11/.11/.19/.08/.10; 步兵 .70/.16/.07/.03/.04; 战车 .44/.10/.08/.32/.06; 炮兵 .44/.20/.29/.03/.04; 空军 .47/.14/.10/.09/.20; 机降 .40/.07/.03/0/.08/.42 (Cold War). Limits per class veh3 air2 art3 (Cold War veh6 air3 art3 hel4), budget tolerance 1.35B (inf 1.04B), specialists (AT/SAM) max 1, 2 from funds ≥12000. `must` (historic) units first.

### 8.3 Zones and point (skirm.js:11-12)
```
point(def): map D.ps/D.pn = [x,z,r|85,name,noFort] if present; else first fort on that half (z*s>-70) r=82; else (cx, ±215) r=85 "南边阵地/北边阵地"
zone(i): s = south +1, north -1 ; x = cx ± (D.zw|540) clamped ±585
  open rule, and ALWAYS on squad-era maps (D.ww) even with rule 'hold': z*s from D.oz[i][0]|200 to [1]|565
  hold (formation maps only): d = def side sign ; a = clamp(P.z*d-165, -40, 230)
        defender [a, min(565,a+355)] ; attacker [g,565], g = max(200,min(300,270-a)) ; with D.hsz: g = min(g, D.hsz[1]<0 ? 250 : g)
```
Deployment camera and AI both assume these two bands.

### 8.4 Automatic deployment
Formation `deploy()` (skirm.js:27-43): width cx±290; d = metres behind the zone front.
- def: whole army may shift back to the best view line (score = ground height*.8 + 1.2 per clear LOS sample − distance).
- art first at d=8 on the best view slots; elephants/scythes d=6 centre; foot rows start d0 = (art?40:16)+(van?13:0), row spacing ≤62, 1–4 rows, elites (cost>1100) and weak (mor<70) last; pikes woven between shooters; rows ≥2 in column; skirmishers at d=4/24; cavalry alternating wings d0+22 / +42; general d0+34. `seat()` then relocates within 190 m to avoid water, houses, woods and overlap.
Squad `deployW()` (w1_sk.js:13-28): width att 460 / 540; MG and front 62–66% of squads in trenches or best cover at d≈0–10, rest +72 m; mortars 58 m, preferably craters; direct guns 112 m on view points, howitzers 210; tanks 40–92 m hidden from the enemy zone; HQ 64 m; helis at the rear edge; aircraft off-map.
Defender of a point with a fort: one infantry unit (skirmishers first, then highest morale) starts as its garrison (skirm.js:55-56).
Recommended: export the results (section 16) as golden references instead of trusting a re-implementation.

---------------------------------------------------------------------------

## 9. Camera (view.js:77-81, input.js:8-20, main.js:21,33,42-44)

State x,z,d,yaw,pitch and targets tx,tz,td,tyaw,tp; `tu` look-up angle.
```
k = 1-exp(-9 dt) for all smoothing ; tx ±560, tz -560..600, td 5..620, tp .03..1.35
pushing tp below .03 accumulates tu (max 1.25) = look at the sky
lookAt height y = ground + 1.3 + min(1.2,.02d)
pos = target - (sin yaw,cos yaw)*cos(pitch)*d , + sin(pitch)*d ; at least ground+1.25+.6*crop height
near = clamp(.02d,.25,3), far 14000, vertical FOV 40 (portrait window 52) ; shake decays exp(-5dt)
right vector on ground = (-cos yaw, sin yaw)
```
| Input | Effect |
|---|---|
| Wheel | f=exp(clamp(deltaY,±120)*.0016); td*=f; zooming in pulls the target to the cursor point by (1-f)*.9; then auto tilt |
| Auto tilt | tp=clamp(.10+.40*(td/260)^.62, .10, 1.0) unless looking up or flying |
| WASD / arrows | speed max(14,.85d) m/s, Shift x2.4 |
| Q / E | yaw ±1.3 rad/s |
| PageUp / PageDown | zoom in / out x(1∓dt) |
| Middle drag | yaw −.005/px, tilt +.004/px |
| Minimap left click/drag | jump/pan |
| Touch | 1 finger pan .00165*d m/px (after 8 px); 2 fingers pinch, twist, vertical = tilt .004/px |

No edge scrolling. `focus(u)`: centre, td≤130. Aircraft: follow mode td=clamp(span*3.6,38,130), tp .2, yaw=heading+.55; pitch may go to −.95; ends with Esc, WASD, minimap, or loss of the aircraft (td≥170).
Start: skirmish: zone centre, target 30 m toward the enemy, td 300, tp .5 (start d 430). Waterloo: French (120,270) td215 tp.38, Allies (140,−215) td190 tp.36.
Ground picking: ray march (step max(.6,.45*height above ground), ≤600 steps, ≤3000 m) + 14 bisections.

## 10. Control scheme

### 10.1 Mouse (input.js:9-17)

| Action | Result |
|---|---|
| Left click own unit/banner | select only it; Shift or Ctrl toggles |
| Left double click (<320 ms) | select all living units of the same class (squad eras: same `kindOf` group) |
| Left click empty | clear selection |
| Left drag >6 px | box select: any sampled soldier (n0/20 step) inside; no planes, no riders |
| Left click enemy in 冲锋 mode | charge it, mode ends |
| Right click enemy unit or banner | attack (by fire); run if 跑步/突进 is on |
| Right click fort (formation eras) | 进驻 (nearest selected infantry); enemy inside → storm |
| Right click ground | move the group, keeping layout (10.2) |
| Right drag >10 px and >4 m | draw a battle line (10.2) |
| Bomb mode: left click / drag | area radius 9, drag 6..60 m; on a house/fort → that building; Shift keeps the mode; right click or Esc cancels |
| Air mode: left click / drag | call aircraft; the drag gives approach direction |
| Hover | tooltip (12.5); cursor crosshair on targets |
| Card click | select; click again on a selected single card → camera focus; double click focus |
| Card drag (>7 px, touch 330 ms long press) | reorder / move into another group |
| Minimap right click | move order there |

Hit test (input.js:25): point in the unit's oriented box + margin max(1.5, .012*distance); else nearest soldier within 15 px on screen; helicopters first by screen radius (min 13 px).

### 10.2 Group move geometry
Right click `planPt` (l.46):
```
c = centroid ; d=|p-c| ; home = south PI / north 0
nd = d>25 ? heading(c->p) : U[0].dir ; rot = wrap(nd-U[0].dir)
if (|U|>1 && |rot|<.7) || |wrap(nd-home)|>2.2: rot=0          // never turn the back to the enemy
each unit: offset rotated by rot, dir = single unit ? (backward ? keep : nd) : dir+rot
```
Right drag `plan(a,b)` (l.45): units sorted along the line; facing perpendicular (dir=atan2(-rz,rx), r=(a-b)/L); gap 5 m; share by need: art 13 m per gun (fixed), gen 8, inf .3 m/man, cav .75 m/man; files = clamp(width/spacing, inf 6|cav 4, n or n/3 in column); spacing inf .78, skirm 2.6, cav 1.55 m. Row depth for the ghost: inf 1.05, others 3.1 m.
Squad eras: `pts` (w1_ui.js:60) keeps relative positions but compresses to radius 14+27.2*sqrt(count); click on a house: nearest squads fill it while room ≥.6 n (at least one), the others ring it at r+9. `line` (l.62): squads evenly spaced on the line with `face`.

### 10.3 Keyboard

| Key | Formation eras | Squad eras (ww,w2,c6,c8) |
|---|---|---|
| 1 | 横队 (skirmishers toggle 散兵) | 自行掩护 |
| 2 | 纵队 | 蹲下 |
| 3 | 方阵 | 趴下 |
| 4 | — | 站立 |
| R | 跑步 toggle | 突进 toggle (default ON) |
| X | 停止 | 停下 (also recalls air patrol) |
| F | 自由射击 toggle | 自由开火 toggle |
| V | 齐射 toggle | 空优巡逻 |
| C | 冲锋 (nearest foe inf ≤130, cav ≤320 m; none → target mode) | 冲锋 (≤130 m; else target mode) |
| G | 进驻农庄 | 守哪一层 cycle 全屋/楼上/底层 |
| B | 炮击地面 | 轰击地面 |
| H | — | 看屋里 (cutaway, floor by floor) |
| T | — | 叫飞机 (selects next ready plane) |
| Z U L J | — | Cold War only: 上车登机, 下车, 起飞降落, 返航补弹 |
| Ctrl+A | select all (no generals, planes, riders) | same |
| Ctrl+1..9 / Shift+1..9 | add selection to group / recall group (twice <380 ms → focus) | same |
| Tab / Shift+Tab | next / previous unit + focus | same |
| Space | start battle in deployment; pause toggle | same |
| Esc | leave mode → leave flight camera → clear selection | same |
| + / − | game speed 1×, 2×, 4× | same |

Orders work while paused. The digit keys mean different orders in the two families; a brawl needs one consistent map (section 15).

### 10.4 Squad-era right click (w1_ui.js:72, w3_ui.js:45)
Order of tests: own carrier under cursor and infantry selected → board (overflow to carriers within 110 m); own squad and carriers selected → pick it up; only aircraft → fly; drag → line; house with seen enemies → infantry storm, guns bomb the house, others attack; enemy → attack; else `pts` move.
Charge ignores art, riders, transport helis.

### 10.5 Touch
Tap own unit toggles (replaces selection unless 多选 is on); tap enemy shows its tooltip 3.2 s and, with a selection, attacks; tap ground moves. Tap = <10 px and <450 ms. Banners also start pans.

### 10.6 Deployment phase
Sim paused, clock text 部署, own zone framed white, enemy zone in its colour. Move orders place units instantly (`put`), clamped to the zone with the unit extents; message 只能放在部署区里 (6 s cooldown). 横队/纵队/方阵/进驻 apply instantly; 跑步 停止 冲锋 炮击 blocked. 恢复布阵 restores the automatic layout. Boarding is instant. Space / speed button / centre banner starts: t=0, all `seen`=9, enemy commander created, `dig()`.

## 11. Ground markers (drawn as ground decals each frame)

Decal = (x,z,heading,width,length,kind 0 bar|1 disc|2 arrow, linear RGB, alpha, height offset). Line thickness t = clamp(.0035*camera d, .16 (squad .13), 1.2).
Colours (linear RGB): selection .93,.90,.80; enemy/attack .95,.30,.20; current target box 1,.62,.22; bombard 1,.36–.38,.08; sky/patrol .45,.78,1; transport .55,.92,.48; air strip 1,.78,.28; cover slot ≥.8 .50,.95,.42, ≥.6 .96,.86,.34, else .98,.66,.36.

| Marker | Detail |
|---|---|
| Selected unit | box hw+.7 × hd+.8; squads: one ring per man, radius clamp(.0095d,1.25,3.2) |
| Order | dashes 2.6 m every 6 m to the goal, goal box and arrow; attack red; bomb orange with ring or building outline |
| Range arc (formation) | radius range (+40 garrison), half angle .75/.62/full; solid = can hit, wide red = friends block, dim = terrain; dashed 60 m arc if range>70; side edges; >3 selected: simplified |
| Range outline (squad, ≤3 selected) | 44 rays × {1,.82,.66,.52,.4,.3,.2,.12} of range by LOS; fixed-mount guns 26 rays ±1.25 rad; min-range ring |
| Line preview | one dot per man in the real files/ranks + facing arrow, own colour |
| Cover preview (squad) | the exact slots `plan()` would assign, ≤8 units, refreshed every 90–110 ms |
| House hover | outline green free / red enemy after 260 ms, cutaway opens |
| Air strip | box length: heavy/level bomber stick `STK` (hv 320, big 120, low 80, else 60), WWI bombers min(120,34+5*bombs), fighters 70; half width hv 62, level bombers .9 span+8, else 11/7; arrows on the approach |
| Landing pad | ring + H green; red ring if no landing zone |
| Click mark | ring (3+.03d)*(1..2) fading over 600 ms |
| Deployment zones | dashed frame, own white .85, enemy colour .4 |

---------------------------------------------------------------------------

## 12. Screens and panels

### 12.1 Flow
```
load -> menu -+-> hist (滑铁卢 | 特拉法加, side, 对手) -> play / naval
              +-> setup (陆战 | 海战=nsetup) -> play(deploy=true, paused) -> fight -> over -(2.6 s)-> result
result: 再战一次 (same config) | 调整两军 (skirmish) or 换一方指挥 (historical) | 看看战场 -> 回到战报
退出: skirmish -> setup, historical -> menu.  Window hidden during play -> pause.
```
Menu: title 千年战阵, subtitle 从青铜时代打到冷战, two cards 历史战役 (blue) and 遭遇战 (brown), links 怎么操作, 设置; live 3D battle behind with slow orbit (D 15–29, tp .055–.155, restarts after 420 s). Loading: title, 3 px bar, text 正在布置战场 d / n. Texts: index.html:109-135.

### 12.2 Skirmish setup (index.html:137-143, setup.js)
Desktop ≥1081 px: header row (返回, 设置, 遭遇战, 陆战/海战 segment, era strip with name + years); left column 我军 (300–348 px), right 敌军, bottom centre collapsible 地图与设置 and button 进入部署. The 3D view behind shows the two armies as deployed; left drag turns, right drag pans.
Narrow: tabs 我军 / 战场 / 敌军.
Army panel: header tinted with the nation colour (same nation on the enemy side #8a6420), nation buttons, "spent / budget" (red when over), "N 支，M 人", 5 px bar, presets + 清空, list by class: icon, name (opens details: text + stat bars and moves the camera to that unit type), tip, cost, − count ＋.
Stat bars, formation (setup.js:9), fraction 0..1, minimum .06: 火力 inf/cav acc/reload*n/12.6; art acc/reload/.072 (mg .09)*(range/700)^.3; 白刃 inf atk*n/205, cav /130; 防护 inf def/1.32, cav def/2; 士气 mor/120; 机动 inf .36, art .12, cav .8 × spd. Beasts: 冲击, 耐力 hp*n*def/500, 士气, 机动. Squad bars: w1_ui.js:117-120, w3_ui.js:82.
Map row: 124 px cards with top-down image, battle name, year; the selected card shows both zones (alpha .42) and the point ring #ffe9a8. Below: description (map text + victory rule + night/mist note + era tip), 遭遇战/我攻敌守/敌攻我守, 我在南边/北边, 换成当年的双方, selects 资金 时限 编制 时间 天气 对手.
Messages: 资金不够，还差 N; 一边最多 N 支部队; 我军/敌军还没有部队; 超支了，减几支再打.
Changing a nation refills that side and removes enemy kinds no longer allowed (`kinds(nat,foe,era)`: K.vs, K.not, K.eras filters, data.js:59).

### 12.3 Battle HUD (index.html:145-157, ui.js)

| Panel | Content |
|---|---|
| Time (top left) | formation/squad: remaining mm:ss + 限时 N 分; Waterloo: clock 13:50.. + countdown to the next event |
| Balance (top centre, 260–520 px) | names, percentages, two bars growing from the middle: width = max(0,(str−.34)/.66); objective chips name + 无人/争夺中/owner; hold text "再守 N 秒即获胜" |
| Controls (top right) | pause, 1×, 2×, 4×, ? help, settings |
| Log (left) | newest on top, max 6, fades at 9 s, gone at 10 s; click focuses the unit; 4 px left edge good/bad; big = bold 15 px |
| Centre banner | 部署阶段 / 战斗暂停 + goal text; click starts/continues |
| Coach | tutorial steps "i / n", 跳过引导 (texts ui.js:30-37, w1_ui.js:189-190, w3_ui.js:88) |
| Info | name, class · formation · status; numbers; line of reasons (why not firing, terrain, morale trend) |
| Order bar | 70 px buttons icon+label+key; pressed = every selected unit has it; disabled rules ui.js:81, w1_ui.js:174, w3_ui.js:59-60 |
| Left buttons | 全选 多选(touch) 编成一队 恢复编队 恢复布阵(deploy) 副官代管 |
| Unit cards | 78 px, grouped, icon, count, short name, status, 4 px morale bar |
| Minimap | 176 px (352 px texture), units as rotated rectangles (min 5×4 px), selected white outline, routing 50% alpha, forts, point ring, zones in deployment, planes, camera trapezoid |
| Banners over units | icon + count + 3 px bar; anchor 3.6 m (cav 4.2, garrison 13) + .012 d above ground; hidden when camera d<26 unless selected; overlapping ones stack upward 25 px (54 px wide); off-screen planes stick to the edge with an arrow; orange outline when the current selection can hit it |

Info numbers, formation: 兵力 n/n0, 士气, 体力 (1−fat)*100, 战果, 弹药 (art), 投枪 per man, 挽马. Squad: 兵力, 士气, 压制, 战果, 手榴弹/枪榴弹/反坦克手雷/火箭弹 left, house occupancy per floor; vehicle: 乘员 a/b, 正面装甲, 载员, each crew member (healthy green, wounded yellow, dead grey struck out, → replaced seat), broken parts; aircraft: 架数, 出击, crew, damage. Multi-selection: 已选 N 支部队, totals.
Vehicle card bar: one segment per crew member: #8fb85c ok, #d8a93f wounded, #3a332b dead, #c98a4a when immobile/burning.
Groups (grp.js): own named groups, max name 10 chars, 改名, 解散 (returns units to their base group), remembered for the same army.

### 12.4 Status words (shown on cards and info)

Formation (ui.js:57), first match: not arrived "HH:MM 到"; 覆没; 溃退; 白刃战; 冲锋; 被缠住 (sn>.25); morale<34 动摇; 挂马/卸炮/马拉牵引/快步牵引; 射击; 炮击/就位; 跑步/行进; formation name 横队 纵队 方阵 散兵 据守 放列 (k.wall → 盾墙, k.spear → 矛阵).
Squad foot (w1_ui.js:141): 覆没 溃退 白刃战 逐屋清剿/破门/贴墙集结/冲向房子 被压制 冲锋 动摇(<30) 炮击 挂马 架设/走战壕/突进/前进 屋内交火 交火 守在屋里 [cover name] 待命. Vehicles (l.140): 被击毁 起火 弃车 抢修 下车 换驾驶员 动不了 陷住了 打飞机 开火 前进 待命. Planes (l.139): 空战 巡逻中 去巡逻 出击中 补弹 m:ss 可召唤 损失殆尽. Helicopters (w3_ui.js:34): 补弹 损失殆尽 坠落 下机 登机 返航 重伤 去机降 去降落 停在地上 起飞 攻击 绕着打 飞行 悬停. Riders: 在车里 在机舱里 登车 登机 正要下来.
Class `x` = red text #ef7a63, `w` = amber #f0c56a, `z` waiting.
Morale words: >75 高昂, >62 稳固, >34 吃紧, else 动摇. Colour >62 #8fae5d, >34 #d3a63c, else #d4553a.
Morale reasons WHY (ui.js:27): cas 正面中弹, gun 挨炮击, flank 侧翼挨打, rear 背后挨打, melee 白刃伤亡, charge 受冲锋冲击, tram 遭践踏碾压, ele 战马怕象, mad 战象发狂, cav 敌骑逼近, out 寡不敌众, rout 友军溃退, gen 将军阵亡, sq 冲阵受挫, he 高爆弹轰击, ammo 子弹打光; squad overrides (w1_ui.js:30): cas 伤亡, fire 被火烧, rout 旁边的班退了, gen 连长阵亡, sup 被压得抬不起头, tankl 坦克被打掉.
"Why not firing" texts: ui.js:67 (formation), w1_ui.js:148-152, w3_ui.js:35. They must be driven by the same predicates as the combat code.

### 12.5 Tooltips (max 290 px)
Unit: name; type · count · status; 士气 word (two main reasons); for enemies a verdict list, good #b4d684, neutral #e6cf9a, bad #f0917b: in reach?, distance, face 正面/侧翼/背后, blocked, square/pike/stake warnings, cover, armour penetration (ui.js:70-73, w1_ui.js:155-159).
Ground (formation): terrain name, speed per selected class, cover (`tac.js:5-13`): speed table TV and cover multiplier COV exist there. Ground (squad): N men, how many get cover by type, wire, mud. House: storeys, rooms, windows, who is inside, expected entry result. Bombard mode: building material/thickness/damage, distance, how many guns reach (aim.js:7-12).

### 12.6 Warnings (main.js:55-58, w1_ui.js:186), checked every second, cooldown per unit
侧翼/背后正在挨打 (flank+rear morale loss >8; 45 s); 快撑不住了 (morale<30 and falling; 50 s); 敌骑冲向 X with advice by unit type (cav LOS ≤210 m targeting it, or <120 m and speed>3; 35 s). Squad: 敌直升机 (60 s), 敌机来了 (20 s), 被压得抬不起头 (sup>82; 60 s), 快撑不住了 (morale<28), 敌坦克逼近 (<150 m; 70 s).

### 12.7 Result screen (ui.js:100)
胜利 / 平局 / 败北, reason, two cards in side colours: 投入, 死伤 (= kills of the other side), 溃散部队 k / t, 被毁战车, 损失飞机, 损失价值 (rounded to 10); 战果最多 top 3 own units; Waterloo comparison with history; 用时.

---------------------------------------------------------------------------

## 13. Visual design language (index.html:10-102)

Dark warm grey, flat, square corners (radius 0), no borders, no gradients on panels, colour only as fill or 3–5 px edge. Pressed state = inverted (cream background, dark text).

| Token | Value |
|---|---|
| ink / dim text | #efe9da / #b9b2a0; body text on panels #ddd6c5, #d6cfbe |
| app background / popup | #14130f / #181713 |
| panel | rgba(24,23,19,.82); setup panels .92–.94 |
| hairline | rgba(239,233,218,.16) |
| button / hover / secondary | #3a372e / #4a4539 / #4a4539 |
| primary button | #efe9da with text #1a1915, hover #fff, serif 600 20 px, 52 px high |
| pressed segment / selected card | #efe9da / #f1ebdc, text #1a1915 |
| select background | #2a2822 |
| warning text / bad edge / good edge | #f0917b / #e0573f / #8fae5d |
| amber accents | #e6cf9a, #d3a63c, #f0d080; reachable enemy outline #ff9e38 |
| default side blue / red | #3a5fc0 / #c43a2e; banners #31509f / #a83027; balance #5b80e0 / #de5546 |
| big cards | rgba(38,62,128,.93), rgba(142,37,30,.93), rgba(74,69,57,.95) |
| skirmish sides | nation `css`; balance bar = 62% nation colour + 38% white; markers = nation `rgb` (linear) |
| same nation on both sides | enemy #8a6420, rgb 1,.78,.38 |

Fonts: headings "Noto Serif SC" 600/900 (fallback Songti); text "Noto Sans SC" 400/500/700, 14 px / 1.5; tabular figures for all numbers. Sizes: menu title 44–84, menu subtitle 20–28, setup title 30, panel title 21, popup title 20, info name 17, clock 22, result title 56–104, card buttons 24–28, small text 13, key hint 11.
Spacing: gaps 4, 6, 8, 10, 12, 14; panel padding 6–14 horizontal 12–14; HUD margin 12; touch targets 40–48.
Component sizes: top icon button 44×40; order button 70 wide (min 60); unit card 78; minimap 176 (≤900 px wide window 112); popup 400 wide; tooltip ≤290; map card 124; era button ≥46 high; stepper 38+22+38, 44 high; bars 3 (banner), 4 (card), 5 (funds), 6 (stats), 8 (balance).
Motion: hover .15 s, bars .2–.4 s, panel fold .28 s, log slide-in 12 px .25 s, log fade 1 s.
Breakpoints: 1680/1400/1250/1080/900/620/480 px width, 760/560 px height.
Icons: 24×24 filled single-colour SVG paths (ui.js IC, w1_ui.js ICW, w3_ui.js IC3, order icons OI/SI/OI3).

---------------------------------------------------------------------------

## 14. Quality tiers and automatic ladder

### 14.1 Tiers (view.js:12-16)

| | 流畅 low | 均衡 mid | 精细 high | 极致 ultra |
|---|---|---|---|---|
| max pixel ratio | .8 | 1.25 | 1.75 | 2 |
| shadow map | 1024 | 2048 | 4096 | 4096 |
| MSAA / AO samples | 0/0 | 4/8 | 4/12 | 8/18 |
| soldier LOD distances m | 14/55/230 | 32/140/480 | 55/230/800 | 95/420/1400 |
| hero mesh distance | 4 | 9 | 17 | 30 |
| tree 3D→billboard / nearest detail | 160/18 | 310/36 | 480/62 | 720/110 |
| grass near/blade/tuft, crops | 0/–/–, 230 | 230/92/300, 380 | 330/150/440, 560 | 460/220/600, 720 |
| shadow radii near/mid/far | 46/300/1100 | 58/420/1700 | 70/520/2500 | 85/620/3400 |
| particles / corpses | 3000/600 | 5500/1800 | 9000/all | 14000/all |
| small-detail distance factor fd | 1.5 | 1.8 | 2.3 | 3 |

First guess (main.js:5): touch device with short side <900 or software renderer → low; Intel/Mali/Adreno GPU → mid; else high. A saved or manual choice wins (`man`).

### 14.2 Ladder (main.js:4,69-71)
```
LAD[level] = [resolution scale, detail distance factor]
 0:[.5,.5] 1:[.58,.55] 2:[.68,.6] 3:[.78,.7] 4:[.88,.8] 5:[1,.85] 6:[1,1] 7:[1,1.25] 8:[1,1.6] 9:[1,2.1]   start 6
ft = EMA(.05) of frame ms (ignore frames >=150 ms; no call >=400 ms, in setup, or when hidden)
evaluate every 60 frames:
 ft>25: if last step-down did not help (ft > .94*was) bad++ else bad=0
        bad>=5: not GPU bound -> first time drop one tier (unless manual); later restore level 6, hold 90 s ; return
        if the previous change was a step up: wait=min(240,wait*2)     // wait starts 12 s
        was=ft; hold=t+wait; level>0 ? level-- : (auto && tier>low ? drop tier : nothing)
 else: was=bad=0 ; ft<18.6 && t>hold && level<9: level++, up=1, hold=t+4
```
细节距离 setting: 0 automatic, or fixed .6/1/1.6/2.6/4 (overrides the second column). In Godot: `Viewport.scaling_3d_scale` for column 1 and one global LOD multiplier for column 2. **[PROPOSAL]** also watch sim time per tick separately, since 10000 soldiers may be CPU bound; use Godot's GPU/CPU frame timers instead of the "did not help 5 times" guess.

### 14.3 Settings and saved data
Settings popup: 画质, 细节距离, 音量 (default 80), 部队旗标 on/off, 退出. Saved JSON keys: far, q, vol, ban, tut/wtut/ntut (tutorial done), hb (last historical battle), sk (skirmish config), sea, sz ('l'|'s'), fold.

---------------------------------------------------------------------------

## 15. Two-side assumptions and the N-faction brawl

### 15.1 Found assumptions

| # | Where | Assumption |
|---|---|---|
| 1 | everywhere | side ∈ {0,1}, enemy = `1-side`; `str[2]`, `kills[2]`, `zones[2]`, `ai[2]` |
| 2 | sim.js:102, w1_sim.js:97-99 | one `u.seen` counter and `hidden()` for "the" enemy; with 3+ factions visibility must be per observer faction |
| 3 | ai2.js:9, w1_ai.js:7, whole AI | armies face each other along z; `f`, `fd`, `zf`, `gap`, `lane` = x |
| 4 | ai2.js:17-24 | initial comparison own vs whole enemy army, and it reads the true enemy composition |
| 5 | ai2.js:38, w1_ai.js:14 | `lead = str[me]-str[foe]` decides hold/advance |
| 6 | ai2.js:34 | unseen enemy = centre of the other zone |
| 7 | role att/def/meet, `point.def`, `cap` signs | one attacker, one defender |
| 8 | sim.js:304-321, w1_sim.js:311-316 | capture ratios of two counts, win/lose/draw between two sides, texts "对方" |
| 9 | skirm.js:12,50-58, setup.js | two zones north/south, home ±680, config me/att/nat[2]/army[2], `kinds(nat,foe)` depends on ONE enemy nation, unit names/flags `vs`,`hs`,`fg` per pair |
| 10 | input.js:46 | "home heading" south/north decides when a formation may turn |
| 11 | ui.js, index.html | two-half balance bar, CSS classes fr/br, `cl[2]`, `lab[2]`, result with two cards, 死伤 = kills of the other side |
| 12 | events | `good` = side for whom it is good, `to[2]` texts per side |
| 13 | w1_sim.js:96 flares, w3_car.js:63 | loops over [0,1], `1-u.side` as killer |
| 14 | AI step phase, WGen seed | derived from side 0/1 |

### 15.2 [PROPOSAL] adaptation that keeps two-side behaviour identical
1. Give each commander a **front frame**: origin = own force centre at deployment, `F` = unit vector toward its current main opponent, `R` = right vector. Replace `z*f` by dot(p,F) and `x` by dot(p,R). For two factions on north/south maps this gives the same numbers as today. Turn `F` slowly (e.g. ≤.05 rad/s) and only when no unit is engaged.
2. **Main opponent** per commander, reviewed every 5–10 s: score = visible strength near me, distance, how much it attacks me; keep the present one unless another is ≥25% better. `E` for local reactions (threat, near, brawl) = all hostile units; `ec`, `lead`, `wait` use the main opponent only.
3. Visibility bitmask/timer per unit per observer faction: `seen[f]`.
4. Strength: N values; `lead = own − strongest opponent`; faction eliminated at its era's threshold (.34 / .30); last standing or highest strength at time-out wins; optional king-of-the-hill point with presence share > sum of others*1.7.
5. Role 'meet' for everybody in a brawl.
6. Era-mixed armies: choose the unit brain per **unit capability**, not per battle: formation units → General.inf/cav/art..., squads/vehicles/air → WGen brains, both sharing one picture of the battlefield. Cross-era minimum rules are needed because General was never exposed to them: do not form square or dense column within ~400 m of visible machine guns, guns with HE, or aircraft; treat vehicles like `big` threats (no weapon can hurt → avoid, use artillery); cavalry ignores vehicles; WGen `known()`, `raid`, `at3` must accept foes without squad fields (`sup`, `V`, `ar` missing).
7. Start positions for 2–8 factions on a circle/edge slots with own zone polygon; deployment functions written for a zone band `(x along R, depth along −F)`.
8. Controls: one key map: keep 1–4 context dependent on the selected unit family (formation: 横队/纵队/方阵; squad: 掩护/蹲/趴/站), R X F C B common, G 进驻/楼层, V 齐射/空优, ZULJ transport. Mixed selection: show the union of buttons, apply each order to units that support it.
9. HUD: stacked N-segment strength bar and faction chips; colours from a fixed 8-colour faction palette (nation colours repeat and are similar), nation colour only as secondary mark. Result screen: table sorted by rank.

---------------------------------------------------------------------------

## 16. (a) Export automatically from the browser

Open the running web game (`window.G` is the Game object, main.js:73). ES modules can be imported from the console with `await import('./js/<file>.js')` (same instances as the game).

| What | Call | Shape, size |
|---|---|---|
| Class icons | `ui.js: IC` (contains ICW and IC3) | {name: SVG path markup}, ~40 entries, ~25 KB |
| Icon per unit kind | `ui.js: icon(KIND[k])` → reverse lookup in IC | {kind: iconName}, all kinds |
| Order bar, squad | `w1_ui.js: ORDW, ORDC, OIW, KEYW, WHYW, CLW, GO`; `w3_ui.js: ORD3, OI3, KEY3` | arrays [id,label,key] |
| Order bar, formation (not exported) | start a formation battle, read `document.querySelectorAll('#ord button')`: dataset.o, title, svg innerHTML, span, kbd | 10 rows |
| Unit card texts | `w1_ui.js: card(K), desc(K), bars(K), group({kind})` ; `G.ui.sh(name)` for short names of all `NAT[*].names` | strings, a few hundred KB |
| Formation stat bars | recompute with 12.2, or read `#li0 .ur .ba` after opening setup per nation | small |
| Nations, eras, historic battles | `data.js: NAT, ERA, FAME, KIND, nats(era), kinds(nat,foe,era)` ; `maps1.js: desc(id), lid(w)` | JSON; owner is the data spec |
| Waterloo order of battle | `wat.js: SCEN` (functions must be ported by hand) | ~70 unit rows |
| Map top views | `plan.js: plan(world, S)` → Uint8ClampedArray S*S*4 (game uses S=496); `chart(id)` canvas | 1 PNG per map |
| Reference deployments | `skirm.js: build(G.view.world(mapOf(c).id), c).sides[].units` (`world()` view.js:56 builds the terrain on the CPU and caches only the last map; `prep(id)` is needed only for textures) | per map × rule × side: [kind,name,n,x,z,dir,form,garrison] |
| AI reference battles | headless loop: `W=G.view.world(id)`, `sc=build(W,c)`, `s=new (W.det?WSim:Sim)(W,sc,seed)` (sim.js, w1_sim.js), `a=[0,1].map(i=>commander(s,i))` (w1_ai.js), loop `s.step();a[0].step();a[1].step();s.ev.length=0` until `s.over` | win, why, t, str, kills per seed; 20–50 seeds per era pairing = balance target table |
| AI traces | same loop with `s.cmd` wrapped to log [tick, unit id, order] | unit-test data for the ported commanders |
| Computed styles | `getComputedStyle` over the HUD elements at 1920×1080 | optional check of section 13 |
| Menu pictures | files `assets/card_wat.webp`, `assets/card_traf.webp` | copy |
| Static texts | `index.html:109-166` (help, menu, history) | copy |

Not verified by running: this list is from reading the code only.

## 17. (b) To be written by hand

- All three commanders, in C#, against the new sim API; per-commander RNG and step counters.
- Input, selection, group move, battle line, markers, tooltips, banners, minimap, cards, groups with drag, setup screen, deployment, result, settings, tutorial (Godot Control nodes; Theme resource from section 13).
- Camera controller, ground picking against the terrain height function.
- Quality tiers and ladder for Godot rendering.
- Texts in ui.js that are local constants: ORD, OI, FN, SH/short(), WHY, TUT, status and reason functions.
- Fonts Noto Serif SC and Noto Sans SC must be bundled (the web version loads them from Google Fonts); obtaining them needs a download.

## 18. (c) Pitfalls

1. Counters in AI steps vs ticks: keep AI at 1 Hz; do not scale cd values when the sim goes to 20 Hz.
2. General draws from the sim RNG; removing that changes sim streams but not intended behaviour. Compare statistics, not single battles.
3. AI cheats that matter for balance: true enemy composition (ai2.js:17-24), true strength ratio, unseen enemies counted in the assault odds (w1_ai.js:35), enemy aircraft without fog (w1_ai.js:61), trench/pillbox positions. Decide deliberately whether to keep them.
4. Probability `S.r()<.75*k` is per second; at another AI rate convert with 1−(1−p)^dt.
5. Balance bar floor is .34 even in squad eras where defeat is at .30 (ui.js:60 vs w1_sim.js:313): the bar is empty before the army breaks.
6. `rays()` returns 1 = clear in formation sim but 0/2 in the squad sim; unify.
7. UI verdicts, arcs and "why not firing" call the same functions as combat; if they are re-implemented separately they will drift.
8. General/WGen assume waves along z; a drawn or autopilot army facing sideways behaves badly today as well.
9. `u.ai.lane`, `hx` are stored at commander creation. 副官代管 mid-battle re-creates it with T=0 (prep/wait timers restart).
10. Slot preview (`plan()`) runs the full cover picker for up to 8 squads every ~100 ms; needs a cheap or async version for 26×8 units.
11. Decals: the web game rebuilds all markers every frame in one instanced buffer; use a MultiMesh, not one node per dash.
12. Banner count: up to 8×26 = 208 labels; the stacking loop is O(n²) per frame, fine, but use custom drawing instead of 208 Control nodes.
13. Text colours are sRGB hex, marker colours are linear RGB. Convert once.
14. Order bar text sizes assume Chinese glyph widths of 13–15 px; Godot needs font oversampling (MSDF off or dynamic font) for crisp small CJK text.
15. Same-nation battles rely on the special enemy colour; a brawl can contain the same nation several times.

## 19. Unknown / other subsystems

- Fixed-wing flight, air attack and helicopter internals (w1_air.js, w3_heli.js) read only in excerpts; cover picker `cv.pick`, `sim.plan`, nav costs belong to the squad-sim spec.
- Naval commander, controls and screens (nv_*.js, nv_set.js) not read.
- Audio cues triggered by the UI: 'trump' / 'whst' at battle start, 'bugle' on air call; the rest is in audio.js (not read).
- No code was executed; numbers come from reading the source.
