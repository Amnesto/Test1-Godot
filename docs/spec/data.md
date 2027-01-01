# Data subsystem spec: units, weapons, nations, eras

Port target: Godot 4.8 + C#. Source: `D:\Claude\Test1-main\game\js\`. References are `file:line` (`data:53` = `data.js` line 53).
Source lines are very long, so a line number locates a function, not a statement.

Confidence marks used below
- no mark = read in source
- (R) = inferred from reading several places, not proven by running
- (U) = unknown, not checked
- Counts were made by hand and by regex. The exporter in section 13 must assert them.

Nothing was executed in a browser for this spec. The exporter script in section 13 is untested.

---------------------------------------------------------------------

## 0. The short version

1. All tables are plain JS objects merged at import time. After import they are plain data, so **dump the resolved tables from the browser and never re-parse or re-derive the source**. The helper presets (`inf`, `SP`, `BOW`, `HA`...) have different numbers in each `erasN.js`.
2. Some tables are changed by *other* modules at import time or lazily at run time (section 1.3). Import `w1_sim.js` first and call `gof` for every gun, or the dump will be incomplete.
3. The data has two styles:
   - **before 1914**: abstract numbers per unit (`acc atk def parr pbul`), plus a real shell table for artillery only (`PH`). No bullet, arrow, sword or armour physics exists.
   - **1914 and later** (`ww:1`): weapon per man (`sq` -> `ARM`), guns with penetration in mm, vehicles with armour in mm, crew seats and component boxes. Small arms still have no calibre, mass or muzzle velocity.
4. So the "one physics model" needs a **hand-written physical layer** (section 14). The dump supplies ids, men, prices, morale, reloads, loadouts, armour in mm and shell mass. The old abstract numbers become calibration targets.

---------------------------------------------------------------------

## 1. Where the data lives and how it is merged

### 1.1 Files

| file | content | purity |
|---|---|---|
| data.js (62 lines) | Napoleonic base kinds, final merge, `kinds/inEra/nats` | pure |
| eras.js | KIND2/BUY2/NAT2/ERA/FAME: dis, tyw, syw | pure |
| eras2.js | KIND3...: em, hm, lm, in, bx | pure |
| eras3.js | MORE: 63 extra kinds for many eras, `more()` | pure |
| eras4.js | KIND4: bc, rs, bw; `rename()` | pure |
| eras5.js | KIND5: gp, rr, re | pure |
| eras6.js | KIND6: bz, ia and pt te jn ec nd qb bk fz gz uz | pure |
| eras7.js | KIND7: mi ic ep ao ru, VS7 | pure |
| eras8.js | KIND8: ww | imports w1_arms |
| eras9.js | KIND9: am, VS9 | pure |
| eras10.js | KIND10: w2 | imports w1_arms, w2_arms |
| eras11.js | KIND11: c6, c8 | imports w1/w2/w3_arms |
| guns.js | artillery override table `ARM`, `GUNS`, `SHOT`, `arm()` | pure |
| w1_arms.js | ARM BURST RG HG NW VEH AIR (final merged tables), `armOf`, `AAV`, `crewKd` | pure |
| w2_arms.js | GUN2 + the "2" tables | pure |
| w3_arms.js | GUN3 (merged into GUN2), MSL, FST, ALIAS, CREW3, SPF3 + the "3" tables | pure |
| ruin.js:7-13 | `PH` shell physics table | imports tac, core |
| ruinmat.js:4-14 | `WMAT` building material strengths | imports core |
| w1_box.js / air_box.js | `BOX` vehicle outlines, `AB` aircraft outlines (generated from models) | pure |
| w1_dmg.js | crew seats, component boxes, `LAY(k)`, `PN` | imports sim |
| w1_adm.js | `LAYA(k,D)` aircraft seats/vitals, `pltKd` | not checked (U) |
| w1_vsim.js:4-6 | `GP` (WWI vehicle guns, not exported), `gof` | imports sim |
| limber.js | `TW`, `TWW` horse teams, `towOf` | pure |
| dye.js | `DYE` recolour table, `redye` | needs canvas |
| skirm.js, w1_sk.js | army auto-fill, prices, deployment | imports maps, tac |
| wat.js | `SCEN` Waterloo scenario (contains functions) | pure |

### 1.2 Merge order (data:4-57). Order decides overwrites and list order

```
ERA  = ERA6, ERA5, em, hm, lm, ERA2, in, bx, ERA8, ERA10, ERA11      // display order
FAME = {FAME5, FAME2, FAME3}; then for 4,6,7,8,9,10,11: prepend and sort by y
KIND = Napoleonic base (data:5-36) + BUY{n,cost,tip}
       nat = first letter: f->fr, p->pr, everything else->gb          // data:42
for 2,3,4,5,6,7,9:  KIND[k] = {...K[k], n,cost,tip (if in BUY), nat: k.slice(0,2)}
NAT  = base + NAT5, NAT2, NAT3, NAT4, NAT6, NAT7, NAT9; then VS7, VS9 into NAT[k].vs
NAT.es gets 'es_cana'; rename(NAT); more(KIND,NAT); arm(KIND)
for 8,10,11: same merge, AFTER arm(), so guns.js never touches ww/w2/cw units
KIND.kg_lite = {...br_line, model:'br_rifle', label:'德意志军团轻步兵'}
```

- `rename()` (eras4): NAT.bx becomes name `英军（1879）`, short `英国（1879）`.
- `more()` (eras3:84-87): inserts each MORE kind after `AFTER[k]`, else after the last kind of the same `cls`. It also patches `ge_cav`, `br_line`, `cr_kn`, `bx_high`, `fb_musk`, `fb_pike` name lists and `KIND.cr_kn.label='圣殿骑士'`.
- `arm()` (guns:42-43): `Object.assign(KIND[k], ARM[k])`; adds `am:{ball:1}` and a default `shot` text; deletes `shell`; sets `ns=1` on `bw_ fz_ gz_ uz_` kinds except `uz_vol`, `uz_art` and generals.
- Weapon tables: `w1_arms:60` assigns ARM2, ARM3 (etc.) into ARM. `w3_arms:47` merges GUN3 into GUN2. No duplicate key was found among the three ARM sets.

### 1.3 Tables that other modules change (easy to miss)

| table | changed by | effect |
|---|---|---|
| `VEH[k].crew` | w1_dmg:41 at import | replaced by the number of seats in the crew layout |
| `PH` | w1_sim:7 at import | gains one entry per ww/w2/cw kind that has `ph` |
| `GUN2[g].kg/.R/.kp` | `gof()` w1_vsim:6, **lazily on first use** | copied from `he`, or `[.3,1.3,.35]` when `he` is 0 |
| `ARM[k].key` | w1_arms:61 | own key |
| `VEH[k].w[i].cal/.he/.ap` | w2_arms:100, w3_arms:111 | copied from the gun table; `ap` is a shared array reference |
| `KIND[k].range`, `.ph`, `.cw`, `.hand` | eras8:97, eras10:126, eras11:148 | see section 5.7 |
| textures and vertex colours | `redye` at load (gfx:17) | the raw `units/*.json` are **not** final colours |

---------------------------------------------------------------------

## 2. Eras

Keys in display order. "kinds" = purchasable kinds available in that era. One general per nation is extra.

| key | name | years | nations: key(count) | kinds |
|---|---|---|---|---|
| bz | 青铜时代 | 约前1600–前1000 | eg(7) ht(5) my(6) yi(6) zw(5) | 29 |
| ia | 亚述与春秋 | 前900–前480 | nv(7) el(6) bb(8) ji(6) cu(6) gw(6) qi(6) | 45 |
| gp | 城邦与战国 | 前500–前221 | gk(5) gs(6) gt(5) mk(5) pe(7) gm(7) qn(6) zo(6) gc(7) gv(6) gq(7) xn(4) | 71 |
| rr | 罗马争霸 | 前300–前146 | ro(6) ca(7) se(9) ga(6) mk(4) rc(7) rh(7) | 46 |
| re | 罗马帝国 | 前133–280 | ri(7) pa(4) de(5) ha(5) xn(4) ga(5) rw(7) rl(7) rd(7) | 51 |
| em | 中世纪早期 | 500–1066 | mf(5) um(6) vk(5) ag(4) nm(4) eb(6) tg(6) et(5) | 41 |
| hm | 十字军与蒙古 | 1071–1291 | cr(6) ay(5) mo(5) sg(6) hj(6) hk(5) | 33 |
| lm | 百年战争 | 1337–1453 | en(5) fq(6) ot(6) mg(7) mo(4) lt(6) lv(6) | 40 |
| dis | 大航海 | 1492–1600 | es(10) fv(8) az(5) pt(7) te(8) jn(7) mi(9) ic(7) | 61 |
| tyw | 三十年战争 | 1618–1648 | sw(6) hr(6) sp(5) fb(6) ec(7) nd(6) pl(7) tq(6) tm(7) | 56 |
| syw | 七年战争 | 1740–1763 | px(8) au(8) fk(8) ge(7) sr(8) ss(8) | 47 |
| nap | 拿破仑战争 | 1792–1815 | fr(12) gb(12) pr(9) ep(10) ao(11) ru(11) am(10) no(9) ni(9) | 93 |
| in | 线膛枪时代 | 1853–1871 | us(5) cs(5) pk(7) fi(8) ah(6) bc(8) rs(7) qb(8) bk(7) | 61 |
| bx | 帝国黄昏 | 1879–1900 | bx(7) zu(3) qg(7) jp(5) bw(9) fz(8) gz(9) uz(7) | 55 |
| ww | 第一次世界大战 | 1914–1918 | wb(12) wf(13) wd(14) wu(13) wi(13) wr(12) wa(12) | 89 |
| w2 | 第二次世界大战 | 1937–1945 | xb(20) xf(19) xd(24) xu(19) xi(18) xr(24) xj(21) xc(21) | 166 |
| c6 | 冷战 · 60 年代 | 1961–1973 | va(20) vb(19) vr(23) vc(19) vn(20) | 101 |
| c8 | 冷战 · 80 年代 | 1981–1989 | za(22) zb(19) zr(24) zc(25) | 90 |
| m0 | 21 世纪初 · 2000 年代 | 2001–2010 | ua(25) ub(18) ur(22) uc(22) | 87 |
| m2 | 2020 年代 | 2020–2026 | ya(28) yb(17) yr(23) yc(23) yk(23) yp(21) | 135 |

