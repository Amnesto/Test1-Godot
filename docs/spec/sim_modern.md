# sim_modern - post-1914 infantry simulation (class WSim), port specification

Source root: `D:\Claude\Test1-main\game\js\`. References are `file:line`. All lengths in metres, times in seconds, angles in radians, masses in kg, unless stated.
`r()` = uniform [0,1). `tri()` = r()+r()-1 (triangular, -1..1). `clamp(x,lo,hi)`. `exp` natural. Every number below was read in the source; anything derived by hand is marked DERIVED; anything not verified is marked UNKNOWN.

Files covered in full: `w1_sim.js w1_cov.js w1_nav.js w1_rooms.js w1_house.js w1_sk.js w1_act.js`, plus `w1_arms.js w1_land.js w3_msl.js w1_ai.js w1_tow.js ruin.js hours.js sim.js` as dependencies.
Not covered here (other specs): vehicle damage `w1_dmg.js`, vehicle driving `w1_vsim.js`, aircraft `w1_air.js`, helicopters `w3_heli.js`, riding `w3_car.js`, building damage `ruin.js` (only the hooks are listed).

Contents: 1 architecture, 2 data, 3 tick order, 4 orders and movement, 5 perception, 6 suppression and morale, 7 soldier state machine, 8 firing, 9 grenades/AT/flame/melee, 10 crew weapons, 11 projectiles and blast, 12 cover, 13 navigation, 14 houses, 15 casualties/rout/victory, 16 animation states, 17 army building and AI, 18 unification with ancient units, 19 20 Hz conversion, 20 calibration targets, 21 exports, 22 hand rewrite list, 23 pitfalls, 24 two-side assumptions, 25 unread.

---

## 1. Relation to sim.js

- `main.js:17`: `new (W.det ? WSim : Sim)(W, sc, seed)`. The choice depends on the MAP (has a 0.5 m detail heightmap `det`), not on the army. A battle today is either all-ancient or all-modern.
- `class WSim extends Sim` (w1_sim.js:11). Mixins assigned to the prototype: `VEHSIM, AIRSIM, TOWW, HOUSE, CAR, HELI, MSLSIM` (w1_sim.js:324).
- **DT = 0.1 s, i.e. 10 Hz** (sim.js:5), not 20 Hz. See section 19 before porting any per-tick number.

| Area | Sim (ancient) | WSim |
|---|---|---|
| RNG, event queue `say`, `dm` morale ledger, `set(i,state)`, `hash`, `foeNear`, `around2`, `credit`, near lists | defined | reused unchanged |
| Building damage `blast smack wear raze ignite burn` (ruin.js) | defined | reused; `wear inside thud burst raze` extended to also run infantry effects (w1_sim.js:302-307) |
| Formation: `layout assign gunPos shape lodge reform settle face closeUp tidy tacInit` | slot layout and drill | overridden; most are empty (w1_sim.js:13-18, 66) |
| `step cmd mid vis unitStep kill breakUnit routStep field rays put mend` | formation versions | replaced completely |
| `moveMen shots shoot pilum press guns rake cannon moraleStep` | used | never called |
| Body collision (`press`, sim.js:265) | circles .265 m, horse capsule | not used; only soft steering (4.6) |

No unit has a formation. A unit is a squad (2-12 men), one crew-served weapon (6 men), one vehicle (1 pseudo-man), or an air flight. Each man owns a goal, a cover slot, a posture, a weapon and an optional private path.

---

## 2. Data

### 2.1 Speeds and posture (w1_sim.js:8-9)

| walk | jog | rush | crouch | crawl | climb | indoor walk | indoor go | stairs | window climb |
|---|---|---|---|---|---|---|---|---|---|
| 1.55 | 2.7 | 4.1 | 2.0 | .62 | .9 | 1.25 | 2.3 | 1.5 | .75 |

Posture `sta`: 0 stand, 1 crouch, 2 prone. Exposed fraction `TS = [1, .56, .30]`.

### 2.2 Per-soldier arrays

From Sim (shared): `x z px pz dir pdir v alive un slot st t0 tm load sw foe rnd fall spd pc sd`.
`st` action enum `A` (sim.js:6): idle0 march1 run2 ready3 aim4 fire5 reload6 guard7 melee8 kneel9 charge10 dead11 cheer12 push13 ram14 thr15; 99 = not drawn (in a vehicle or left the map). `t0` = time the state began. `tm` = action countdown. `sw` = melee swing countdown. `rnd` = constant 0..1 per man. `pc` = personal pace .93-1.08. `spd` = rout pace.

Added by WSim (w1_sim.js:20-21):

| Field | Type | Meaning |
|---|---|---|
| sta, stP, stT | u8,u8,f32 | posture, previous posture, time it changed (-9 at start) |
| gx, gz | f32 | personal goal |
| fx, fz | f32 | facing direction at the goal (unit vector, world) |
| lo | f32 | lateral lane offset from the squad path, metres |
| wi | i16 | waypoint index on the squad path |
| cs | i32 | cover slot index, -1 none |
| on | u8 | 1 = standing at the goal |
| mag | i16 | triggers left in the magazine; 0 empty; -1 = reloading while walking |
| gr, rgn | i8 | hand grenades, rifle grenades carried |
| dk | f32 | remaining duck time |
| up | u8 | 1 = exposed over cover to observe or fire |
| tgm | i32 | target man, -1 none |
| wT, wa | f32 | marching fire: time it started (-1 off), aim yaw |
| rgt | f32 | next allowed rifle grenade time |
| stk, wx, wxT, trc | f32,f32,f32,u8 | stuck timer, best distance to waypoint, time of last progress, private path attempts |
| mel | i32 | melee opponent, -1 none |
| trn | u8 | 1 if trench depth here > 1.15 |
| ab | f32 | may not start moving before this time |
| ins | ref | house or pillbox he is inside, or null |
| ar | ref | weapon record |
| mp, mi | path,i16 | private path and index (overrides squad path) |
| rm | i16 | room id, -1 outside |
| fl | f32 | foot height above the house base |
| rp, hi | path,i16 | indoor route: list of [x,z,y,room or -1,flag]; index |
| dw | u8 | crossing a threshold: 1 inward, 2 outward |
| hk | u8 | 1 climbing a window, 2 jumping from upstairs |
| hf | i32 | indoor enemy in sight, -1 none |
| tk_ | u8 | storm team number |
| dh, dy | ref,f32 | house and height at death (corpse placement) |
| vin | u8 | 1 riding in a vehicle/helicopter |

### 2.3 Unit fields added (w1_sim.js:23-25; others set lazily)

| Field | Meaning |
|---|---|
| sup | suppression 0-100 |
| hs | heavy-fire shock accumulator 0-120 (NAME CLASH: in Sim `u.hs` = mounted flag) |
| low | forced prone by shock |
| pnd, pt_ | pinned; seconds spent with sup > 74 |
| cvr | fraction of men in cover or in > .8 m deep ground |
| dgr | danger flag |
| mode | 'auto' 'st' 'cr' 'pr' (player posture order) |
| hm | house floor preference 0 any / 1 upstairs / 2 downstairs |
| bd {g,t} | bounding group 0/1 and time of the next swap |
| nat2 | nation key for grenades (`NW[kind.slice(0,2)]`) |
| lt[] | per enemy unit: last time seen by this unit |
| cn | conspicuousness 0..1 |
| shT | last firing time |
| ammo | crew weapons: k.mn or (rk 6, ags 50, mg 160, mo 60, other 48); infantry 99 (unused) |
| atN | AT rockets for Cold War squads: msl 4, foeV 9, else 6; undefined for WWII (unlimited) |
| fst, vt | disposable AT launchers; hand AT grenades (vt = 4 if sto/foeV, else 2, if the nation has them) |
| hin, en | house assigned; {h,e,t} chosen entrance |
| as | storm state (section 14.6) (NAME CLASH: for aircraft `u.as` is a state string) |
| face | yaw to defend |
| path, pi, trp, run, charge, order, still, mv, speed | movement; trp = path runs along trenches; still = seconds not moving; mv = men still moving |
| hgT, hgI | next grenade time outdoors, indoors |
| fcT tnT meT evT csT hotT | cooldowns: find cover, turn around, re-post after melee, evacuate fire, counter-storm; last time with enemies in the same house |

### 2.4 Kind record (KIND8/10/11 in eras8.js, eras10.js, eras11.js; factories eras8.js:3-10)

| Field | Default | Meaning |
|---|---|---|
| cls | inf | inf / gen (HQ) / art (crew weapons) / veh / air |
| sq[] | - | weapon key per man, n = sq.length |
| range | 380 | unit targeting range; HQ 45 |
| acc atk def mor | 1 1 1 80 | accuracy, melee attack, melee defence, starting morale. HQ mor 100 |
| gr rg | 2 0 | hand grenades per man; number of rifle grenadiers (last `rg` men who hold rif/kn weapons) |
| sto snp foeV aam hill run w | - | assault, sniper, AT role, SAM team, mountain, speed factor, purchase weight |
| plate | 1 | incoming small-arms multiplier (body armour) |
| fst msl | - | disposable launchers per squad; guided missile key |
| art: mg mo lob bl at rk ags aag msl hand | - | type flags; rk = rocket tubes, hand = hand-carried gun |
| art: range near reload su nb R kp kg cal pen ht ap am{shr,he} ns mn fa rl w2 cw | see below | ballistics |

Crew weapon factory defaults: mg {range620 reload1.5 su4 nb5 atk.7 mor82 n6}; mortar {range560 near70 reload5.2 R6.2 kp.55 kg4.8 su4 mor80}; field gun {range1150 reload6.5 su9 R8.5 kp.6 kg6.8 am shr.45/he.55}; howitzer {near170 reload13 R13 kp.72 kg15.8 su14}.

### 2.5 Personal weapon record (w1_arms.js:2-23; merged ARM+ARM2+ARM3 at :60)

`t` rif/lmg/smg/pst/flm/kn/atl; `r` range; `c` seconds per trigger; `mag` triggers per magazine; `ml` reload seconds; `nb` hit rolls per trigger; `p,L,q` hit curve; `sp` suppression per trigger; `mv` accuracy factor when firing on the move (absent = cannot); `ap` mm; `dm` vehicle damage; `jam` chance; `heat` mm; `v` m/s; `kg R sd` rocket warhead, lethal radius, dispersion; `msl aam` missile keys; `set` UNUSED in the read sim code; `snd` sound; `key`.

| Key | r | c | mag | ml | nb | p | L | q | sp | mv |
|---|---|---|---|---|---|---|---|---|---|---|
| rif default | 380 | 4.6 | 5 | 3.2 | 1 | .46 | 140 | .022 | 1.5 | - |
| g98 | 380 | 4.4 | 5 | 3.2 | 1 | .48 | 150 | .022 | 1.5 | - |
| snp | 620 | 6.5 | 5 | 4 | 1 | .92 | 480 | .06 | 5 | - |
| lew | 420 | 1.5 | 9 | 5.5 | 3 | .27 | 170 | .012 | 4.2 | - |
| m08 | 450 | 1.6 | 16 | 9 | 3 | .27 | 185 | .012 | 4.6 | - |
| bar | 360 | 1.4 | 4 | 3.4 | 2 | .33 | 150 | .012 | 3.4 | .35 |
| mp18 | 110 | .8 | 8 | 4.2 | 2 | .40 | 42 | .004 | 2.6 | .6 |
| sho | 50 | 1.3 | 6 | 6 | 3 | .62 | 20 | 0 | 3 | .7 |
| pst | 45 | 1.3 | 7 | 3 | 1 | .36 | 20 | 0 | .8 | .6 |
| flm | 26 | 2.4 | 7 | 30 | 0 | 0 | 1 | 0 | 26 | .3 |

Hand grenade `HG[nat]` {r throw range, R lethal radius, k peak kill, s shape, vt{r,pen,s}}. Example gb r30 R5.2 k.60; de r38 R4.4 k.52. Rifle grenade `RG[nat]` {r[min,max], c, R, k, s dispersion per metre (default .028), m rounds}. `FST[nat]` {heat,v,kg,R,sd,r}.

Weapon of man j: `ARM[k.sq[j % len]] || ARM[k.arm || 'pst']`. LMG and AT gunners carry at most 1 grenade.

---

## 3. Tick order (w1_sim.js:90-91) at 10 Hz

```
t += DT; tick++; copy x,z,dir -> px,pz,pdir; copy gun pose
hash()                                      // 4 m cells
every 5 ticks: vis()                        // section 5
for u in units:
  horse team step (towed guns)
  skip dead (except air); riding -> inStep
  veh -> vehStep | air -> airStep | rout -> routStep
  ok -> unitStep(u); if crew weapon gunStep(u)
menStep()      // every living, not riding man: man(i,u)
mslStep(); flyStep(); boStep()              // missiles, shells+grenades, aircraft bombs/objects
every 5 ticks: houseStep()
every 10 ticks: wrecks, building fire burn(), flames(), objectives()
```
Staggering: unit work uses `tick % N == u.id % N`; man work uses `(tick+i) % N`.

`unitStep` order (w1_sim.js:103-118): recent decay, centroid `mid`, boarding, SAM; [10 ticks] officer aura, cvr, dgr, ledger decay; suppression decay, shock, pinned; morale recovery and bleed; break test; [10 ticks] close AT; [5 ticks] target; path completion; bounding swap; storm or attack or hold logic; re-post after melee.

---

## 4. Orders and movement

### 4.1 Commands `cmd(u, o)` (w1_sim.js:68-72). Returns bool.

| o.t | Payload | Effect |
|---|---|---|
| form | - | always rejected |
| load | v = vehicle unit id | boarding (car spec) |
| stance | v = st/cr/pr | toggles mode to v or back to auto; clears ducks |
| floor | v = 0/1/2 | house floor preference; re-posts if in a house |
| halt | - | hold, clear path and charge, post within R 9 |
| bomb | x z r h | crew weapons only: area fire; h = house to demolish. If distance > .97 range moves to .85 range first |
| attack | target run charge | tgt = e; `close()` |
| move / garrison | x z dir run face | clamp to +-588; if the point is in a house with a SEEN enemy inside and unit is non-crew infantry -> storm; else `go()` |

Any order except stance cancels a storm (`quit`). Riding units use `rideCmd`, vehicles `vehCmd`, aircraft `airCall/airHome/helCmd`.

### 4.2 Threat direction `threat(u,x,z,dir)` (w1_sim.js:29-30)
Sum over enemies with n>=1, not riding, not air, state ok, seen <= 12 s, 4 <= d <= 420: weight `1/(d+25) * (gen .12 | art,veh 1.5 | else 1)` times unit vector. Add `.02*(sin dir, cos dir)` if dir given, else `.004` toward the enemy home edge (z axis only). Normalise.

### 4.3 Choosing positions `plan` and `post` (w1_sim.js:35-47)
```
R = o.R ?? clamp(9 + .95 n, 10, 19)
P = cov.pick(x,z,tx,tz,n,R, okSlot, {fire:1})
if not o.nohouse:
  h = house containing (x,z)
  if !h and P.length < .6 n and infantry and !o.only:
     nearest house within 9 m that has a 'corner' slot within 16 m, no enemy inside, fire <= .1
  if h and fire <= .2: I = berths(...)  -> if non-empty return I with I.h = h
  if (x,z) within .6 m of a pillbox: pick around the pillbox centre, R 26, min score -9
```
`okSlot`: slot free unless a living man of ANOTHER unit owns it; pillbox slots refused if a living enemy is inside.

`post`: free all slots; sort men so that lmg, snp, any weapon with `ap`, and atl choose first and take P in score order; every other man takes the nearest remaining slot (indoors + 3 m per metre of floor height difference). Men without slots scatter: with `e = P non-empty ? 1.5 : 0`, for q in 0..25: `a = 2.4q + k`, `rad = 1.2 + .42q + e`, `X = x + cos(a)*rad*1.35 - tx*e`, `Z = z + sin(a)*rad*1.35 - tz*e` (k = index of the leftover man). Reject nav cost >= 20 or solid. Score (lower better) = `.3 rad + sum over taken points (2.4-d)*3 if d<2.4 + .1*max(0, forward distance) - 1.2 if ground depth in (.25,1.4)`. On deployment men are teleported and marked arrived.

### 4.4 Crew weapon position `postGun` (w1_sim.js:51-61)
- MG: `cov.pick` R 17; or a window berth if the point is in a house; or pillbox (R 22, min -9). Gun placed .62 m (window .2) in front of slot 0 along its normal. Rest height `up`: step/win/pill .52; bag/wall/ruin .18; otherwise none (tripod on ground).
- Mortar: best crater with r >= 1.9, dry, within 15 m, score `.4 r - .12 d - 9 per other gun within 3 m`; else nav snap class 4. Other guns: nav snap class 4.
- Crew offsets [right, forward] in the gun frame: mg [0,-.75][-.72,-.35][1.3,-1.6][-1.6,-1.7][.3,-3.2][-1.2,-3.6]; mortar [-.75,-.25][.78,-.1][1.6,-1.4][-1.7,-1.5][.6,-2.8][-1.1,-3.0]; gun [-.75,-1.05][.85,-1.15][1.1,-2.6][-1.2,-2.9][2.0,-3.9][-.1,-4.4]. If solid: .8 m behind the gun.

### 4.5 Starting to move `go` (w1_sim.js:77-85)
1. class = 4 if crew weapon that is not mg/mo, else 0. If not charging and class 0 and not solid: snap goal to nav.
2. If not charging: `post` at the destination first (men get final goals before moving).
3. If assigned to a house: path ends 1.4 m outside the chosen gate `gate()` (14.3); already inside that house -> trivial path.
4. If class 0 and not charging: `nav.trench(from,to,5)`; use it if `len < 2.4 d + 12` and (an enemy is in the near list or `len < 1.35 d`).
5. Otherwise `nav.path`, with the danger multiplier `hot(u)` if class 0 and neither run nor charge.
6. Lanes: sort men by lateral position relative to the first leg; `lo = ((k+.5)/n - .5) * min(16, 1.75 n) + (r()-.5)*.8`; 0 on trench paths. `ab = t + r()*(run ? .35 : .8)`. `bd.t = t + 2.5`. Charging men get goal = enemy position and no slot.

`hot` (w1_sim.js:87): enemies seen < 20 s that are MG or vehicles; per 16 m cell multiplier `1 + .55` for each one within 330 m with line of sight (eye 1.2 to .8).

### 4.6 Moving `move` (w1_sim.js:139-158)
Goal selection: door station if the slot is inside a house he has not entered (`bound`), else own goal. Follows private path if present, else squad path with lane offset. Skips the path if within 7 m of the goal with no wall between and not on a trench path. Waypoint done if d < 2.6 (private or trench 1.0), or he has passed it and d < 9. Arrive at d < .28.

Base speed (first match):

| Condition | Speed | Posture |
|---|---|---|
| rout | 4.1*.95 | stand |
| mode pr, not in trench (depth > 1.2) | .62 | prone |
| mode cr, not in trench | 2.0 | crouch |
| pinned, not charging, not in trench | .62 | prone |
| charge | 4.1*1.02 | stand |
| run | 4.1*.93 | stand |
| danger: in trench / shocked (low) / else | 2.7*.9 / 4.1*.92 / 2.7 | stand |
| otherwise | 1.55 | stand |

Then: crew weapon cap mg 1.5 (run 2.3), mortar 1.6 (run 2.4), lob .85, other gun 1.05; `* k.run * pc`; terrain: wood .82, bush .9, ford .5, bog .5, rock .72 (hill troops .95), paddy .7, else 1; wire cap .42 (and forces standing unless prone); uphill slope sl > .08: `* max(.45, 1-(sl-.08)*1.5)` (hill .6 instead of 1.5); climbing out/in where detail height rises > .45 m over .6 m: cap .9.
Deep water (code 4) blocks. Turn rate 7 rad/s (prone 2.2).

Posture change freeze `shift` (w1_sim.js:127): .7 s going prone, .6 s getting up from prone.

Gate to move (w1_sim.js:134-135), not routing: needs `!on && t >= ab`.
- pinned, not in trench, not charging, distance > 3: moves only if mode auto and distance < 9.
- shocked (`low`), not run/trench path/charge/crew, mode auto, has path, distance > 6, not in trench, not in wire: only the half squad with `((i-o)&1) == bd.g` moves. `bd.g` flips every `3.2 + 1.7 r()` s while moving and shocked. This is the fire-and-movement rule.

Steering `steer` (w1_sim.js:172): for each neighbour within 1.25 m that is ahead (cos >= -.2): `k = (1.25-d)*.9`, push sideways k plus .4k away. Obstacles sampled at 1.6 and .8 m ahead: sideways 1.6. Hard obstacles push out to box half size + .4. `solid` = building boxes (not thin, not ruined, margin .35) and wrecks (margin .3).

Stuck: no .5 m progress for 5 s (not in trench) or moved < 30% of the step accumulating 1.6 s -> private nav path; after 6 tries he declares himself arrived where he stands.

Door queue: within 4.5 m of the door station, waits if others are nearer and d < .9 + .75*queue.

### 4.7 Attack approach `close` (w1_sim.js:75), re-evaluated every 3 s (charge 1.2 s)
Charge: storm if the enemy is in a house, else run straight at it. Otherwise stop distance R: art .8 range; snp 330; foeV: AT launcher .72 r, WW2 150, else 110; sto 55; flamethrower 18; else 135. If (d <= R and line of sight) or (lob and d <= .95 range): stop, post R 10 facing the enemy. Else move to a point `LOS ? .92R : max(20, min(R, d-30))` from the enemy.

### 4.8 Automatic hold behaviour (w1_sim.js:116-118)
- In danger, cvr < .45, mode auto, not crew, not HQ, cooldown 7 s: plan R 15 without houses; if slots found > n*cvr + 1, run there.
- Threat more than 1.75 rad off the facing and a visible enemy < 320 m, cooldown 12 s: re-post facing the threat.

---

## 5. Perception

### 5.1 Eye height above coarse ground `eye(i)` (w1_sim.js:93)
In a house: `max(.5, base + fl + (crouch 1.0 | 1.5) - ground)`. At a slot: step .62 exposed / .45 ducked; comm .2; pill 1.2; hole, rub, bank .62; bag, wall, ruin 1.12; other 1.35. Open: `max(.15, (1.6|1.0|.42) - .82*trench depth)`.

### 5.2 Conspicuousness `con(u)` (w1_sim.js:94)
Vehicle 1. Fired within 4 s: AT gun .9*ns; loud gun (ns>.8, not mg) .8; else .9. Otherwise mean over men: moving > .7 m/s upright 1 (in trench > 1.2 m: .3); at a slot .34; prone .3; crouch .5; stand .8. Whole result *.55 if the unit centre is in wood.

### 5.3 Visibility `vis` every .5 s (w1_sim.js:97-99)
```
for e: seen += .5; near list cleared; cn = con
for u (alive, on field), for e enemy, not air, not riding:
  lit = night and (e fired < 3 s ago or within 130 m of a flare)
  if d > (lit ? 430 : S*nv) skip          // S = sc.sight || 900; nv night optics 1/1.5/2.1/3.6
  see = max(55, (lit ? 494.5 : S<500 ? S*nv : (e WW2+ vehicle or AA) ? 960 : 700) * e.cn * (u sniper 1.4) * (e Cold War, day 1.35))
  if d < see or u saw e < 6 s ago: up to 3 random (man, man) pairs; look() -> seen
  if seen: lt[e] = t
  k = t - lt[e]
  if k < 1.6 or (d < 40 and k < 8): near.push{e,d,l:k<1.6}; e.seen = 0
  else if d < 70: near.push{e,d,l:false}