- The Godot database contains 20 eras, 140 nations and 1,527 kind records. The nation rosters include 1,384 distinct purchasable entries.
- The optional `fullReach` flag in `phys/melee.json` uses the weapon's `r` for the opening mounted charge. Only `kopiaC` opts in. After the lance strike the rider returns to the normal 2.7 m engagement threshold. Legacy lancers retain their 3.4 m charge threshold.
- The original web dataset had 18 eras, 103 nations and 981 distinct purchasable kinds. Cross-check by regex: BUY entries 473 (old) + 63 (MORE) + 89 (ww) + 166 (w2) + 191 (cw) = 982, which includes `nl_line` (priced but in no nation list).
- Plus 103 generals and `kg_lite` = about 1086 KIND keys. `nl_line` and `kg_lite` are used only by the Waterloo scenario.
- A nation may belong to two eras (`NAT.era` is then an array, first item = home era): `mk` [gp,rr], `ga` [rr,re], `xn` [re,gp], `mo` [hm,lm]. **A faction is therefore the pair (nation, era).** `KIND.eras` filters its kinds.
- Per-era counts can be lower against a given foe because of `vs`/`not`.

Nation short names by key

| era group | key = short name |
|---|---|
| bz ia | eg 埃及, ht 赫梯, my 迈锡尼, yi 商朝, zw 周, nv 亚述, el 埃兰, ji 晋国, cu 楚国 |
| gp rr re | gk 希腊, mk 马其顿, pe 波斯, qn 秦国, zo 赵国, xn 匈奴, ro 罗马, ca 迦太基, se 塞琉古, ga 高卢, ri 罗马, pa 安息, de 日耳曼, ha 汉朝 |
| em hm lm | mf 法兰克, um 阿拉伯, vk 维京, ag 撒克逊, nm 诺曼, tg 唐朝, cr 十字军, ay 埃及, mo 蒙古, sg 南宋, en 英格兰, fq 法兰西, ot 奥斯曼, mg 明朝 |
| dis tyw syw | es 西班牙, fv 法兰西, az 阿兹特克, pt 葡萄牙, te 英国, jn 日本, mi 明朝, ic 印加, sw 瑞典, hr 帝国, sp 西班牙, fb 法国, ec 英国, nd 荷兰, px 普鲁士, au 奥地利, fk 法国, ge 英国 |
| nap in bx | fr 法国, gb 英国, pr 普鲁士, ep 西班牙, ao 奥地利, ru 俄国, am 美国, us 联邦, cs 邦联, pk 普鲁士, fi 法国, ah 奥地利, bc 英国, rs 俄国, qb 清朝, bk 幕末日本, bx 英国（1879）, zu 祖鲁, qg 清朝, jp 日本, bw 英国（1899）, fz 法国, gz 德国, uz 美国 |
| ww w2 c6 c8 | wb/xb/vb/zb 英国, wf/xf 法国, wd/xd 德国, wu/xu/va/za 美国, wi/xi 意大利, wr 俄国, xr/vr/zr 苏联, wa 奥匈, xj 日本, xc/vc/zc 中国, vn 越南 |

`short` is not unique (four different 埃及/罗马/英国...). In a cross-era UI show the era name too.

Unit density differs a lot between styles, which matters for cross-era battles

| | pre-1914 | ww | w2 / c6 / c8 |
|---|---|---|---|
| infantry unit | about 70-160 men (one battalion figure) | squad of about 8-13 | squad of about 2-13 |
| cavalry | 42-60 | none | none |
| elephants / chariots | `n` counts animals or vehicles (eg_ch 10), riders are part of the model | none | none |
| artillery | 4 guns, 24 men | 1 gun, 5-6 men | 1 gun, 4-6 men |
| cost range | 315-1480, mean 695 | 200-1250, mean 552 | up to at least 1900 (za_m1) |

---------------------------------------------------------------------

## 3. NAT, ERA, FAME

### 3.1 `NAT[key]`

| field | type | meaning |
|---|---|---|
| era | string or string[] | era keys; first = home |
| name, short | string | long and short Chinese name |
| css, css2 | "#rrggbb" | panel colour, darker variant |
| rgb | [r,g,b] 0..1 | marker/flag tint (may exceed nothing, always <=1 in files read) |
| gen | [genKind, name1, name2] | general's kind key, default commander, and the name used for the second side in a mirror match |
| kinds | string[] | purchasable kinds in shop order. **Order matters** (UI and tie-breaks) |
| names | {kind: string[]} | unit designations handed out in order; already expanded arrays after import |
| mix | [inf,cav,art] | default auto-fill weights. ww nations have 4 numbers, not used by `fillW` (R) |
| mixE | {era: mix} | per-era override |
| vs | {foeNation: name} | commander name against one foe |
| melee | 1 | nation without real firepower. No reader found in the land code searched |
| col | 1 | attacks in columns (fr, pr) |
| ww, w2, cw | 1 / 1 / 6 or 8 | which rule set and auto-filler |

### 3.2 `ERA[key]`
`name`, `yr` (string), `tip` (string shown under the map), `ww`, `w2`, `cw` flags. (`syw`, `nap`... have none of the flags.)

### 3.3 `FAME[era][]` historical battles (127 in total)
Counts: bz3 ia4 gp6 rr5 re5 em4 hm3 lm4 dis15 tyw8 syw2 nap13 in11 bx5 ww12 w2 14 c6 7 c8 6.

| field | type | meaning |
|---|---|---|
| n | string | battle name, unique within era, also used to find the map (`lid(w)`, maps1.js) |
| y | int | year, negative = BC |
| nat | [me, foe] | nation keys |
| field | string | legacy terrain template name, unused by skirmish (R) |
| g | [string,string] | commander names |
| me | 0/1 | which side starts south |
| rule | 'hold' or '' / missing | hold = attack/defence, else meeting engagement |
| att | 'me' / 'foe' | who attacks when rule = hold |
| no | string[] | kinds excluded from auto-fill |
| add | [{kind:n},{kind:n}] | kinds that must be in the army (counted against funds) |
| wx | 'sun','clear','dull','mist' | weather |
| ax | number | attacker funds multiplier, only applied with rule hold |
| fg | [..] | flag override per side |
| sn | [..] | side name override |
| hs | [{inf:[],cav:[],art:[],kindKey:[]}, {...}] | unit designations for the day |
| land, hyp | 1 / 1 or 2 | hyp = hypothetical battle; no reader of `hyp` found. `land` consumer not checked (U) |

### 3.4 `SCEN` (wat.js:55-71)
Waterloo. Data parts: `id title date time farm cross sides[{name,cmd,home,units}]`.
Unit row = `[kind, name, men, x, z, dir, formation, inFarm 0/1, {g,G,job,dep,cx,at...}]`.
**Functions inside: `mud(t)`, `clock`, `next(t)`, `run(s)`, `hist(o,s)`.** Port those by hand, dump only `sides`, `farm`, `cross`, `time`.

---------------------------------------------------------------------

## 4. Model and animation-set resolution

```
modelOf(k)  = KIND[k].model || k                              view:19   -> units/<modelOf>.json
vehicles    = no units file; the hull is procedural; crew model = crewKd(k, KIND[k].vh)
              crewKd(k,vh): vh=='car' -> 'xb_rif'; vh=='s251' -> 'xd_rif';
                            vh in AAV or nation wi/wa -> <nat>_crw; else <nat>_tnk      w1_arms:65
aircraft    = no units file; pilot model = pltKd(k, AIR[ac])                            w1_adm:9
              nat starts 'w' or xf/xi -> ww_plt; xc -> xu_plt; other x -> <nat>_plt;
              jet and not vc/vn -> <nat>_jet; else <nat>_plt
guns before 1914 = units/<KIND.gun>.json (2 bones, no texture)
guns ww+    = KIND.gun is a key of the procedural gun builders (w1_gun/w2_gun/w3_gun), no units file
limbers     = units/lm_*.json, via limber.js teamKit()
setOf(k)    = kind key matches ^(w[abdfiruw]|x[bfduirjc]|v[abrcn]|z[abrc])_  -> 'wwi'
              else GUNS has k -> 'gun'
              else KIND[k].set || (cls cav or gen -> 'cav' : 'inf')                      view:19
```