sort near by d
```
`look` = both can see out of their window (`apt`, 14.7) and `W.los(xi,zi,eyeI,xj,zj,eyeJ)`; vehicle eye 2 (seen at 1.6). `los` (w1_land.js:73) steps d/8 (2..60) against the COARSE terrain; woods accumulate path length weighted (1-.9 churn), block above 38 m when the ray is < 9 m high; grove (14) blocks above 130 m (< 5 m high); building boxes block.
Night sight (hours.js:5): sun 190, clear 165, dull 120, mist 85. Day mist 290 (skirm.js:13). Flares (w1_sim.js:96): per side every 19-33 s, onto the nearest enemy 50-460 m from a friendly squad (beyond 330 only if it fired < 8 s ago), jitter tri*45, height 95, life 27 s.

### 5.4 Danger flag (w1_sim.js:102)
`sup > 5 || same-house fight < 3 s ago || casualty < 9 s ago || visible non-HQ enemy < 430 m`.

### 5.5 Squad target `target(u)` every .5 s (w1_sim.js:120)
Candidates: visible near entries, d <= 1.05 * range; vehicles only if foeV, crew weapon, or d < 34.
`s = 120 - .45 d + 60 cn - 90 (rout) + 26 (mg) + veh`; veh: foeV WW2+ `40 + 230*max(.12, pierce chance)`, foeV WWI 260, mg -160, other gun 200, else -20. Sniper +90 for art/HQ and +.25 d. Ordered target +300. Current +22.

---

## 6. Suppression, shock, morale

### 6.1 Input: `press1(e, v, by, heavy)` (w1_sim.js:219)
```
k = (cvr > .6 ? (trench ? .36 : .5) : (moving and (run or charge)) ? 1.05 : 1.5)
    * (HQ .4) * 1.15 * (mor > 100 ? .72 : mor < 78 ? 1.2 : 1) * (officer near .8)
sup = min(100, sup + v k)
if heavy: q = min(34, v k); hs = min(120, hs + q); morale -= .007 q
```
Ignored by vehicles and air.

| Source | v | heavy |
|---|---|---|
| personal weapon trigger | a.sp * (moving .7) * (d<60 ? 1.25) | only lmg |
| HMG burst | 2.9*k.su / hitUnits^.6 | yes |
| blast | clamp(7 kg^.42, 6, 46) * (1 - d/(1.9R)), d = nearest man | yes |
| shrapnel burst | 17 | yes |
| flamethrower | 30 | yes |
| napalm | 46*(1-d/60), d<48 | yes |
| pillbox hit | 24 | yes |

### 6.2 Decay and states (w1_sim.js:105)
```
f = DT*(3.6 + 2 (officer within 70 m) + 1.6 (cvr > .6))
sup -= f;  hs -= .8 f
th = 34 + .42 morale
low = low ? hs > .3 th : hs > th            // hysteresis
pt_ = sup > 74 ? pt_+DT : 0
pnd = sup > 74 && (low || pt_ > 4)
```

Thresholds on `sup`: 30 men start ducking; 34 duck animation; 40 fire interval *1.3; 50 reload *1.25; 58 no SAM; 60 no limbering; 66 gun crew ducks; 70 no close AT; 72 morale bleed; 74 pinned timer; 80 crew weapon mostly silent.

### 6.3 Morale (w1_sim.js:106-107)
- cap = `mor*(1 - .45*(1 - n/n0))`. Below cap: `+DT*((no casualty 7 s and sup<30 ? .8 : .08) + officer .6)`.
- sup > 72: `-DT*(cvr>.6 ? .35 : .95)`.
- Break if morale < 13 (HQ exempt), or n/n0 < .25 and morale < 30.
- `recent *= .985` per tick (10 Hz).
- `dm(u,key,v)`: subtracts and logs by cause (sup, gun, cas, rear, melee, fire, gen, rout) for the UI; the ledger decays *.93 per second.

---

## 7. Soldier state machine `man(i,u)` (w1_sim.js:128-137)

```
1 towing a gun with horses -> towMan
2 st == thr: 1.75 s immobile, then idle
3 boarding -> brdMan
4 melee: if engaged, or every 3rd tick and not routing:
     j = nearest enemy within (charge or sto ? 2.6 : 1.9)
     valid if not vehicle/air, same enclosure, same room and |dfl| < 1 indoors, not crew weapon -> melee()
     else if was engaged: clear, meT = 2.2, ready
5 inside a house -> indoor() (14.5);  storming and outside -> stackMan()
6 trn = depth > 1.15; movement gate (4.6) -> move()
7 stay()
```

### 7.1 `stay` (w1_sim.js:176-192)
- Crew of a set weapon: crewJob (10.1) returns first.
- Usable target: `will && target alive && d < a.r && (no slot or slot.f) && not crew && !(in trench without a slot)`. AT gunners (Cold War) choose their own vehicle target `atTgt`: score `pierce + .4(1-d/r) + 1 if ordered`, must exceed .12.
- Per-man constant `q = frac(rnd*13.7)`.
- lowS (posture while hidden): slot.st (mode pr -> 2 if slot.st<2 and not in trench); no slot: pr 2, cr 1, st (pnd?2:0), auto (low 2; sup>5 or q>.6 -> 1; else 0).
- hiS (posture while firing): slot.fs; no slot: pr 2, cr 1, st (pnd?2:0), auto (low 2; tgtD>70 or q<.4 -> 1; else 0).

| State | Condition | Behaviour |
|---|---|---|
| Calm | no danger and no target | up=0; stand (some crouch: q < .6 at slots with st 2, < .3 at others, after still >= 2 s); top up magazine silently when tm < -2 |
| Reload | mag <= 0 or st == reload | up=0, lowS; time ml*(.9+.25r)*(sup>50 ? 1.25); then tm = .3+.5r. AT gunner: atN-- per reload; at 0 his weapon becomes a pistol permanently |
| Duck roll | sup > 30, dk <= 0, not up | per tick chance clamp((sup-30)/70*(slot ? 1 : .8), 0, .93) -> dk = .7+1.5r |
| Hidden | dk > 0 or no usable target | up=0, lowS; may throw a grenade (every 25 ticks, dk < .4). Grenade launcher men (`kn`) crouch and use rifg |
| Exposed | otherwise | up=1, hiS, tm >= .55+.7r on first exposure |

Exposed: re-pick target man every 17 ticks or when lost; turn 5 rad/s; every 25 ticks try a hand grenade; rifle grenadier tries rifg; fire when `tm <= 0 && aim error < .12 rad && posture settled > .35 s (.8 if prone is involved)`.

`pickMan` (w1_sim.js:197): 7 tries; first 4 on the squad target, then one of the 3 nearest visible non-vehicle units in range; needs `sees`.

### 7.2 Marching fire `walkF` (w1_sim.js:160-165)
Requires a.mv, standing, will, not crew, tgtD <= min(.9 r, 250), target within -1..+1.3 rad of heading; rifles and LMGs not if speed > 3.2 unless charging. Empty magazine: reload ml*(1.3+.3r) while walking. First shot delay .35+.4r. Fires with mv flag (accuracy * a.mv, suppression *.7).

---

## 8. Direct fire (w1_sim.js:202-217)

```
cadence: tm = c*(.82+.36r)*(sup>40 ? 1.3 : 1); mag--; jam chance -> tm += 5, mag = 0
s = (1 - min(.75, .0075 sup)) * (moving ? a.mv : 1) * k.acc * (prone 1.08) * (target k.plate)
for each of nb rolls: first at target man, others at a random man of the same unit within 7 m of him
   P(kill) = odds * s
odds = (q + p exp(-d/L)) * (.045 + .44 exp(-d/38)) * expo
then press1(target unit, sp...)
if at a slot and not moving: chance .28 + .006 sup -> dk = .6 + 1.8 r     // shoot and duck
```
Target > 1.1 r: tm = .8, no shot. Line of sight lost: tm = .3. One hit = one kill; there are no wounds in WSim.

`expo(j, X, Z, i)` (w1_sim.js:213-217):
```
same house, or both in trench (depth>1) and d < 13            -> 1.25
e = TS[sta] * (v > 2.2 ? .62 : v > .8 ? .85 : 1) * (wood .6 | bush .85 | rock .75)
at slot K: f = cos(angle between slot normal and shooter)
   K.arc <= -1 or f > K.arc     -> (1 - (up ? K.q : K.qd)) * (wood .7)
   f > K.arc - .35              -> e*(1 - .5 K.q)
depth > 1 -> e*.10;  depth > .45 -> e*(prone .4 : .75);  else e
```
Note that the covered result ignores posture and speed: it is an absolute exposure.

Small arms vs vehicles: `ap` weapons call vehHit with `ap*exp(-d/900)`; others can hit crew of open vehicles: `L.op*.05*nb*exp(-d/170)`.

---

## 9. Grenades, anti-tank, flame, melee

### 9.1 Hand grenade `bombs` (w1_sim.js:221-224)
- Squad cooldown `hgT`: sto or charge .7+.7r s, else 2.2+2.2r. Called every 20 ticks while charging/sto on the move, every 25 ticks at a position.
- Candidate: random man of each near unit within R+14; distance limits (3 veh | 1.2 thrower indoors | 4 target indoors | 7.5) < d < HG.r; nearest wins.
- Throw chance .8 (sto/charge) or .42. Beyond 15 m: never the last grenade; and at a non-vehicle, non-gun target with cvr < .3 only 40% (sto/charge) / 15%.
- Not thrown if a friendly grenade is already heading within R, or any friend is within .72 R of the target.
- Target indoors: only through a window/open door via lobWin (14.7), distance <= .8 r, no friends in that room.
- Release .62 s after the throw starts; scatter s = .8+.05d (tri per axis); flight clamp(d/14.5,.8,2.4); fuse after landing .5+.9r; arc height 2.2+.16d; blast kg .65, R, k from HG. If the thrower dies before release it drops at .5 m. Window version: T min .6, fuse .6+.8r, arc .9+.1d.

### 9.2 Rifle grenade / light mortar `rifg` (w1_sim.js:225)
Range RG.r; ammo rgn; cooldown c*(.85+.4r); scatter 2.2 + d*s; flight clamp(d/52,1.4,3.6); arc .26 d; impact fuse; kg .5. 80% skip (retry 3 s) if target cvr<.35, not a gun, n<5. Not vs vehicles.

### 9.3 Rocket launchers `launch`, `tubeAT` (w1_sim.js:227-228)
Against infantry only if the man is in a house or (unit cvr > .5 and 40%). After firing: tm c*(.85+.3r), duck 1.2-3.2 s.
Dispersion sd = (a.sd||.017)*(target speed>1 ? 1.5)*(1+.01 sup)/acc; yaw tri*sd; range d*(1+1.3 sd tri); T = D/v; ballistic with g 9.8 aimed at vehicle height 1.15 or .9; warhead R (3.2), kg (1.5), heat mm vs armour.

### 9.4 Close anti-tank `closeAT` every 1 s (w1_sim.js:230-233)
Nearest visible vehicle within 80 m (FST: r+12). Nearest eligible man (not melee, throwing, atl, lmg; idle >= 2.5 s) with LOS.
1. FST (Cold War disposable): d < r, pierce > .08, chance (.30 if d<.6r else .14)*(1-.008 sup).
2. WW2 Panzerfaust type (fst>0, no FST): d < 58, pen 200, chance .34*(1-.008 sup), v52 kg1.6 R3.4 sd.028.
3. Hand AT `vt`: d <= vt.r, chance .4*(1-.008 sup), needs pierce > 0 or d <= 7. vt.r > 40 -> rifle AT grenade (v46 kg.7 R2.6 sd.032). Else thrown: scatter (.35+.055d)*1.6 tri, T clamp(d/12.5,.45,2), fuse .9 if d<8 else .03, hits if within .5*width+1.1 m at burst, pen vt.pen, otherwise blast R3.2 kp.5 kg1.1.

### 9.5 Flamethrower `flame` (w1_sim.js:235-237)
r 26, trigger 2.4 s. Every enemy in the hash cells touched by a 4.2 m box around the target man, reachable by close1 (same room, or both outdoors): kill .36 (*.7 inside any structure). `around2` has NO radius test, so the real zone is 3-4 cells = 12-16 m square. Then press 30 heavy, vehicle burnHit .10, a ground fire 5 s (r 2.2; also cell-based, 8-12 m square; .12 per second to anyone, own side included), 50% chance to ignite the target's house if it is a styled house.

### 9.6 Melee `melee` (w1_sim.js:239-240)
Turn 9 rad/s, close at 1.6 m/s until 1.25 m. First swing after .45+.6r, then every 1.15+.6r s.
`p = clamp(.34*atk/def/sqrt(atk_enemy)*(charge 1.3)*(enemy crew 1.4)*(enemy prone 1.4)*(enemy routing 1.8), .08, .85)` -> kill 'x'; miss -> enemy morale -1.2.

---

## 10. Crew-served weapons

### 10.1 Set up, crew, traverse (w1_sim.js:254-263)
- Not set: light weapons (mg, mo, hand) are carried by men 0-1 at their midpoint; heavy guns are pushed at up to 1.35 m/s, dir 1.2 rad/s. When within .35 m and men 0-1 have arrived: turn 1.5 rad/s to the normal, then set; delay tm mg 2.2, mortar 3, gun 3.5.
- Traverse mg 1.1, mortar .5, gun .28 rad/s; idle return .3. MG on a parapet (`up` set) with target > 1.25 rad off its normal and still > 6 s: relocates.
- Fire gate: tm <= 0, |error| <= .12 (mg) / .04, ammo > 0. `tm -= DT*eff`, `eff = min(1, .3+.18 crew)*(1 - min(.8, max(0,sup-35)/70))`. sup > 80: 85% -> tm = .6.
- Crew ducks when sup > 66 and `frac(rnd*7 + .31 t) < (sup-50)/60`. Man 0 fires, man 1 feeds, others guard; MG men 2+ act as ordinary soldiers.

### 10.2 Target choice `gunTgt` every .5 s (w1_sim.js:265)
`100 - d*(mg .28 | .06) + 30 LOS - 70 rout`; non-LOS allowed only for lob with seen < 2.5 s. Vehicle: MG -400 (armour > 8) or -60, (Cold War HMG with ap > armour/.9: +90); lob -60; AP gun (at 70 | 20)+240*pierce; else 230. AT guns vs men -60. MG vs men +70 cn, -35 if cvr > .6. Others vs men: cvr>.6 (lob 45 | 12) else (has shrapnel 45 | 15), +28 crew weapon. Friends within R*(lob 1.7 | 1.25): -500 (not MG). Ordered +300; current +20. Accept if > -200.

### 10.3 Machine gun `rakeW` + `beam` (w1_sim.js:268-271)
tm = reload*(.85+.3r); ammo -.5; every 18th burst +5.5 s (belt/water).
nb (5) rolls, each on a random man of the target unit (or any enemy within the cells of a 9 m box if area fire), needs LOS from muzzle height (1.3, or g.y+.62 upstairs):
`p = (.007 + .050 acc exp(-d/250)) * (1 - min(.6, .006 sup)) * expo`. Then press 2.9*su / hits^.6 heavy to every unit hit; area fire with no hit presses units within 12 m cells.
Autocannon (fa.ca >= 30) adds 2 small bursts R3 kp.45 kg.7 within +-3.5 m.
`beam` is also used by vehicle and helicopter MGs with other p0/L/su.

### 10.4 Mortars, guns, howitzers `shoot1` (w1_sim.js:273-277)
- Shell: HE; shrapnel if target cvr < .5, not indoors, chance 1.5*am.shr; AP or HEAT vs vehicle (HEAT if its pierce is better by .04).
- Area fire: uniform disc radius r (6). Consecutive shots within 16 m of the last aim: adj = 0..4.
- Dispersion `s = base*(1.5-.2 adj)*(1+.008 sup)`; base: lob .034; vs vehicle WW2+ .0058 (recoilless .0092), WWI .012, *1.45 if it moves; WW2+ vs men .010; WWI .013. Range error tri*d*s*(mortar 1.25, lob; 1.8 direct), yaw tri*s*(.7 lob | .6).
- Speed for direct fire: WWI 320; WW2+ HE 400, AP 500, Cold War AP 800, recoilless 300. Lob flight time clamp(mortar 3.4+.0062d | 2.6+.0042d, 2.4, 8.4).
- Reload *(.88+.24r), and *1.35 for everything but mortars. Direct fire needs LOS 1.3 -> 1.0 (veh 1.5). Shrapnel bursts 5 m up, about 9 m short.
- Muzzle: mortar .2 m ahead at 1.1; gun 1.7 m ahead at 1.15; howitzer 1.6.

### 10.5 Automatic grenade launcher `rakeG`, rockets `salvo` (w3_msl.js:49-50)
AGL: nb grenades .16 s apart, scatter (2+.02d)*(1.5-.2adj)*(1+.008 sup), z*1.3; T clamp(d/62,.9,6); arc d*(.1+.00022d); kg .4; ammo -.6; every 9th burst +6 s.
Rocket launcher: k.rk tubes, one per .42-.54 s; s=.05*(1+.006 sup); yaw .8 s tri; range 1.35 s tri; T clamp(2.4+.0036d,2.4,7.6). Not fired if friends within 2.4 R.

### 10.6 Guided missiles (w3_msl.js; full logic for the vehicle/air spec, summary here)
Launch at .35-.45 v; acceleration 1.9/s (AA 2.6) toward v until 1.05*r/v, then drag .22/s; dud probability M.f. Guidance: mclos wanders (Ornstein-Uhlenbeck, sd M.sg*(1+.014 sup)), saclos/laser fixed error ex,ey ~ sd M.sg; fnf no operator. Loses control when the operator is dead, sup >= 72 (mclos 46), vehicle moving > .6, or LOS lost for .7 (mclos) / 2.4 (las) / 1.1 s. Turn .8 (mclos) / 1.25 / 2.6 (AA) rad/s. Hit -> pushed as an HE shell with ap [pen], v <= 220.
SAM kill chance rolled at launch: `pk[jet]*(1-.35(d/r)^2)*aspect/(1+.01 sup)`, flares *.25/.48.

### 10.7 Horse teams (w1_tow.js)
Used if path length > clamp(34/(1/v_push - 1/v_team), 48, 95), sup <= 60, no enemy within 75 m. Hitch timeout 55 s; aborted by a visible enemy < 38 m. Horses killed by blasts `min(.85,1.1kp)*(1-d/(1.15R))`. Team parks 20-44 m behind the gun out of enemy view.

---

## 11. Projectiles and blast

### 11.1 Shell flight `flyStep` (w1_sim.js:279-284)
Sub-steps n = max(2, ceil(speed*DT/1.5)); g 9.8; no drag. Per sub-step, in order: airburst timer T; ground (y < ground+.05) -> boom (napalm spreads fire); helicopter; vehicle hull box (not the firer's first 5 m; own side only for lob) -> vehShell; wood below 10 m: .012 (*1.5 lob) chance of tree burst; building box (after 6 m): pillbox -> pillHit, ruin -> boom, house -> smack (penetration, ruin.js). Removed after 14 s or beyond +-900.
Grenades and mortar bombs of squads (`lob`) are parametric arcs, tested only at the end point.

### 11.2 Blast `boom(x,y,z,b,nb)` (w1_sim.js:287-294)
For men within 1.9R (3D distance above ground, 2D inside the same room):
```
p = kp*(kg>3 ? .36 : .66)*(kg>60 ? min(2.6, sqrt(kg/60)) : 1)*(1-(d/(1.25R))^1.1)     d <= 1.25R
burst inside a trench: man in trench: d<7 *1.35 else *.5;   man outside: *.22
burst outside:         man in trench: d<1.6 *.8 else *.10
otherwise: prone *.42, crouch *.75; slot 'hole' *(d<1.5 ? 1 : .3); other slot facing the burst (cos>.2) and d>1.2 *.35
pillbox: *(kg>20 ? .25 : .04), burst inside *1.2;  wreck or other non-room enclosure *.18
house: * hhit (14.7);  own side *.85
```
Then: suppression (6.1) to every unit with a man inside 1.9R; vehicles within max(2.4,.35R) of the hull -> near_; horses; helicopters.
Ground effects if kg > 3 and near the ground: crater r = .60 kg^.34 (*.75 mortar flag, *.72 mortar whistle); not in trenches; new crater adds 'hole' slots; wire cut within 1.15 r (full if kg>12, else half); trench caved in 60% if kg>10; sandbags/hedgehogs destroyed within r+.35 l with chance min(1,kg/14); nav.touch. If !nb: building blast.
Friendly fire: blasts, shrapnel, ground fire and napalm hit all sides. Bullets never hit friends.

### 11.3 Shrapnel `shrap` (w1_sim.js:299)
Cone 30 m forward from the burst: half width w = 1.8+.2q; `p = .10(1-.7q/30)(1-.55 o^2)*clamp(1.35-.1|h-5|,.2,1)*[1,.8,.7][sta]`; trench *.2, indoors *.03, wood *.6.

### 11.4 Napalm (w1_sim.js:296)
13 patches along 36 m of the flight direction, +-5.5 m sideways; each burns 9-18 s (r 3.4), kills .34 at once (*.45 enclosed) in the cells around, ignites houses .4.

### 11.5 Pillbox `pillHit` (w1_sim.js:309)
hp 100; loss 46 (kg>30), 17 (>14), 8 (>8), 5. Each man inside dies with kg*.004 per hit; .7 when it breaks.

### 11.6 Building damage hooks (ruin.js)
Poncelet penetration `depth = m/(2 A a b) ln(1+b v^2)`; blast radius ~ cbrt(filler) (`PH[kind]` = [kg, calibre m, v0, filler kg, long 0/1]); wall panels 2.2 m wide; house collapses when > 45% (36% without roof) of panels or two full sides are gone, or by fire. Hooks needed by infantry: wall panel gone -> new entrance (14.8); house razed -> men inside 55% die, others thrown out, slots replaced by rubble (w1_sim.js:307); fire level h.fire 0..1.9.

---

## 12. Cover slots `Cov` (w1_cov.js)

### 12.1 Kinds (w1_cov.js:6-12)
st hidden posture, fs firing posture, q fraction blocked while exposed, qd while ducked, arc cos of protected half-angle (-1 = all round), w pick weight, f can fire, om = omnidirectional (stand on the far side).

| kind | name | st | fs | q | qd | arc | w | f |
|---|---|---|---|---|---|---|---|---|
| step | 战壕 | 1 | 0 | .86 | .985 | -1 | 1.0 | 1 |
| comm | 交通壕 | 1 | 0 | .97 | .985 | -1 | .42 | 0 |
| hole | 弹坑 | 2 | 2 | .60 | .93 | -.1 | .66 | 1 |
| bag | 沙袋墙 | 1 | 1 | .66 | .95 | .25 | .86 | 1 |
| wall | 石墙 | 1 | 1 | .62 | .95 | .3 | .82 | 1 |
| hedge | 树篱 | 1 | 1 | .16 | .24 | .2 | .36 | 1 |
| hog | 钢拒马 | 2 | 2 | .34 | .55 | .1 | .52 | 1 |
| bank | 路堤 | 2 | 2 | .62 | .95 | .2 | .74 | 1 |
| corner | 屋角 | 1 | 0 | .60 | .97 | .42 | .72 | 1 |
| back | 屋后 | 1 | 0 | .97 | .97 | .5 | .34 | 0 |
| win | 房子 | 1 | 0 | .74 | .97 | -1 | .94 | 1 |
| post | 房子 | 1 | 0 | .9 | .97 | -1 | .4 | 0 |
| ruin | 废墟 | 1 | 1 | .60 | .93 | -1 | .84 | 1 |
| rub | 瓦砾 | 2 | 2 | .52 | .86 | -1 | .68 | 1 |
| wreck | 残骸 | 1 | 0 | .60 | .96 | .3 | .76 | 1 |
| tree | 树干 | 1 | 0 | .44 | .80 | .5 | .46 | 1 om |
| rock | 石头 | 1 | 1 | .58 | .92 | .4 | .62 | 1 om |
| pill | 碉堡 | 0 | 0 | .95 | .995 | -1 | 1.1 | 1 |

### 12.2 Slot record
x z nx nz (outward normal) k (kind) ow (owner man) rf (object) up (floor) sd (house wall 0-3; -1 door/stair guard; -2 reserve; -1 also default) rm (room) yy (extra standing height) dead nxt. Hash: 8 m cells, 152x152, origin -608. Slots beyond +-596 are not created.

### 12.3 Generation (w1_cov.js:21-43)
Fire trench every 1.7 m, both faces (offset hw-.30 front, hw-.24 rear, needs dt < -.6); communication trench every 3.4 m; crater r >= 1.25: 3 slots (5 if r>2, 7 if r>3) at .66 r, facing outward; sandbag line every 1.5 m, +-.72 m; walls/hedges/banks every 2 m, both sides (.75 / 1.0 / half width+.5); intact house: 8 corner slots, back slots every 2 m, all windows and posts of `rooms(h)` (range h.c0..h.c1); ruin/rubble: ring of slots every ~2 m; pillbox 8; trees r >= .2; rocks > .72; wrecks every 1.3-1.5 m (added at run time). Skips water, ford, bridge.

### 12.4 `pick(x,z,tx,tz,n,R,free,o)` (w1_cov.js:49-51)
```
for slot within R, free, not win/post (unless o.win):
  dt = om or comm ? 1 : n . t
  reject if dt < (arc > -1 ? max(.1, arc) : step ? .35 : -.35)
  s = w + .30 dt - .95 (d/R)^1.3 + (up ? .04 : 0) - (o.fire and !f ? .5 : 0)