- `setOf` and `modelOf` are **not exported** from view.js. The exporter repeats the rule above.
- `set` values seen: inf cav gun wwi | pik swd lan spr axe bow hbw leg jav hjv hgn rif slg | chariots che chh chm cht chq chn chs chc | elephants elj elt. Files `anim-<set>.json/.bin`; `drv` and `lim` live in the `tow` file.
- `look` (only `nl_line:2`): colour variant index passed to the shader as `look + rnd`. Cosmetic.
- 845 files in `game/units/`, 599 MB. Not all are KIND keys: 40 `lm_*` limbers, about 30 `*_gun`, horse/driver files `dh_*`, `rw_*`, sailors `sm_*`, `ww_plt`, `ww_noff`, `re/rn...` guns.
- File layout: `[meta, base64 buffer, base64 colour webp?, base64 normal webp?]` (gfx:16-17). meta: `name, bones, lods[{tris,verts,idx32,V,N,U,J,W,C,I}]`, optional `sk` (skin tone rgb), `dye {c,t,cb,tb}` (cloth and trim colour variants), `rod`. Riders and beasts are one mesh with a merged skeleton (fr_cuir 45 bones, eg_ch 94, se_ele 138). Details belong to the asset spec.

---------------------------------------------------------------------

## 5. KIND field dictionary

"Used by" lists the code that reads the field. Defaults are what the consumer does when the field is missing.

### 5.1 Common to all eras

| field | type / unit | meaning | default |
|---|---|---|---|
| cls | inf cav art gen veh air | class. veh, air only ww+. cav only pre-1914 | required |
| label | string | generic name | required |
| shop | string | shop name when it differs (br_grey only) | label |
| cd | string | 4-5 character card name (w2, cw) | derived |
| an | string | aircraft display name override (za_ch, za_b52, zr_mi8) | AIR.n |
| n | int men | nominal strength at size 1. Animals or chariots for `big`; aircraft per flight; 1 for veh | generals: none |
| cost | int | price in funds, independent of army size | generals: none |
| tip | string | one-line hint | |
| nat | nation key | owner. Not always the key prefix: br_ nl_ kg_ -> gb, fl_ -> fr | |
| model, set, look, gun | see section 4 | | |
| ranks | int | ranks in line. >4 ranks: 1.22x easier to hit by fire | ww+: 1 |
| range | m | max firing range. 0 = melee only (except `pil`) | |
| reload | s | time between shots (see tm logic in sim) | |
| acc | multiplier | hit chance multiplier; divides gun dispersion | 1 |
| atk, def | number | melee attack and defence, `p = .15*atk/def` per blow | |
| mor | 0..~120 | start and maximum morale. Seen 58 to 130 | |
| spd | multiplier | march speed (pre-1914). >1.1 also gives 1.25x infantry charge shock | 1 |
| w | number | auto-fill weight | see 9.4 |
| wv | {foe: weight} | weight against one foe | |
| vs | string or string[] | available only against these foes | |
| not | string or string[] | not available against these foes | |
| eras | string[] | available only in these eras (multi-era nations) | |
| noflag | 1 | no colour bearer / music | |

### 5.2 Pre-1914 infantry and cavalry

| field | meaning and exact use | carriers / values |
|---|---|---|
| proj | projectile: missing = bullet, `arrow` `bolt` `jav` `stone` `bola`. Selects hit curve, sound, flight speed (sim:20: bolt 62, jav 21, stone 38, bola 19 m/s; arrow speed is set elsewhere) | |
| pen | armour exponent for `proj` weapons: hit is multiplied by `parr^pen`. **Lower = better penetration** | XB .8, longbow .5, javelin .55; default 1 |
| parr | target's multiplier against arrows/bolts/javelins (smaller = better protected) | .3 to .85; default 1 |
| pbul | target's multiplier against bullets (plate armour) | es_lance .8, fv_gend .76, hr_cuir .78, hr_arqb .88, fb_gend .82, pt_lan .8, te_demi .84 |
| fd | number of front ranks that may fire | default 2, horse archers 4 |
| bolt | 1 = crossbow animation (act.js only) | |
| skirm | 1 = skirmisher; 2 = may open order, not treated as skirmisher in deployment/fill | |
| nosq | 1 = no bayonet: cannot form square, 1.15x cavalry shock unless spear | |
| pike | pike block: reach 3.5 m, square of 4 ranks, frontal cavalry attack x.3 | |
| sar | sarissa (6 m pike): frontal melee against it x.80 rising slowly; atk 1.38 at distance | mk_pha mk_cha se_pha se_arg |
| spear | spear wall: reach 2.25 m, frontal cavalry attack x.5 when standing | |
| wall | shield wall in standing line: arrows x.42 (javelins x.68) from the front, def x1.22 | |
| shd | carries a shield: when pinned by pila def x.88; x.8 against pikes | |
| steel | anti-pike swordsmen: x1.3 against pikes | es_sword es_zwei fv_halb pt_rod jn_noda |
| acav | anti-horse weapon: cavalry shock x.6, atk x1.55 against horsemen | e.g. vk_axe tg_modao en_bill |
| fury | first charge: shock x1.25, atk x1.55 instead of 1.35 | ga_sw ga_nak de_fra de_clu de_ret zw_hub cu_man |
| stake | plants stakes after 16 s standing in line | en_long te_bow |
| lance | reach 3.4 m while charging, atk x2.1 instead of 1.5, shock x1.3 | |
| jn | javelins (darts) per man, then melee only | about 6-7 |
| pil | number of heavy javelin volleys before drawing swords | ro_has 2, ro_all 1, ri_leg 2... |
| dryT | message when the darts run out | |
| walk | general on foot | |
| cav + range | = horse archer, kites automatically | |

### 5.3 Elephants and chariots (big.js:2)

| field | meaning |
|---|---|
| big | 'ele' or 'ch' |
| hp | hits per animal/vehicle; start value x(.85..1.15). Damage per hit: 1, bullet 1.5, canister kills, elephant tusk 3.4, javelin 1.6 (big:13-14) |
| crew | melee strength of the crew: stab chance = crew/def every 1.1-1.9 s |
| nsh | missiles per volley (default 1) |
| rel | s from raising the weapon to release (matches the animation) |
| scy | scythed chariot: wider hit zone, wears itself out |
| chis | driver can kill a mad elephant (ca_ele) |

### 5.4 Pre-1914 artillery (guns.js:1-5)

| field | unit | meaning | default |
|---|---|---|---|
| gun | file key | gun model | |
| am | {ball,shell,shr,he: share} | ammunition mix, sums to 1 | {ball:1} |
| can | m | below this range fire canister; 0 = none | 175 |
| R | m | burst radius | 4.6 |
| kp | 0..1 | kill chance at the centre | .36 |
| nb | count | shrapnel balls. >150 = long narrow cone | |
| fe | m | airburst range error | 12 |
| tf, dud | 0..1 | time-fuze failure, dud share | 0 |
| pen_ | energy | extra "energy" of solid shot | 7 |
| sm | 1 | small gun: 14 canister pellets instead of 40, less smoke | |
| mg | 1 | machine gun (Gatling, mitrailleuse, Maxim) | |
| near, lob, bl | m,1,1 | minimum range, indirect fire, breechloader | |
| ns | 1 | smokeless powder. In ww+ it is a fraction .6-1.1 (flash/smoke amount) | |
| rc | 0..1 | recoil amplitude | |
| shot | string | ammunition text | |

### 5.5 ww+ infantry and generals

| field | meaning |
|---|---|
| ww, w2, cw | 1, 1, 6 or 8. `w2` units also carry `ww:1`; cw units carry all three |
| sq | weapon key per man (length = n). Weapon of man j = `ARM[sq[j % sq.length]]` |
| arm | weapon of gun crews etc. when no `sq` ('pst') |
| gr | hand grenades per man (men with LMG or launcher carry 1) |
| rg | number of rifle grenadiers = the **last** rg men, if their weapon type is rif or kn |
| fst | disposable AT launchers per squad (type from FST by nation) |
| sto | assault squad: closes to 55 m, throws grenades, 4 AT hand mines (`vt`) |
| snp, foeV, aam | sniper team, AT team, MANPADS team |
| hill | faster on slopes and rough ground |
| plate | multiplier on incoming bullet hits (xr_sap .72) |
| run | multiplier on movement speed |

### 5.6 ww+ guns and mortars

| field | unit | meaning |
|---|---|---|
| mg | 1 | heavy MG |
| su | - | suppression strength |
| nb | count | hit rolls per burst (MG) |
| snd | key | sound and burst pattern (BURST) |
| ap | mm | MG armour penetration, times exp(-d/900) |
| mo | 1 | mortar |
| kg | kg | **shell weight** |
| cal | m | calibre in metres (in GUN2/VEH `cal` is mm!) |
| W | kg | **HE filler** ("装药, 折算成高爆药"): it becomes `ph[3]`; not read anywhere else in the files searched |
| R, kp | m, 0..1 | blast radius and centre kill chance |
| q | GUN2 key | which gun |
| pen | [mm, D m] or null | penetration = mm*exp(-d/D) |
| ht | mm | HEAT penetration, no distance loss |
| at, aa, rl | 1 | anti-tank gun, dual-purpose (xd_88), recoilless |
| msl, mn | key, count | missile and missiles carried |
| hand | 1 | light weapon carried by hand (derived: msl, rl or rk) |
| rk | count | rockets per salvo |
| aag, fa | 1, {g,b,r,p,d,l,c,n,sh,ca} | light AA gun and its fire data. g = name; other keys as in VEH.aa |
| ags, cn | 1, mm | automatic grenade launcher, autocannon calibre |
| nb_, fe | | in eras8 guns `nb_:300, fe:.6`: no reader found. Ignore |

### 5.7 ww+ vehicles and aircraft; derived fields