sort desc; stop at n or s < (o.min ?? .12); skip if within 1.05 m of a chosen one on the same floor
```
om slots stand at r+.42 on the side away from the enemy.

---

## 13. Navigation `Nav` (w1_nav.js)

Grid 300x300, 4 m, origin -600. Classes: 0 foot, 1 large tank, 2 small tank, 3 wheeled, 4 pushed gun.
Terrain codes (land.js:4): open0 wood1 bush2 ford3 deep4 bog5 road6 bridge7 house8 wall9 rock10 yard11 ice12 paddy13 grove14 works15.

Relative speed VT[code][class]:

| code | foot | big | small | wheel | gun |
|---|---|---|---|---|---|
| open | 1 | 1 | 1 | .55 | 1 |
| wood | .74 | 0 (.45 if churn>.5) | same | same | .4 (.45) |
| bush | .9 | .85 | .8 | .35 | .7 |
| ford | .5 | .55 | .5 | .2 | .35 |
| deep | 0 | 0 | 0 | 0 | 0 |
| bog | .5 | .38 | .36 | .12 | .2 |
| road | 1.06 | 1.05 | 1.05 | 1.9 | 1.3 |
| bridge | 1 | .8 | 1 | 1 | 1 |
| house | 1 | 1 | 1 | 1 | 1 (boxes decide) |
| wall | .5 | .8 | .7 | .15 | .25 |
| rock | .66 | .62 | .55 | .15 | .25 |
| yard | 1 | 1 | 1 | 1 | 1 |
| ice | .8 | .7 | .8 | .5 | .6 |
| paddy | .68 | .4 | .4 | .2 | .3 |
| grove | .95 | .45 | .4 | .3 | .6 |
| works | .3 | .5 | .4 | .1 | .12 |

Cell cost (w1_nav.js:14-16): `1/v*(1+max(0,slope-.12)*(foot 3 | 5)+(slope>.55, vehicles: 8))`; churn ch: wheeled off-road *(1+2.4ch), gun 1.2, tanks .45, foot .25; wire + wr/4*(9,.4,1.2,40,30) with wr = corners in wire; trench deeper than 1.3 + (.8,2.2,7,INF,14); shallower > .7 vehicles +(.6,1,3); building box within 2.6 m INF, within 3.8 m + (.6 foot | 3); ruins + (1.2 foot | 6 big tank | INF); border > 592 INF; wrecks INF.

`path`: if no danger function and straight segment cost < 1.25*distance: direct. A* 8 directions, edge = mean cost * (4 | 5.657) * danger; no diagonal past INF corners; heuristic octile*4*.95; unreachable goal -> path to the closest reached cell. String pulling looks ahead up to 26 nodes, accepts if cost <= 1.02*path+.5 (with danger: 4 nodes, 1.05).
`main(k)` largest connected area (deployment), `snap` nearest passable, `touch(x,z,r)` local rebuild (craters, wrecks, ruins).
`trench(x0,z0,x1,z1,rm)`: both ends within rm of a trench; Dijkstra over the junction graph `W.jn`.

---

## 14. Houses

### 14.1 Room plan `rooms(h)` (w1_rooms.js:9-47), deterministic from the house record
Frame: X along width, Z along depth, +Z front. Walls s: 0 +Z, 1 +X, 2 -Z, 3 -X; `u` = coordinate along the wall. Uses the real openings `h.ops` = [kind 'd'|'w', wall, u, sill y, w, h] recorded by the mesh builder (house.js:271), which means the mesh must be built first.

| Field | Content |
|---|---|
| t W D ix iz | wall thickness (.34; hull .5; abbey 1; reich .4), usable size, inner half sizes |
| fl[] nf | floor heights above base, 1-4 floors; new floor when sills rise >= 1.9 m with >= 2 windows |
| hull hall | shell without floors; open hall (no partitions) |
| rm[] | {id f i j x0 x1 z0 z1 y nb[{r neighbour, p points, s +1 up/-1 down, st stair}]} |
| win[] | {s u y w h f x z nx nz r up cut}; cut = loophole made where a wall has no window; man stands .44 m inside |
| ext[] | {s u w h k 'd'|'h'|'w' nx nz ix iz ox oz mx mz r f}; inside/outside/middle points |
| post[] | {x z nx nz f r e}; e door index, -1 stair guard, -2 reserve |
| st[] dr[] fu[] | stairs, inner doors, furniture |
Room span 13 (hall) / 6 (area > 170 m2) / 4.7 m; two rows if depth > 9.4 (hall 16).
`livable` excludes wreck, rock, pile, gate, castle, windmill, small towers etc., round huts, size <= 4 m, ground step > 1.2 m.
`way(P,a,b,bad)`: Dijkstra over rooms, cost centre distance + 5 stairs / .5 door + bad(room).

### 14.2 Battle state `B = h.B` (w1_house.js:10)
ext copies {open, bar (barred), q (next man time), kt, no (blocked), gt}; own[room]; n[side][room]; cl[side][room] time cleared; tot[side]; side; since; us[] units inside; hot last contested time; fought. Doors blocked by water, boxes or solids are unusable; if none is left, ground windows become entrances (max 3).

### 14.3 Entrance choice `gate` (w1_house.js:45)
Lowest `d + (behind the house ? .9 r) + (window 7) + storm(hole -6, barred +4) + max(0, n.threat)*(storm 6 | 9) + (leaving into an enemy room 60)`.

### 14.4 Windows and posts `berths` (w1_house.js:37-41)
Kinds: window, guard post, reserve. Want guards: n>=9 -> 2, n>=5 -> 1, placed as 5th and 9th man. Window score `(1+2.2 max(0,n.t))/(1+men on that wall) + floor bonus (f0 .2, f1 .35, else .1-.12f) - .05*men on floor`; guard `(f0 1 | .4) - .1F`; reserve `(f0 .3 | .2) - .05F`. Floor preference violated -5; room held by the enemy -20; spacing d2<1.2 -3, <4 -1.6, <10 -.25. Gun: `4 n.t + (f1 .6 | .2f)`, crew near it.

### 14.5 Man inside `indoor` (w1_house.js:65-76)
Priority: finish crossing a threshold; fight an enemy in sight; storm clearing; go to / stay at own slot; hold; leave.
- Enemy list refreshed every 4 ticks; reaction delay `.22+.35r+(not at post .2)+.004 sup`.
- `fightIn`: turn 9 rad/s, fire when error < .25; if storming, or no usable gun, or empty and d < 4: rush at 2.53 m/s to 1.1 m in the same room (bolt rifles between shots, automatic weapons only when empty). Uses the normal hit formula with expo 1.25.
- `watch`: enemy in an adjacent room (guards: two rooms away) -> crouch, aim at the door; every 10 ticks 5% throw a grenade through.
- Doors: opened in .5 s, enemy-barred 1.6 s; one man per .5 s (width > 1.8: .28). Speeds in 2.1. Followers wait up to 1.1 s behind a stopped man.
- Leaving `wayOut`: cheapest exit not in an enemy room; windows +5, upstairs jump +14 (also when routing or cost > 45 with enemies inside); jump kills 13%.

### 14.6 Storming `storm`, `stormStep`, `team`, `clearMan` (w1_house.js:111-147)
Non-crew infantry only. Teams: 3 (n>=8), 2 (n>=4), 1. Second gate used by the last team if its cost < first+26.
Per team, evaluated every 5 ticks:
```
ph0 stack beside the door (offset w/2+.6+.78*floor(k/2), alternating sides, .56 m off the wall)
    -> ph1 when >= 60% are there, or 4.5 s after the first. 70 s total timeout -> abandon