| field | meaning |
|---|---|
| vh | VEH key; `pair` = alternate vehicle used for every second unit (mk5/mk5f, ft/ftm) |
| slow | speed factor (wd_a7v .9); `cap` 1 = captured vehicle, painted with German markings (w1_view) |
| ac | AIR key; `hel` 1 = helicopter; `aan` = MANPADS rounds, default 5 (w3_msl:34) |

Derived at import, keep the dumped value
```
ph    = [kg, cal, v, W, 1]   v = mortar 80 (ww) / 90 (w2, cw); howitzer 300 / 320; direct 500 / 620
        eras8 derives a missing cal from kg by a lookup (eras8:97)
range = veh: max range over VEH.w; w2 squads with 'flm': >=400;
        cw squads: max ARM.r of their weapons, counting only r<=520 unless snp or foeV
cw    = 8 for z*, else 6;  hand = 1 for msl/rl/rk guns
```
**`v` in `ph` is a class constant, not a real muzzle velocity.** Replace it for ww+ artillery.

---------------------------------------------------------------------

## 6. Shell physics that already exists: `PH` (ruin:7-13)

`[shell kg, calibre m, muzzle m/s, filler kg HE-equivalent, 1 = elongated]`. A kind that is not listed uses S6.

```
S12 [6.0,.118,430,.10]  S9 [4.1,.103,425,.07]  S8 [4.0,.102,425,.07]  S6 [2.75,.090,430,.05]  S4 [1.95,.081,430,.04]
S12: fr pr px au fk ge ao ru us cs rs am _art     S9: br_art bc_art    S8: ep_art   S4: ep_art4
S6 : am_art6 fr_art6 br_art6 pr_art6 ao_art6      am_big [10.9,.142,450,0]
sw_art[1.5,.075,380,0] hr_art[10.9,.145,390,0] es_art[3.8,.105,360,0] fv_art[4.0,.105,380,0] sp_art[4.6,.110,390,0]
fb_art[4.2,.105,400,0] mg_art[2.6,.100,200,0] pt_art[3.8,.105,360,0] te_art[4.0,.105,370,0] ec_art[4.0,.105,380,0]
nd_art[4.4,.108,390,0] fq_art[3.8,.105,370,0] ot_art[5.0,.115,360,0] mi_art[.6,.048,300,0] mi_big[4.1,.090,320,0]
qb_art[3.4,.098,320,0] qb_tq[.055,.022,400,0] bk_art[2.9,.090,370,0] ru_ein[7.2,.120,340,.20]
elongated: pk_art[4.3,.0785,340,.10] fi_art[4.0,.0865,325,.10] ah_art[3.6,.081,335,.09] bx_art[4.1,.076,425,.11]
 qg_art[4.3,.075,430,.10] jp_art[3.5,.075,385,.09] uz_art[6.0,.081,510,.10] bw_art[6.4,.076,480,0]
 bw_how[22.7,.127,240,4.5] fz_art[5.4,.075,550,.80] fz_how[18.3,.120,285,4.2] gz_art[6.8,.077,465,.45] gz_how[15.7,.105,300,2.0]
```

- The original uses PH only against buildings. Flight against troops uses a fixed 240 m/s (direct) or `clamp(sqrt(9.4 d),30,95)` (lob) (sim:277 ff).
- Drag model used there (ruin:17): `v = v0*exp(-d/L)`, `L = 2m/(1.225*A*Cd)`, `Cd` = .38 elongated, .8 ball.
- Penetration model (ruin:15): Poncelet, `depth = m/(2*A*a*b) * ln(1+b*v^2)` with `WMAT[mat] {a Pa, b s2/m2, t m, bl m/kg^(1/3), ...}` for brick, stone, ashlar, frame, clay, wood, log, reed, cloth, earth (ruinmat:4-14).
- This is the seed of the "one physics model". Reuse the formulas and constants, extended with a hardness term for metal armour.