ph1 st0 kick: .8 (barred 2.3) * (1+.4r) s; st1 grenade if enemy inside, no friend in the entry room,
    door cooldown 3 s: wait 2.2 s; -> ph2
ph2 enter one per .46 s (wide .26); -> ph3 when all inside or 4 s after someone is in
ph3 clear: choose room with lowest route length + 14 (other floor) - 6 (enemy there) + 22 (another team has it; 4 if >1 enemy)
    enemy in the next room: grenade through the door, wait 2.1 s, then go; room is clear after .7 s without enemies
```
Abort outdoors: nobody inside and ((pinned and morale<40) or morale<28). Won: no enemy for 1.1 s and (>= 50% inside or 25 s elapsed) -> normal occupation. Enemies gone before entry -> walk in.
Defenders counter-storm: >=2 men inside, own men >= 1.25 enemy, morale > 38, mode auto, cooldown 3 s.

### 14.7 Visibility and damage indoors
- `apt(i,X,Z)`: a man in a house sees/shoots out, and is seen, only at his own 'win' slot with cos > .19, or while crossing a threshold.
- `seeIn(i,j)`: same room (|dfl|<2.2); hall/shell < 30 m; adjacent rooms if the line passes the .96 m door (+-.44); stairs: one on the stair (> .9 m up) and the other within 3.6 m of the stair head.
- `hhit` blast factor by relation of rooms: same 1.7; same floor in a hall .9; adjacent (kg>3 .8 | .28); same floor other (.35 | .03); directly above/below (.5 | .10); other (kg>10 .2 | 0); burst outside, man inside .10 (threshold 1); burst inside, man outside .12.
- `lobWin`: nearest window/open door of the target room on the thrower's side; success clamp(.95-.048d-.2 floor,.06,.92); failure lands .5-2.1 m outside the wall.
- `tossIn`: +-1.1 m scatter, T clamp(d/10,.45,1.3), fuse .55+.5r, confined to the room.

### 14.8 House events (houseStep every .5 s, w1_house.js:20-31)
Room ownership only if one side is alone. House side = the only side inside. Barred doors after 14 s of sole occupation; neutral after 3 s empty. Fire > .26: units leave (cooldown 14 s); > .55: each man 1.4% per check dies. Wall panel destroyed: entrance 'h' (w max 1.2, .8 panel; max 14 entrances) and nearby ground windows are lost.

---

## 15. Casualties, rout, victory

- `kill(j,i,by,how)` (w1_sim.js:242): how = m bullet, a arrow, c blast, x melee, f fire, t run over (t and a exist only in Sim). Fall: facing the shooter (<1.6 rad) 62% back(1) else side(2); from behind 70% forward(0) else 2.
- LMG, flamethrower, `ap` or AT gunner killed: the first living man with a rifle or pistol takes the weapon, full magazine, 3.5 s.
- Morale loss `54/n0*(c 1.25|x 1.2|f 1.8|1)*(1+.008 recent)*(bullet from > 1.9 rad off facing 1.35)*(officer near .75)`; `recent += 100/n0`.
- HQ first man dies: every friendly unit -9.
- `breakUnit` (w1_sim.js:247): crew weapon abandoned; path 170 m toward the home edge (z axis); friends within 60 m -3.5.
- `routStep` (w1_sim.js:249): leaves the map at |z|>585 or |x|>588; after 9 s morale +1.9/s (enemy > 120 m) else +.5; rally if > 16 s, morale > 30, enemy > 75 m, n/n0 > .28, fewer than 2 rallies; crew weapon is recovered.
- Victory `field()` every 1 s (w1_sim.js:311-316): point P: men (vehicle = 5, no aircraft, no guns except MG) within P.r; one side > 1.6 * other and > 5 for 20 s -> takes it. Attacker holding it uncontested (enemy men within r+20 <= half of attacker men) 60 s -> wins. Strength = sum cost*share alive (state ok only; vehicle .4+.6hp) / sum cost, without HQ and air; < .30 -> loses. Time limit: defender wins, or higher strength (draw within .04).

---

## 16. Animation state selection (w1_act.js) - read-only consumer of the sim

Clip set `wwi`. Order: death, throw, melee, posture transition, marching-fire aim, movement, firing, cheer, wave, officer binoculars, aim/reload, duck, flinch, idle/turn.

| Situation | Clip (stand / crouch / prone) | Timing |
|---|---|---|
| Death | dieX dieB dieT dieF dieK dieS, some `hurt` 1.3-42 s / cdieB cdieF / pdie | from t0; choice by fall and rnd |
| Go down / get up | down (.86 s) / up (.74 s) | from posture change |
| Throw | throw / cthrow | start offset .48 s; sword men reuse throw |
| Crawl / crouch move | crawl / cwalk, crun above 1.75 / - | cycle speed v / clip speed, clamp .4-1.55 |
| Upright move | walk, jog > 1.95, run > 3.05 (hysteresis .15), charge > 2.7, flee > 2 | |
| Marching fire | waim or whip, jhip > 1.95, rhip > 3.15; pistol swaim, sraim > 2.3 | upper body twist -1.1..1.4 rad, max 4.5 rad/s |
| Fire | rifle fire/cfire/pfire 1.35 s (semi-auto, AT .5); LMG/SMG auto/cauto/pauto .42 s; pistol sfire/kfire .8; hip hauto/hkauto .5, flame 1.15; rifle grenade rgren from 1.38 for .86 s | from the shot event |
| Aim | aim/caim/paim, saim/kaim, haim/hkaim, launcher rgren at 1.36 | |
| Reload | reload/creload/preload, cycle 3.2 s repeated to fit | |
| Hidden | cduck / pduck when dk>0 or sup>34 and not up | |
| Melee | thrust (hit .41), butt (hit .45), parry, parryB, guard | synchronised to `sw` |
| Crew | mg: mgF/mgG/mgL, on parapet mgS/mgSF/mgT; mortar moL/moI; gun gsit/gbr/gsh/moI; moving carry/gpush/gwalk | offsets w1_act.js:58-60 |

BARE list (no weapon drawn) w1_act.js:5. For the port, the sim must publish: st, t0, sta, stP, stT, v, wT, wa, dk, up, sup, tm, sw, mel, weapon class, last shot time, death info.

---

## 17. Army building, deployment, commander

- `fillW` (w1_sk.js:9): max 26 units a side; money shares inf/wpn/art/veh/air/hel: BAL .52 .16 .13 .11 .08; Cold War .41 .11 .11 .19 .08 .10; presets in PREW.
- `deployW` (w1_sk.js:13): width 460 (attacker) / 540; MG row first, 66% of squads (attacker 62%) in the front row, the rest 72 m behind, mortars 58 m, guns 112 m, howitzers 210 m, tanks at 40-92 m hidden from the enemy zone, HQ 64 m. Prefers own fire trenches.
- `WGen` (w1_ai.js:6-62), runs once per second per side. Modes prep / adv / hold / keep / back. Attacker preparation 14 s, meeting 20-35 s. Squads advance 44 m (enemy visible) or 62 m per bound to the best of 10 candidate points: `1.15*cover + .62*progress - .35 per friend within 15 m - .0016*lane deviation - .5 in wire`; houses score `1.25*worth*(enemy near 1 | .62)`. Assault within 42 m (sto 62) if own strength > 1.12 (hold 1.5; /1.35 for sto) * enemy and the enemy is suppressed > 26 (or 2:1). House raid needs 2.4:1, falling to 1.45 after 70 s. Second wave starts 75 s after the attack if the front is < 46 m ahead.
- The commander uses only public calls: `cmd, near, cv.pick, threat, nv.cost, gunTgt, pals, homeOf`. It can be ported after the sim without touching it.

---

## 18. One simulation for ancient formations and modern squads

### 18.1 What each family lacks

| Mechanic | Ancient (Sim) | Modern (WSim) | Unified requirement |
|---|---|---|---|
| Posture sta | always standing (kneel is only an animation) | 3 levels | column for everyone; formations stay 0; skirmishers may crouch |
| Exposure | formation factors (column 1.22, square 1.35, skirm .42, garrison .2) | posture, slot, trench | geometric: body capsules + cover boxes; drop the formation factors |
| Hit resolution | random man of the target unit, p by distance to the unit | random man, `odds*expo` | physical projectile, first body on the ray; formations are hit more because they are dense |
| Body collision | `press`: man .265 m, horse capsule .40 x .80, +.12 between enemies | none | one solver for all; needed so a cavalry or phalanx charge can push into a squad |
| Suppression | none (only morale from casualties, `he` 1.5, `cav` scare 2.2/s) | sup, hs | both accumulators for every unit; formations get their own response, see 18.3 |
| Melee | .15*at/df per swing 1.35-2.05 s, reach 1.95-3.5 | .34*.. per swing 1.15-1.75 s, reach 1.9-2.6 | one melee resolver with weapon reach and mass; per-unit skill calibrated to both curves |
| Morale per casualty | 100/n0*1.25 (blast 1.55), flank 1.45, rear 1.75 | 54/n0 | `c_doctrine` per unit type: 1.25 formation, .54 squad |
| Break level | 14 (garrison 5) | 13, or n<25% and < 30 | per type |
| General aura | 115 m, +.45/s | 70 m, +.6/s | per type |
| Vision | near list with LOS | conspicuousness, night, flares | the modern model for all; dense formation cn = 1 |
| Houses, trenches, cover slots, storming | forts as rectangles with `garrison` form; none of the rest | full | ancient infantry may use house entry and slots later; first version: formations treat houses as obstacles and enemies inside as reachable only by storming skirmishers |
| Cavalry, elephants, chariots, pikes | full | absent | modern units need the reactions below |
| Map | boxes, forts, terrain codes | + det heightmap, trenches, wire, craters | one map format; detail layers optional and empty on ancient maps |

### 18.2 Structure
```
SoldierCore (struct of arrays, all eras): position, velocity, yaw, posture, body class, health,
  weapon id, ammo, action state + timers, exposure, target, suppression duck, melee, collision, indoor state
UnitCore: side, order, morale, sup, hs, recent, near list, target, commander aura
Brain (one per unit, chosen by kind):
  FormationBrain  = Sim.layout/assign/shape/face/moveMen goals: writes desired slot position, yaw, fire permission
  SquadBrain      = WSim.plan/post/go/man/stay goals: writes goal, lane, slot, posture, duck, fire permission
  CrewBrain, VehicleBrain, AirBrain
Shared executors (run after brains): steering + collision, weapon cycle, projectile spawn, melee, thermal, damage, morale
```
Brains only write intents; executors are the only code that changes positions, health or morale. That is what allows any brain to meet any other.

### 18.3 Rules that must be invented for mixed fights (no source, tune freely)
1. Formation under modern fire: `hs > th` -> formation disorder rises (Sim `dis`), advance stops or it lies down only if the kind allows (post-1850); `pnd` -> morale bleed .95/s as in 6.3. Without this, formations walk through MG fire unaffected except by deaths.
2. Squad charged by cavalry: SquadBrain danger must include the approach of a charging mounted unit within ~60 m: stand, face, fire at will, no crawl. Prone men can be ridden over ('t' damage, now only from big animals and vehicles).
3. Melee trigger radius for squads (1.9-2.6) must be compared with enemy reach (pike 3.5, lance 3.4): engagement must start when EITHER side is in reach.
4. `threat`, `target`, `gunTgt` weights use modern classes: cavalry needs a weight (suggest like vehicle 1.5 when charging), big animals must be valid small-arms targets.
5. MG target score adds 26 for `mg` and subtracts by distance only; add density (men per frontage) so MGs prefer columns.
6. Shields/armour: `parr`, `pbul`, `def` become layered protection; do not multiply them again.
7. Ammunition: squads have unlimited rifle ammunition; ancient units have darts/pila/rounds counters. Mass targets (500 men) make unlimited ammunition decisive: add rounds per man or accept it.
8. Unit size: a 480-man formation vs a 9-man squad: `press1` applies the full v to the whole unit regardless of size. Divide by the affected share: v * min(1, 12/menWithin(8 m))-like, or keep suppression per local group of ~10 men.
9. Victory strength is cost weighted, which works across eras if costs are comparable; they are NOT between eras (UNKNOWN scale). Use men+vehicles share for the free-for-all.

### 18.4 Name collisions to resolve
`u.hs` (mounted / shock), `this.dh` (heading / death house), `this.mo` (gait) vs `k.mo` (mortar), `u.as` (storm / air state), `u.tw` and per-man `tw`, `h.B`, `u.low`, `st[]` strength array vs `this.st`. `slot` index means formation slot in Sim, layout index in WSim. In C# use distinct names from the start.

### 18.5 Why the two hit formulas cannot simply be merged
DERIVED at 100 m, standing target: musket .038, bow .056 (before parry), rifled musket .079, WWI rifle .019, HMG .041 per roll. The ancient number is "any man of a dense unit, incl. misses that hit a neighbour"; the modern one is "this one man". With physical projectiles the same dispersion gives both. Calibrate ancient weapons on dense formation targets, modern weapons on dispersed ones.

---

## 19. Converting 10 Hz rules to a 20 Hz tick

| Rule | 10 Hz value | 20 Hz |
|---|---|---|
| `recent *= .985` per tick | .985 | .99247 |
| duck roll per tick p (7.1) | clamp((sup-30)/70*c,0,.93) | 1-(1-p)^.5 |
| ancient volley start .055 / .6 per tick | | 1-(1-p)^.5 |
| tree burst .012 per 1.5 m sub-step | per distance | keep per metre: .008/m |
| missile tree .010 per <=1.6 m | per distance | per metre |
| `tick%5, %10, %17, %20, %25, (tick+i)%3, %4` | .5, 1, 1.7, 2, 2.5, .3, .4 s | schedule in seconds: 10, 20, 34, 40, 50, 6, 8 ticks |
| house fire 1.4% per .5 s, watch grenade 5% per 1 s, flames .12 per 1 s | | unchanged if the period in seconds is kept |
| smoothing `mt*.6+..*.4` per 1 s, ledger *.93 per 1 s | | unchanged |
| all `*DT` terms | | unchanged |
| speed lerps in `moveMen` (V += dv*.45, turn .36 rad per tick) | per tick | 1-(1-k)^.5; turn/2 |
Positions integrate `sp*DT`, stops at .28 m: fine at both rates.
Conversions of `(tick+i*7)%20` keep the staggering by man index.

---

## 20. Calibration targets for the physical model

### 20.1 Kill probability per roll vs a standing man in the open, acc 1, no suppression (DERIVED from 8)

| Weapon | rolls/trigger, c | 10 m | 25 m | 50 m | 100 m | 200 m | 300 m |
|---|---|---|---|---|---|---|---|
| rifle p.46 L140 q.022 | 1, 4.6 | .173 | .111 | .056 | .019 | .0063 | .0034 |
| sniper | 1, 6.5 | - | - | .145 | .062 | - | .025 |
| Lewis LMG | 3, 1.5 | - | - | .035 | .012 | .0045 | - |
| MP 18 | 2, .8 | .122 | .061 | .021 | - | - | - |
| HMG acc 1 | 5, 1.5 | - | - | .048 | .041 | .030 | .022 |
Multipliers to reproduce by geometry: crouch .56, prone .30, running .62; soldier exposed in a trench .14, ducked .015; behind sandbags .34/.05; window .26/.03.
Equivalent aim error for the rifle, target box .5 x 1.75 m with fill .7 (DERIVED, hand fit): sigma(d) = .49 m + .0169 d. Constant angular dispersion does not reproduce the curve: at short range the web game is far more inaccurate than a mechanical rifle.
Recommended: per weapon, store sigma at d = 5,10,25,50,100,150,200,300,400,600 and compute it in a headless C# calibration run by bisection against the formula above. Strays that hit neighbours will raise total losses: re-tune against 20.4.

### 20.2 Blast, standing man in the open (DERIVED)

| Shell | R kp kg | 1 m | 3 m | 5 m | 10 m | 15 m | suppression at 0 m |
|---|---|---|---|---|---|---|---|
| Mills grenade | 5.2 .60 .65 | .35 | .23 | .10 | 0 | 0 | 6 |
| Stokes mortar 4.8 kg | 6.2 .55 4.8 | .18 | .13 | .08 | 0 | 0 | 13.5 |
| 18-pdr HE | 8.5 .60 8.4 | .20 | .16 | .12 | .01 | 0 | 17 |
| 155 mm HE | 18 .80 43 | .28 | .26 | .23 | .17 | .10 | 34 |
Prone .42, crouch .75. Physical overpressure + fragments will be much deadlier for heavy shells: the factor .36 for kg > 3 is a balance choice. Same-era balance therefore needs either fewer lethal fragments or more dispersion for artillery.

### 20.3 Suppression sanity values (DERIVED)
One rifle trigger on a standing unit in the open: +2.6 sup; in cover +.86. One HMG burst: +20 in the open, +6.7 in cover, +4.8 in a trench. Decay 3.6/s in the open, 5.2/s in cover, +2 with an officer. Shock threshold at morale 80: 67.6; recovery at 20.3. Net of decay, a single HMG shocks an open squad in about 5 bursts (7-8 s); in good cover the gain per burst (6.7) is almost cancelled by decay (6.2 per 1.5 s), so one HMG alone practically never does.

### 20.4 Whole-battle baselines
Run WSim headless in the browser for each era with both AIs, seeds 1..N, and record per unit kind: kills, losses, time of break, battle length, winner. The Godot sim must match the per-kind kill/loss ratios. README describes Node test tools; Node is not installed on this machine, so use the browser. No baseline run was made for this spec.

---

## 21. Export plan (browser, no rewriting)

Start the game page once, then from the console / automation. `window.G` = game object (main.js:73), `G.view.W` = current map, `G.sim` = current sim. `_dev.js` provides `D.land(era,[natA,natB],mapName,armies,opts)` which builds a battle without UI (it replaces G.loop and hides the UI). Note: `D.step(t)` calls G.step() t/.05 times, and each call advances .1 s, so it runs 2t seconds.

| Data | Call | Shape | Rough size |
|---|---|---|---|
| Weapons | `import('./js/w1_arms.js')` -> ARM HG RG NW VEH AIR BURST | JSON objects | 100 KB |
| Disposable AT, missiles | `import('./js/w3_arms.js')` -> FST, MSL | JSON | 10 KB |
| Kinds, nations, costs | `import('./js/data.js')` -> KIND NAT ERA FAME (includes KIND8/10/11 with BUY applied) | JSON; drop functions | 300 KB (estimate) |
| Cover kinds | `import('./js/w1_cov.js')` -> KD | 18 rows | 2 KB |
| Shell ballistics for buildings | `import('./js/ruin.js')` -> PH, FT (PH is extended when w1_sim.js loads) | arrays | 10 KB |
| Map detail | `G.view.W.det0` Int16[2400*2400] cm; `dm0` u8[350*350]; `wg` u8[600*600] | binary | 11.5 MB raw per map (compresses well) |
| Terrain | `W.gc` u8[350*350] codes (4 m, origin -700); `W.sf.ch` f32[350*350]; coarse height `World.prototype.y.call(W,x,z)` sampled | binary | 1-2 MB |
| Trenches etc. | `W.tr[] {k,to,hw,dug,id,L,s,len}`, `W.jn[]`, `W.cr[]`, `W.sg[]`, `W.pb[]`, `W.wsg[]`, `W.wl[]`, `W.tk`, `W.K`, `W.bx[]` | JSON | 200 KB |
| Cover slots | after a WSim exists: `W.cov` arrays x z nx nz k up sd rm yy, `n0`; map rf to object ids | SoA | thousands to tens of thousands of rows |
| Room plans | `W.hs.map(h=>h.pn0)` with h {x z a w d h r k st by}; drop P.h, P.at, P.E | JSON | 5-20 KB per house |
| Nav grids | `W.nav.c[0..4]` f32[300*300]; `W.nav.main(k)` | binary | 1.8 MB raw |
| Deployment / army examples | `import('./js/skirm.js')` -> build(W,c), fill; `w1_sk.js` -> fillW, deployW | scenario JSON | small |
| Reference battles | `new G.sim.constructor(G.view.W, G.sim.sc, seed)`; loop `s.step()`, clear `s.ev` each tick; read units | CSV | small |
| Animation clips | via the asset spec; this file only gives clip names | - | - |

Cover slots, room plans and nav grids can also be regenerated in C#; exporting them is a fixture to test the C# code against. Room plans depend on `h.ops`, which only exists after the house meshes were built in the view.

## 22. Rewrite by hand in C#
All of sections 3-15: the squad brain, cover claiming, bounding, suppression, firing, grenades, crew weapons, blast, storming, room movement; A* and trench graph; WGen. Also LOS, terrain sampling and crater stamping (w1_land.js:42, 47, 66, 73) because they run during battle. About 1100 dense source lines in the seven files.

Suggested parallel layout: phase A (parallel, read-only): hash, vis per unit, brains per unit writing intents; phase B (single, ordered by unit id): cover claims, door queues, grenade cooldowns; phase C (parallel per man): movement, collision (Jacobi), aim; phase D: collect shots sorted by man id, projectiles parallel, hits sorted by (time, projectile id) and applied serially; phase E: blasts, morale.
RNG: the JS uses one sequential stream (mulberry32, sim.js:40), so results depend on iteration order. Use a counter-based generator hash(seed, tick, entity, purpose). Exact replay of JS battles is therefore not a goal; compare statistics.

## 23. Pitfalls
1. 10 Hz vs 20 Hz (section 19).
2. `around2` returns whole 4 m cells, not a circle; flamethrower, ground fire, napalm and area MG fire depend on it (9.5).
3. The covered branch of `expo` returns an absolute value; it skips posture, speed and most terrain factors.
4. Slot `step` and `win` have arc -1: full protection from every direction, even from behind and from above. A physical model removes this; trench and house defenders become weaker from the flanks and rear.
5. LOS uses the coarse terrain without trenches or craters; trench protection exists only in the formulas. With physical projectiles the 0.5 m detail layer must be used for collision, and men in a 1.95 m deep trench on a 1.02 m fire step must be placed vertically with care.
6. `press1` works on the whole squad; one trigger at one man suppresses all.
7. A dead thrower drops the live grenade; the throw window is t in [-.62, 0].
8. `up`, `dk`, `tm`, `st`, `sta` interact each tick; port `stay` in the exact order, then refactor.
9. `post` is called at order time and claims slots at the destination while the men are far away; other units see them as taken.
10. `indoor` compensates the countdown with `tm += DT` before calling `stay` (double decrement otherwise), w1_house.js:71.
11. O(U^2) loops (vis, threat, hot, officer aura, closeAT) and O(N) friend checks in `bombs` are fine at 52 units; at 10000 men in squads (~1000 units) use a unit grid and a LOS budget.
12. Vehicles and guns are looked up linearly per shell sub-step (w1_sim.js:282).
13. House rooms need openings from the renderer; without them every wall gets loopholes and layouts differ.
14. `reset()` truncates runtime slots to n0; a persistent object pool needs the same split of static and battle slots.
15. Water, bridges: men are only blocked when stepping from dry to wet code 4.

## 24. Two-side assumptions (must become N factions)
- `kills = [0,0]`, `kills[by.side]` (sim.js:23; w1_sim.js:242); `credit` objects.
- House state `n`, `cl`, `tot` sized 2 and `1-side` lookups (w1_house.js:10, 20-31, 37, 45, 49, 59-61, 68, 105-108, 124-140, 151, 166); room owner by comparing two counters.
- `plan` bad room test `B.n[1-u.side]` and house refusal `tot[1-u.side]` (w1_sim.js:36-37); storm-on-move test (w1_sim.js:72).
- Killers for environment deaths `{side: 1-u.side}` (w1_sim.js:307; w1_house.js:31, 79; ruin.js:87).
- `threat` default direction, `breakUnit`, `routStep`, `teamW` flee, `deployW`: home edge is north or south by the sign of `sides[].home` (w1_sim.js:30, 247, 251; w1_tow.js:28; w1_sk.js:13).
- Flares loop over [0,1] (w1_sim.js:96).
- `e.seen` is one timer per unit shared by all enemies: with several factions, one faction's sighting would reveal the unit to all. Needs seen[faction].
- `field()`: owner/defender `1-P.def`, power arrays of 2, winner 0/1/2 (w1_sim.js:311-316).
- AI: `st[1-side]`, `zones[1-side]`, `B.tot[1-side]` (w1_ai.js:7, 14, 20); schedule offsets `side ? 3 : 7`; seed `side*17+3`.
- Messages use `good: 1-u.side` throughout.
- skirm.js builds exactly two sides and two zones (skirm.js:50-57).
- Plain `e.side !== u.side` tests are safe for a free-for-all; replace with a relation table if alliances are wanted.

## 25. Not read or unsure
- `w1_dmg.js` (pierce, hitAP, hitHE, near_, burnHit, face_), `w1_air.js`, `w3_heli.js` bodies; only call sites were seen.
- `eras10.js` lines 47+, `eras11.js` lines 91+ (kind tables; exportable, so not transcribed).
- `ruinmat.js` material constants; `limber.js` team geometry.
- Weapon field `set` appears in the data (m08, szl); a search of all js files found no code that reads it.
- Costs across eras: whether they share one scale is unknown.
- All DERIVED numbers are hand arithmetic from the formulas, not measured in the running game.