guns.js `ARM` (rename to `GunOverride` in C#) is already merged into KIND, so dump it only for reference.

---------------------------------------------------------------------

## 7. ww+ weapon tables

### 7.1 `ARM` small arms (108 keys: 23 ww, 45 w2, 40 cw)

| field | unit | meaning |
|---|---|---|
| key, n | string | own key, Chinese name |
| t | rif lmg smg pst flm kn atl | type. `kn` = grenade launcher/pistol type, `atl` = launcher |
| r | m | effective range |
| c | s | time between trigger pulls (bursts) |
| mag, ml | count, s | trigger pulls per magazine, reload time |
| nb | count | hit rolls per trigger pull |
| p, L, q | -, m, - | hit curve `q + p*exp(-d/L)` |
| sp | - | suppression per trigger pull |
| mv | 0..1 | accuracy when firing on the move; missing = cannot |
| set | s | setup time |
| jam | 0..1 | jam chance |
| ap, dm | mm, - | bullet penetration (AT rifles), vehicle damage |
| sn | 1 | sniper rifle |
| heat, v, kg, R, sd, arc | mm, m/s, kg, m, rad, 1 | launchers: HEAT penetration, speed, warhead mass, blast radius, dispersion, lobbed |
| msl, aam | key, 1 | guided missile launcher |
| snd | key | sound and burst pattern |

Actual hit chance per roll (w1_sim:212):
`(q + p*exp(-d/L)) * (.045 + .44*exp(-d/38)) * exposure * (1-min(.75,sup*.0075)) * moving * acc * (prone 1.08) * plate`
The second factor means real hit rates are roughly 0.5x near and 0.05x far of the listed `p`.
Exposure: standing 1, crouching .56, prone .30, then cover (w1_sim:213).

Keys
- ww: smle leb ber g98 k98 m17 m03 car mos m95 snp atr lew cha m08 bar mad szl mp18 vil sho pst flm
- w2: no4 bren sten tho piat boys mor2 m36 fm24 ma38 kar mg34 mg42 mp40 stg g43 pzs gar crb br2 m19 baz c91 bd30 mab sol brx mn dp pps svt ptr mr50 ari t96 t100 t97 t89 zz hy zb hjg c96 dao t27
- cw: m16 m162 m203 m79 m60 m249 m40 m24 drg stn slr stl l7 l85 l86 l96 cg blp jvl akm aks ak74 a74s a74g rpk rpk7 rpd pkm svd sks rpg2 rpg7 sa7 igl t56 t81 t81l t69r hn5 mor51

**Missing for physics: bullet mass, calibre, muzzle velocity, drag, core hardness for every non-launcher weapon.**

### 7.2 Small tables
- `BURST[snd] = [rounds, interval s]`: cosmetic (flash, sound). Default [1,1].
- `NW[nationPrefix] -> key` into `RG` (rifle grenade) and `HG` (hand grenade): wb gb, wf fr, wd de, wu us, wi it, wr ru, wa ah, xb gb2 ... za us8 (w1_arms:30, w2_arms:30, w3_arms:35).
- `RG`: `n, r[min,max] m, c s, R m, k kill, s dispersion, m rounds per man`.
- `HG`: `n, s model, r throw m, R m, k, vt{n,s,r,pen}` (`vt` = anti-tank grenade, pen mm).
- `FST`: `n, heat mm, v, kg, R, sd, r, s` or 0.
- `ALIAS`: gun shape alias (t69r->rpg7, hn5->sa7, jvl->blp, mor51->mor2).

### 7.3 `GUN2` cannon (33 w2 + 26 cw keys)
`n, cal mm, ap [mm, D m], he [shell kg, R m, kill] | 0, v m/s, ht mm`. `D >= 1e9` = HEAT-type, no loss with range. Extra `kg R kp` appear after `gof`.
WWI vehicle guns are only in the unexported `GP` (w1_vsim:4), keyed by calibre:
`57:{ap:28,kg:2.7,R:4.2,kp:.6,v:400} 37:{ap:13,kg:.56,R:2.3,kp:.45,v:367} 75:{ap:20,kg:5.5,R:7,kp:.75,v:200}` (here `ap` is a plain number).

Penetration test (w1_vsim:10): `P(pierce) = clamp((mm*exp(-d/D)/(armour*1.03) - .82)/.42, 0, 1)`. HEAT uses `ah` if present, else `arm`.

### 7.4 `VEH` (98 keys: 10 ww, 45 w2, 43 cw; every key has a `BOX`)

| field | unit | meaning |
|---|---|---|
| len wid hgt | m | size |
| arm | mm [front, side, rear] | ww: plate thickness (R). w2+: thickness including slope. cw: against kinetic rounds |
| ah | mm [f,s,r] | against HEAT (composite, reactive armour) |
| v, vr | m/s | road, rough ground |
| tr | m | trench it can cross |
| turn | rad/s | hull turn rate |
| hp, crew, wt | -, men, t | hp legacy; crew = seat count after w1_dmg |
| trk whl ht | 1 | tracked, wheeled, half-track |
| brk | factor | breakdown chance factor |
| cap, am | seats, 1 | transport capacity, amphibious |
| nv | 1/2/3 | active IR, image intensifier, thermal |
| stab | 1/2/3 | stabiliser quality |
| fc | factor | dispersion factor from fire control |
| blow | 1 | blow-out ammunition panels |
| aa | {g,b,r,p,d[base,rnd],l,c,n,sh,ca,msl,m} | anti-aircraft fire |
| w | weapon[] | see below |
| w2, cw | 1 | rule set |

Weapon: `k` mg/gun/msl; `g` GUN2 key; `cal` mm; `he`; `ap`; `p` [right, up, forward] m; `a` heading rad; `h` half arc rad; `tur` 1/2 = on turret; `tie` moves with turret; `r` m; `c` s; `nb`; `q`; `iv` s; `sd` sound; `cn` autocannon mm; `m` MSL key; `n`/`sm` count; `sl`, `still` flags (still = must stand still, R).
`he` on a weapon is the kill value `GUN2.he[2]`, not a mass.

Geometry for zones (already measured from the models)
- `BOX[k]` = `h` hull [half width, y0, y1, z0, z1]; `t` tracks [inner x, outer x, top, z0, z1]; `u` turrets [[ring x,y,z, half width, y0,y1,z0,z1]].
- `LAY(k)` (w1_dmg:27) returns `{S seats[{r role, n name, k rank, x,y,z, tu turret, s}], P component boxes {eng, fuel, trn, amm, ring} as [x0,x1,y0,y1,z0,z1], bus ammo in turret bustle, C crew definition {s,w,ld,en,op}, cal, ti, yt, U, h, en, dr, cm, op, k}`.
- Component names: `PN` (L, R, eng, trn, fuel, amm, ring, opt).
- **No top or belly armour values exist.** The original has only three faces. Top attack (`MSL.top`, aircraft) needs hand-written roof armour.

VEH keys: ww mk5 mk5f whi ft ftm sch a7v lan aus jun; w2 car mat cro chu fir r35 s35 b1 s251 p3 p4 stg3 pan tig m5 she m10 l6 m13 sem t26 t34 t85 kv1 su76 is2 tk94 ha95 chi shi vic m3a3 m16 cruaa sdk7 laf gaz t94a dov frd p178 s222 m8 ab41 ba10; cw m48 m60 m60a3 m551 m113 m42 m1 m2b m113a m163 cen chf chf10 ch1 sal f432 war scm rap t55 t62 t62m t72 t80 pt76 b60 b80 bmp1 bmp2 z57 z4 tung t54 t59 t62l t63a k531 w531 sp65 t69 t79 w86 t80a.

### 7.5 `AIR` (92 keys: 13 ww, 31 w2, 44 cw + 4 clones b52g vul8 ch47d mi8m)
`n; v m/s (compressed, not real); hp; gun count; am seconds of fire; bomb [kg,count]|0; b2; rk [kg,count]; nap (napalm); turn rad/s; span,len m; seat; bm bomber; big; low; dive; hv high-altitude; atk attack; ct aircraft per flight; alt m; stk stick length; rea; plt; pc; jet; aam [MSL,n]; agm [MSL,n]; fl flares; sap cannon mm; ca; smk; bay; nv`.
Helicopters add `hel; rr rotor radius; cap; run; hw[] door or nose guns {door|a,h,nb,r,c,p,sd,y,z,n,cn,ap,R}; msl [key,n]`.
`AB[k]` outlines: `h` fuselage [half width,y0,y1], `z` ends, `w` wing [half span,z0,z1,y0,y1], `c` break points, `e` engines, `s` seats. `LAYA(k, AIR[k])` (w1_adm:12) returns `{S seats[{r P pilot|C co-pilot|G gunner|O other, x,y,z, v visible seat index, g}], e engines[[x,y,z]], T fuel tanks[[x,y,z,radius]], q the AB entry, H helicopter, er engine radius m, cp, co}`.
`rea` rearm time s, default 78 fighter / 96 bomber / 118 big / 240 high-altitude; `alt` attack altitude m, default 430 hv / 230 big / 70 low / 150; `stk` bomb stick length m, default 320/120/60/80 (w1_air). `plt` = share of pilot hits stopped by cockpit armour. `pc` = crew escape: 0 none, 1 parachute, 2 ejection seat; default jet 2, helicopter 0, w2 1, ww 0 (w1_adm). `b2` = second bomb load [kg,count]. `gd` = gun damage factor, default 1. `tail:0` = no tail rotor (R).
Damage constants `SH`, `KK`, `WHY` (w1_adm:24-28) are not exported; copy by hand if the air model needs them as a baseline.

### 7.6 `MSL` (28 keys)
`n; ca mm; r[min,max] m; v m/s; pen mm; kg; R m; g guidance (mclos saclos las fnf ir cmd); sg aim error m; f failure chance; s model; top`. Against aircraft: `pk [helicopter/prop, jet]`, `asp` rear aspect only, `d` damage.
Keys: sag hj73 ss11 fal tow tow2 drg mil hot kon fag hj8 att hf mav | sa7 hn5 stn igl blpm jvl rapm | aim9 aim9l aa2 r60 r73 pl2.
Some entries lack `ca` (fal, hot).

### 7.7 Horse teams `TW` / `TWW` (limber:7-24)
`towOf(kind,K)`: `NOT` = mg_art mi_art qb_tq bk_art have none; ww+ uses `TWW[kind]`; else `TW[kind] || TW[gun]`. Fields: `h` horses, `f` abreast, `v` walk m/s, `r` trot m/s, `s` harness n/o/m, `seat` gunners ride, `all`, `lg` trail length, `lm` limber model. Belongs to the towing spec; dump with this one.

---------------------------------------------------------------------

## 8. How the original turns fields into results (calibration baseline)

Implement none of this directly in the new physics. Use it to compute target kill rates.

```
bullet p   = (range>150 ? .17*exp(-d/95)+.02 : .36*exp(-d/38)+.012) * pbul                     sim:178
missile p  = (.30*exp(-d/52)+.012) * parr^pen * (frontal shield wall ? (jn ? .68 : .42) : 1)
both       *= acc*(1-.35*fatigue)*(morale<40 ? .72 : 1)*(volley ? 1.06 : 1)
           *= column or >4 ranks 1.22 | square 1.35 | skirmish .42 | in building .20+.30*ruin
           *= elephant .9 | chariot .8 | cavalry 1.12 | artillery .55 | general .35
           (more terrain factors follow in sim:178-180, not transcribed)
pila p     = .40*exp(-d/34) * parr^.45 * (skirmish .42) * (sarissa .7) * (big .45 | cavalry 1.1)  sim:186
melee      : one blow every 1.35+0..0.7 s (charging cavalry .55+0..0.7), p = .15*atk'/def'      sim:229
canister   : 40 pellets (small gun 14), p = .42*exp(-d/200) each                                sim:277 ff
shell      : d<R: p = kp*(1-d/R)+.03                                                            sim:285
shrapnel   : fan 34 m (nb>150) or 25 m long, strength (nb/200)^.6                               sim:288
gun spread : direct tri()*.0095/acc rad, lob tri()*.030/acc
ww+ blast  : d<1.25R: p = kp*(kg>3 ? .36 : .66)*(1-(d/1.25R)^1.1) * posture * cover               w1_sim:287
ww+ MG     : p = (.007 + .05*acc*exp(-d/250)) * exposure per roll, nb rolls                     w1_sim (beam)
morale     : cap = mor*(1-.55*lossFraction); recovery .05 to 1.0 per s; pre-1914 rout below 14, rally possible twice   sim:192
             ww+ rout below 13, or below 25% strength with morale <30                           w1_sim
ammunition : pre-1914 guns 48, others 60 (sim:27); ww+ guns mn | rk 6 | ags 50 | mg 160 | mortar 60 | 48 (w1_sim:23)
```
Original tick is 0.1 s (sim:5). `tri()` = sum of two uniforms minus 1.

---------------------------------------------------------------------

## 9. Prices, budgets, army auto-fill

### 9.1 Options (setup:5, 11)
funds 5000 / 8000 / **10000** / 14000; size .6 / **1** / 1.4 (hidden for ww+, squads are fixed); time 12 / **20** / 30 min; difficulty easy / **std** / hard. Every era uses the same funds.
- `budget(side) = round(funds * (rule=='hold' && side is attacker ? FAME.ax || 1 : 1))` (setup:31)
- Difficulty is not a data change: easy = enemy morale -12 and AI factor .55; hard = AI factor 1.35 (main.js).

### 9.2 Strength (skirm:16)
```
men(k,size): ww+ -> n
             art -> max(2, round(4*size)) * 6        // 6 men per gun
             else -> max(big ? 3 : 20, round(n*size))
general     : 9 men (ww+: 6), free, always added
unit limit  : MAXU 16 per side pre-1914, MAXW 26 for ww+
```
`size` scales men, not price.

### 9.3 Availability (data:59)
```
kinds(nat, foe, era) = NAT[nat].kinds where
   (no vs  or vs contains foe) and (no not or not lacks foe) and (no eras or era missing or eras contains era)
```

### 9.4 `fill(nat, funds, preset, rnd, foe, era, no[], must{})` pre-1914 (skirm:19-22)
```
presets PRE  bal[.62,.2,.18] inf[.86,.04,.10] cav[.44,.46,.10] gun[.55,.10,.35]
             rnd[.4+r*.45, r*.42, r*.3]
K = kinds(nat,foe,era) minus no
W = (preset==bal ? NAT.mixE[era] || NAT.mix : none) || preset.w || random
if no cavalry kinds: W.inf += W.cav; W.cav=0.  Same for artillery.  If no infantry: W.cav += W.inf
add(k): refuse if cost>left or unitCount>=16; else A[k]++, left-=cost
add all must
weight(k): inf = wv[foe] ?? w ?? (skirm ? .42 : cost>850 ? .38 : cost<500 ? .35 : 1.25)
           cav = big ? w : 1        art = 1
for class in inf, cav, art:
   B = funds*W[class]/sum(W);  s = cost already spent in class by must
   repeat up to 30:
      candidates with s+cost <= 1.04*B
      pick max of weight(k) * (preset.w ? 1 : .3+1.4*r) / (1+countInClass[k]);  add or break
top-up, up to 9 times:
   from infantry (and cavalry when preset is rnd) with cost<=left
   pick max of cost/funds*2 + .5/(1+A[k]) + .2*r;  add or break
```
Trap: `must` units already counted by `add` are counted once in `s`; keep it that way.
Trap: PRE.rnd has no `w`, so `preset.w ? 1 : random` is random only for the `rnd` preset. All other presets are deterministic except for the top-up noise.

### 9.5 `fillW(...)` ww+ (w1_sk:9-11)
```
kindOf(k): hel -> 'hel'; art -> (mg or mo ? 'wpn' : 'art'); else cls
classes C = [inf, wpn, art, veh, air, hel]
PREW inf[.70,.16,.07,.03,.04] veh[.44,.10,.08,.32,.06] gun[.44,.20,.29,.03,.04] air[.47,.14,.10,.09,.20]
     hel[.40,.07,.03,0,.08,.42] (cw only)   bal -> [.52,.16,.13,.11,.08] or cw [.41,.11,.11,.19,.08,.10]
     rnd -> [.35+r*.35,.08+r*.15,r*.22,r*.24,r*.16]
W[hel] if missing = cw ? {inf:.06,veh:.07,gun:.04,air:.14}[preset] ?? r*.16 : 0
missing class: 70% of its weight to inf, 30% to wpn
add must (limit 26 units); the guaranteed helicopters/carriers below are then added to must, so the class loop counts them
cw, preset hel: 1 transport helicopter (2 if funds>=9000): cap>=7, not atk, cost<20% funds
cw, preset bal/inf, funds>=2600: guarantee one vehicle with cap>=8 and one helicopter with cap>=7, cost<17% funds
limits per class: cw veh6 air3 art3 hel4, else veh3 air2 art3; with a fixed-weight preset or rnd: 9 (hel preset, hel: 5)
specialists (cw): AT teams (foeV or missile gun) and MANPADS: at most 1 each, 2 if funds>=12000
order: cw veh, hel, air, art, wpn, inf; else veh, air, art, wpn, inf
per class up to 30 picks: s+cost <= B*(inf ? 1.04 : 1.35); kinds with w<.4 at most once;
   max of (w??1)*(.55+.9r)/(1+A[k]*(inf ? .55 : 1))
top-up up to 12 infantry: max of 1/(1+A[k]) + .3r, excluding w<.4
```

### 9.6 Scenario object made by `build()` (skirm:50-58)
```
{ field, map: mapId, id:'skirm', title, rule, time s, era, farm, forts[], open, near, wx, tod, nt, sight m,
  sides:[{name,nat,home:+680|-680,role:'meet'|'att'|'def',flag,css,rgb,
          units:[[kind,name,men,x,z,dir,formation,garrison?]...]}, ...exactly 2],
  zones:[2 rects], c:[cx,0], point:{x,z,r,name,farm,def} }
```
Unit naming: `NAT.names[k][j]`, wrapping with a number suffix; `hs` overrides through `house()` (skirm:47).
Placement (`zone`, `deploy`, `seat`, `deployW`) belongs to the battle-setup spec. Data facts to keep: map 1200 x 1200 m, usable x +-585; deployment band z 200..565 on each side; footprints per unit in `box()` (skirm:42).

---------------------------------------------------------------------

## 10. Example records (fully resolved)

Checked by hand against helper presets, BUY and `arm()`. Key order is not significant.

```json
"eg_ch": {"cls":"cav","atk":2.1,"def":1.4,"mor":97,"big":"ch","w":1.2,"reload":4,"rel":1.9,"parr":0.85,"set":"che",
  "hp":5.6,"spd":1.12,"range":126,"acc":2.3,"proj":"arrow","crew":0.34,"label":"双人战车",
  "n":10,"cost":760,"tip":"轻得一个人能扛走，边跑边射，追不上也甩不掉","nat":"eg"}
```
bz, eras6:6,15,163.

```json
"ro_has": {"cls":"inf","range":0,"atk":1.42,"def":1.26,"mor":95,"ranks":4,"nosq":1,"shd":1,"set":"leg","parr":0.38,
  "w":1.1,"pil":2,"label":"青年兵","n":132,"cost":760,"tip":"两轮重标枪，拔剑就上","nat":"ro"}
```
rr, eras5:3-4,51,120. `range` 0: the pila throw is a separate rule.

```json
"en_long": {"cls":"inf","range":150,"atk":1.02,"def":0.9,"mor":94,"ranks":4,"nosq":1,"skirm":2,"reload":5.6,"acc":0.74,
  "proj":"arrow","set":"bow","w":1.5,"stake":1,"fd":4,"pen":0.5,"label":"长弓手",
  "n":120,"cost":720,"tip":"箭如雨下，站定还会插木桩","nat":"en"}
```
lm, eras2:3-4,60,142.

```json
"fr_line": {"cls":"inf","ranks":3,"range":120,"reload":15,"acc":1.0,"atk":1.1,"def":1.01,"mor":90,"label":"线列步兵",
  "n":160,"cost":760,"tip":"三列横队，冲锋有力","nat":"fr"}
```
nap, data:6,38. No `set`, so `setOf` = inf.

```json
"bw_art": {"cls":"art","gun":"p15_gun","range":840,"reload":12,"acc":1.15,"atk":0.6,"def":0.8,"mor":92,"label":"15磅野炮",
  "n":24,"cost":960,"tip":"榴霰弹凌空炸开，开阔地上谁也躲不掉","nat":"bw","am":{"shr":1},"nb":200,"fe":8,"can":120,
  "bl":1,"ns":1,"rc":0.55,"shot":"榴霰弹：在敌人前上方炸开，约 200 颗弹丸往前洒；没有高爆弹，打不动房子里的人"}
```
bx, eras4:3,33,41 + guns:26. PH: `[6.4,.076,480,0,1]`.

```json
"xd_88": {"cls":"art","ww":1,"w2":1,"set":"wwi","bl":1,"at":1,"q":"k36","pen":[162,4600],"ns":1.1,"range":1250,"near":0,
  "reload":4.6,"acc":1.1,"atk":0.7,"def":1,"mor":86,"arm":"pst","n":6,"su":10.58,"R":9.6,"kp":0.66,"kg":9.4,"cal":0.088,
  "W":0.77,"am":{"he":1},"gun":"xd_88","model":"xd_crw","aa":1,"w":0.4,"ph":[9.4,0.088,620,0.77,1],
  "label":"8.8 厘米高射炮","cost":960,"tip":"一公里外敲坦克，又高又大藏不住","nat":"xd"}
```
w2, eras10:8,50,126,134. `GUN2.k36` = cal 88, ap [162,4600], he [9.4,9.6,.66], v 773. Floating point noise may show 0.77 as 0.7700000000000001.

```json
"va_rif": {"cls":"inf","ww":1,"w2":1,"noflag":1,"set":"wwi","ranks":1,"range":520,"reload":3.4,"acc":1,"atk":1,"def":1,"mor":86,
  "gr":3,"sq":["m60","m79","m79","m16","m16","m16","m16","m16","m16","m16"],"n":10,"rg":2,"fst":2,"label":"步兵班","cw":6,
  "cost":385,"tip":"一挺 M60、两具榴弹发射器，早期的 M16 爱卡壳","nat":"va"}
```
c6, eras11:3,23,148,161. Has also a `cd` if listed in the card table.

```json
"za_m2b": {"cls":"veh","ww":1,"w2":1,"vh":"m2b","range":1500,"reload":4,"acc":1,"atk":1,"def":2,"mor":118,"n":1,"cw":8,
  "cd":"布雷德利","label":"M2A1“布雷德利”步兵战车","cost":900,"tip":"装 7 个兵，25 毫米炮加“陶”式导弹","nat":"za"}
```
c8, eras11:17,102,148,155,169, plus
`VEH.m2b = {trk:1,tr:2.4,w2:1,cw:1,len:6.45,wid:3.2,hgt:2.97,arm:[34,29,14],v:12.6,vr:7.2,turn:.85,hp:72,crew:3,wt:22.6,nv:3,stab:2,fc:.6,cap:7,am:1, w:[25 mm autocannon ap 70, coaxial MG, tow2 x7]}` (w3_arms:72), crew `cR gL dL`.

---------------------------------------------------------------------

## 11. Proposed files and C# types

```
data/eras.json        ERA + order
data/nations.json     NAT (kinds, names, colours, commanders)
data/kinds.json       KIND + order + resolved model/set/crewModel/pilotModel/tow
data/battles.json     FAME + mapId
data/arms.json        ARM BURST RG HG NW FST ALIAS
data/guns.json        GUN2 (after gof) + GP + PH + guns.js ARM
data/vehicles.json    VEH + BOX + LAY
data/aircraft.json    AIR + AB + LAYA
data/missiles.json    MSL
data/teams.json       TW TWW resolved per kind
data/materials.json   WMAT, FT, HARD
data/fill.json        PRE PREW BAL BALC CWX limits, funds options, MAXU MAXW, WX, TOD, DUO
data/phys.json        HAND-WRITTEN physical layer, section 14
data/calib.json       written by the calibration tool, per kind
```

```csharp
enum UnitCls : byte { Inf, Cav, Art, Gen, Veh, Air }
enum Ruleset : byte { Classic, WW1, WW2, CW60, CW80 }   // from ww/w2/cw. AI and UI only, never physics

sealed class KindDef {
  string Id; int Index;            // Index = position in the dumped key order, stable per data version
  UnitCls Cls; Ruleset Rules; string Nat, Label, Card, Tip; int Men, Cost;
  float Range, Reload, Acc, Atk, Def, Morale, Speed, RunMul; int Ranks, FireRanks;
  KindFlags Flags;                 // nosq pike sar spear wall shd steel acav fury stake lance bolt walk noflag sto snp foeV aam hill...
  int[] Squad;                     // weapon index per man (classic kinds get one from phys.json)
  int Gun, Vehicle, Aircraft, Missile;   // -1 = none
  string[] Eras, Vs, Not; Dictionary<string,float> WeightVs; float? Weight;
  string Model, AnimSet; int PhysProfile;
}
```
- Load to immutable arrays once; the sim uses int indices only. Keep the raw JSON object for unknown fields and log any field the loader does not know (detects dictionary gaps).
- Keep `Weight` nullable: `w` missing and `w=1` behave differently (9.4).

---------------------------------------------------------------------

## 12. What must be exported and how (a: automatic)

| source | export | shape | approx. size |
|---|---|---|---|
| data.js | KIND, NAT, ERA, FAME | objects above | KIND ~1086 records; NAT 103 with name lists; estimate 0.3-0.5 MB each |
| data.js | kinds(nat,foe,era) | matrix per era | optional check data |
| w1_arms.js | ARM BURST RG HG NW VEH AIR AAV(Set) armOf crewKd | | small, < 150 KB together |
| w2_arms.js | GUN2 (after importing w3_arms and calling gof) | 59 | < 15 KB |
| w3_arms.js | MSL FST ALIAS CREW3 SPF3(string) | | < 15 KB |
| w1_vsim.js | gof({g}) for each gun; gof({cal:57}), 37, 75 for GP | | tiny |
| w1_dmg.js | LAY(k) for each VEH key that has a BOX; PN | | estimate 100-200 KB |
| w1_adm.js | LAYA(k,AIR[k]) for each AIR key that has an AB; pltKd | | estimate < 100 KB |
| w1_box.js, air_box.js | BOX, AB | | < 30 KB |
| ruin.js | PH (after w1_sim import), HARD, FT | | < 15 KB |
| ruinmat.js | WMAT | 10 | tiny |
| limber.js | TW, TWW, towOf(id,KIND[id]) | | small |
| guns.js | ARM, SHOT, GUNS(Set) | | small |
| skirm.js, w1_sk.js | PRE WX MAXU, PREW MAXW kindOf; also run fill() with a seeded rnd as test vectors | | |
| maps1.js | lid(w) for each FAME entry | id string | map contents belong to the terrain spec |
| wat.js | SCEN.sides, farm, cross, time | | no functions |
| dye.js | nothing as data: export textures and vertex colours **after** `redye` | | asset spec |

Not exported by any module, copy by hand: `GP` (or via `gof`), `BAL BALC CWX` and per-class limits (w1_sk:8-10), `OPT` and `DUO` (setup:5-7), `CREW` (reachable as `LAY(k).C`), `NOT` in limber, `setOf/modelOf` in view.js, `PV` missile speeds (sim:20), `SPD` and posture factors (w1_sim:8-9; `SPD` is exported).

---------------------------------------------------------------------

## 13. Exporter sketch (run in the already served game page; untested)

Modules cannot be loaded from `file://`; use the page the project already serves. Relative module URLs are shared with `main.js`, so mutations are visible.

```js
(async () => {
  const imp = f => import(new URL('js/' + f + '.js', document.baseURI).href);
  await imp('w1_sim');                                   // triggers every import-time change
  const [D, A1, A2, A3, GN, RU, RM, LM, BX, AX, DM, AD, VS, SK, WS, M1, WT] = await Promise.all(
    ['data','w1_arms','w2_arms','w3_arms','guns','ruin','ruinmat','limber','w1_box','air_box',
     'w1_dmg','w1_adm','w1_vsim','skirm','w1_sk','maps1','wat'].map(imp));
  const { KIND, NAT, ERA, FAME } = D, notes = [];

  const plain = (v, p = '$') => {                        // reports everything JSON would lose
    if (typeof v === 'function') { notes.push('function ' + p); return undefined; }
    if (typeof v === 'number') { if (!Number.isFinite(v)) notes.push('non-finite ' + p); return v; }
    if (v === undefined) { notes.push('undefined ' + p); return undefined; }
    if (v === null || typeof v !== 'object') return v;
    if (v instanceof Set) { notes.push('Set ' + p); return [...v].map((x, i) => plain(x, p + '[' + i + ']')); }
    if (v instanceof Map) { notes.push('Map ' + p); return [...v].map(([a, b]) => [plain(a, p), plain(b, p)]); }
    if (ArrayBuffer.isView(v)) return [...v];
    if (Array.isArray(v)) return v.map((x, i) => plain(x, p + '[' + i + ']'));
    for (const [k, d] of Object.entries(Object.getOwnPropertyDescriptors(v))) if (d.get) notes.push('getter ' + p + '.' + k);
    return Object.fromEntries(Object.entries(v).map(([k, x]) => [k, plain(x, p + '.' + k)]).filter(e => e[1] !== undefined));
  };

  for (const g in A2.GUN2) VS.gof({ g });                // fills kg, R, kp
  const setOf = k => /^(w[abdfiruw]|x[bfduirjc]|v[abrcn]|z[abrc])_/.test(k) ? 'wwi'
      : GN.GUNS.has(k) ? 'gun' : KIND[k].set || (KIND[k].cls === 'cav' || KIND[k].cls === 'gen' ? 'cav' : 'inf');
  const resolved = Object.fromEntries(Object.keys(KIND).map(k => { const K = KIND[k]; return [k, {
      model: K.cls === 'veh' || K.cls === 'air' ? null : K.model || k,
      set: setOf(k),
      crew: K.cls === 'veh' ? A1.crewKd(k, K.vh) : null,
      pilot: K.cls === 'air' ? AD.pltKd(k, A1.AIR[K.ac]) : null,
      arms: K.ww && K.cls !== 'veh' && K.cls !== 'air' ? Array.from({ length: K.n || 6 }, (_, j) => A1.armOf(K, j).key) : null,
      tow: plain(LM.towOf(k, K)) }]; }));

  const out = {
    order: { era: Object.keys(ERA), nat: Object.keys(NAT), kind: Object.keys(KIND) },
    ERA: plain(ERA), NAT: plain(NAT), KIND: plain(KIND), resolved,
    FAME: Object.fromEntries(Object.entries(FAME).map(([e, L]) => [e, L.map(w => ({ ...plain(w), mapId: M1.lid(w) }))])),
    ARM: plain(A1.ARM), BURST: A1.BURST, RG: A1.RG, HG: A1.HG, NW: A1.NW, FST: A3.FST, ALIAS: A3.ALIAS,
    AAV: [...A1.AAV], SPF3: A3.SPF3,
    GUN: plain(A2.GUN2), GP: Object.fromEntries([37, 57, 75].map(c => [c, VS.gof({ cal: c })])),
    VEH: plain(A1.VEH), BOX: BX.BOX,
    LAY: Object.fromEntries(Object.keys(A1.VEH).filter(k => BX.BOX[k]).map(k => { try { return [k, plain(DM.LAY(k))]; } catch (e) { notes.push('LAY ' + k + ' ' + e.message); return [k, null]; } })),
    AIR: plain(A1.AIR), AB: AX.AB,
    LAYA: Object.fromEntries(Object.keys(A1.AIR).filter(k => AX.AB[k]).map(k => { try { return [k, plain(AD.LAYA(k, A1.AIR[k]))]; } catch (e) { notes.push('LAYA ' + k + ' ' + e.message); return [k, null]; } })),
    MSL: plain(A3.MSL), PH: RU.PH, HARD: RU.HARD, FT: RU.FT, WMAT: RM.WMAT, TW: plain(LM.TW), TWW: plain(LM.TWW),
    GUNOVER: plain(GN.ARM), SHOT: GN.SHOT, GUNS: [...GN.GUNS], PN: DM.PN,
    PRE: SK.PRE, WX: SK.WX, MAXU: SK.MAXU, PREW: WS.PREW, MAXW: WS.MAXW,
    WAT: { sides: plain(WT.SCEN.sides), farm: WT.SCEN.farm, cross: WT.SCEN.cross, time: WT.SCEN.time },
  };
  out.notes = notes;
  window.__DATA = JSON.stringify(out);                   // fetch in chunks: __DATA.slice(i, i+n), or save as a Blob
  return { bytes: __DATA.length, kinds: out.order.kind.length, nats: out.order.nat.length, notes: notes.slice(0, 50) };
})()
```

Missing-model handling: `KIND.gun` of ww+ units names a procedural builder, not a file.

Fill test vectors: call `SK.fill(nat, 10000, 'bal', seededRnd, foe, era)` with a fixed `mulberry32`-style `rnd` for every (era, nat, foe) and store the result. The C# port must reproduce them exactly (same number and order of `rnd()` calls, stable descending sort).

### 13.1 Validation after export
- 18 eras, 103 nations, 127 battles, 981 purchasable kinds in NAT lists. Report differences instead of trusting this document.
- Every `NAT.kinds` entry exists in KIND, has `n cost tip`, and has a non-empty `names` list.
- Every general `NAT.gen[0]` exists.
- Every `sq` and `arm` key exists in ARM; `vh` in VEH; `ac` in AIR; `q` in GUN; `msl` in MSL; `w[].g` in GUN; `w[].m`, `aam[0]`, `agm[0]` in MSL.
- `armOf` silently falls back to the pistol for an unknown key (w1_arms:62). Compare `ARM[sq[j]]` directly.
- Every resolved model has a file in `units/`.
- `notes` contains no `function`, `getter`, `non-finite` except in places listed here.
- Compare the 8 records of section 10.

---------------------------------------------------------------------

## 14. What must be written by hand (b)

### 14.1 The physical layer `phys.json`
The old data has no physical description for about 535 pre-1914 kinds except their artillery, and none for ww+ small arms. Needed profiles, referenced by kind or weapon key:

```
weapon (projectile): { id, kind: bullet|ball|arrow|bolt|javelin|pilum|stone|bola|shot|shell|shrapnel|canister|grenade|rocket|missile,
    massKg, calM, v0, cdOrForm, noseShape, hardness, fillerKgTnt, fragMassKg, fragCount, incendiary,
    dispersionMrad, rof, magazine, reloadS, maxAimRange }
weapon (melee): { id, effMassKg, speedMps, contact: point|edge|blunt, edgeLenM or tipAreaM2, reachM, twoHanded, periodS }
armour: { zones: head, torso, arms, legs, shield -> { material, thicknessMm, coverage 0..1, padding } }
mount/beast: { massKg, speed, bodyZones, armour }
kind -> { primary, secondary, melee, armour, mount, shield, skill{aimMrad, meleeHit, parry}, moraleBase }
```

Suggested way to assign profiles without guessing each kind
1. Group kinds by `(set, proj, pike/sar/spear/lance, parr, pbul, def, era)`. The exporter can print the groups.
2. Give each group a profile from published measurements. The numbers are research work for the physics spec. **None are stated in the source, so none are given here.**
3. Read `label` and `tip` for armour hints (锁甲, 板甲, 棉甲, 复合弓, 钢弩...). They are text only.

ww+ small arms: 108 ARM keys need cartridge data (mass, calibre, v0, drag). Names in `ARM[k].n` identify the real weapon.
ww+ artillery: `kg`, `cal`, `W` are usable. `ph[2]` is a class constant, so look up real muzzle velocity. Cannon in GUN2 already have `v`.
Vehicles: `arm` is slope-equivalent for w2+, so do not apply slope again. Roof, belly and turret/hull split are missing.

### 14.2 Rules to port as code
`kinds`, `inEra`, `nats`, `fill`, `fillW`, `men`, `cost`, `house` naming, `armOf`, `crewKd`, `pltKd`, `towOf`, `LAY` (or use its dump), Waterloo script functions, `redye` (or bake its result).

### 14.3 Which old fields become what

| old | new role |
|---|---|
| n, cost, tip, label, names, kinds, mix, w, wv | keep as data |
| reload, ranks, fd, jn, pil, gr, rg, fst, sq, am, can, mag, ml | keep as loadout and drill |
| range | AI engagement range and aiming limit only; physics decides reach |
| mor, spd, run | keep (morale model, march speeds) |
| acc | start value for skill/dispersion, then calibrated |
| atk, def | start value for melee skill, then calibrated |
| parr, pbul, plate, pen | drop from the sim; use as targets to check the armour profiles |
| R, kp, nb, fe, tf, dud | R and kp dropped (physics); nb, fe, tf, dud kept as ammunition facts |
| pike sar spear wall shd steel acav lance fury stake | keep as formation/behaviour flags; their multipliers must come from reach, mass and geometry |
| hp (big, veh, air) | dropped, replaced by zones and components; keep as calibration hint |

---------------------------------------------------------------------

## 15. Cross-era free-for-all: data changes needed

| data item | two-side assumption | change |
|---|---|---|
| `kinds(nat, foe, era)` with `vs`/`not` | exactly one foe | FFA: decide per faction set. Simple rule: ignore `vs` and `not` in the brawl, always apply `eras`. In same-era skirmish: allow if any enemy matches `vs`; forbid if any enemy matches `not` |
| `wv{foe}` | one foe | use the maximum (or mean) over enemies; ignore when no enemy matches |
| `NAT.vs{foe}` commander | one foe | use `gen[1]`, or the first enemy that matches |
| `gen[2]` and colour `#8a6420` in mirror matches | second side only | need per-faction names and colours for up to 8 copies |
| FAME `nat g add no hs sn fg me att` | pairs, south/north | keep for historical battles only |
| `fill`, `fillW` `funds` | same money per side | keep per faction; add an era-pair handicap field defaulting to 1 |
| `MAXU` 16 vs `MAXW` 26 | rule set of the nation | the limit follows the faction's era |
| unit scale | a pre-1914 unit is ~130 men, a ww squad ~10 | with equal funds a pre-1914 army has roughly ten times more men (estimate). Cross-era balance is not required, but UI and AI must handle both sizes |
| `home` +680/-680, `zones[0,1]`, `role` | two sides | sectors for N factions (setup spec) |
| `side` 0/1 in events (`good:1-side`), `kills[2]` | two sides | faction id and per-pair relation matrix |

Mixed rule sets: the original chooses `WSim` or `Sim` per **map** (main:17, `W.det`), and `Sim` cannot run ww units. The new sim has one rule set, so `ww/w2/cw` must become AI and UI hints only.

---------------------------------------------------------------------

## 16. Pitfalls (c)

1. **Never re-derive presets.** `SP.parr` is .55 (eras2, eras3) but .42 (eras5, eras6); `BOW.atk` .72 or .74; `HA`, `SWD`, `XB` also differ.
2. Name clash: `guns.js ARM` (artillery overrides) and `w1_arms.js ARM` (small arms). `Set` GUNS vs `GUN2`.
3. Key spaces overlap between tables: `m16` is a rifle in ARM and a vehicle in VEH; `m60` is a machine gun and a tank; `bx` is an era and a nation; `re_gun` is a gun while `re` is an era. Use typed ids.
4. `cal` is metres in KIND, millimetres in GUN2, VEH weapons and MSL.ca.
5. `pen` has three meanings: exponent (pre-1914 missiles, lower is better), `[mm, D]` (ww+ guns), mm (MSL, HG.vt). `ap` is mm number (ARM, KIND MG, GP) or `[mm,D]` (GUN2).
6. `am` is the ammunition mix in KIND, amphibious in VEH, seconds of fire in AIR.
7. `nb`: shrapnel balls (old guns) or hit rolls (ww+).
8. `ns`: 1 = smokeless, but a fraction in ww+.
9. `W` in KIND is explosive filler, `w` is the fill weight, `VEH.w` is the weapon list.
10. `1e9` as decay distance means "no decay". Convert to `float.PositiveInfinity` or a flag.
11. `pen:null` on w2 howitzers; `bomb:0` and `he:0` mean none (number instead of array). `FST` value 0 for nations without launchers. Use tolerant converters.
12. `vs`, `not`, `era` are string or array.
13. `VEH.crew`, `GUN2.kg/R/kp`, `PH` depend on which modules ran (1.3).
14. JSON object order: preserve it for `kinds`, `ERA`, `NAT`. Auto-fill ties and shop order depend on it. The JS sort is stable, C# `List.Sort` is not: use LINQ `OrderByDescending`.
15. Numbers are doubles with noise (`.3+9.4*.05`). Compare with tolerance.
16. `cost` ignores `size`, so the "加强" setting gives more men for the same money.
17. General kinds have no `n`, `cost`, `tip`.
18. `nl_line` and `kg_lite` are not in any nation list, and must still be loaded for Waterloo.
19. `AIR.v`, `MSL.r`, gun ranges and small-arms ranges are compressed for a 1200 m map. A physically correct 88 mm gun outranges the whole map. Keep `range` as an AI limit, or plan bigger maps.
20. `ARM` hit numbers contain a hidden extra factor (7.1), so `p` is not a hit probability.
21. Dumped colours: `css/rgb` are fine, but unit textures change through `redye`.
22. Strings contain Chinese quotes, Cyrillic designations (ВОГ, РГД) and `·`. Write UTF-8 without BOM and pick a font with Cyrillic and CJK.

---------------------------------------------------------------------

## 17. Two-side assumptions in this subsystem
- skirm:50-57 `[0,1].map(zone)`, `for i<2`, `1-i`, `1-q`, `home=i?-680:680`, mirror-match recolour and names
- skirm:19-20 and w1_sk:9 single `foe` argument
- data:59 `kinds(nat,foe,era)`
- setup:7 `DUO`, `army:[{},{}]`, `nat:[a,b]`
- FAME pairs
- wat.js events `good:0|1`, `mor(s,0,..)`
- big:10 `eles=[0,1]`: horses fear elephants only if their own side has none (needs a per-faction table)

---------------------------------------------------------------------

## 18. Unknown or not verified
- `NAT.melee` and `FAME.hyp` have no reader in the files searched; `FAME.land/field` consumers were not checked.
- Table counts (ARM 108, GUN2 59, VEH 98, AIR 92, MSL 28) come from regex over the source, not from a running page.
- Whether w1_adm.js needs a DOM (main.js loads it, so running inside the page is safe).
- Terrain factors after the first part of the hit formula (sim:178-180) and the rest of `w1_sim.expo`.
- Naval data (`nv_*.js`) is not covered here.
- `limber.teamKit` and the horse models are not covered.
- File sizes in section 12 are estimates.
