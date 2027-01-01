# Assets spec: models, animation, weapons, procedural geometry, baking

Source root `D:\Claude\Test1-main\game` (`js/`, `units/`, `assets/`). References are `file:line` inside `game/js`. Lines are very long, so a line number means "somewhere on that line".
Marks: **[M]** measured by parsing the files, **[R]** read in code, **[E]** estimate, **[V]** Godot behaviour stated from knowledge, verify on 4.8 before relying on it.

Contents: 0 conventions, 1 unit packs, 2 skeletons, 3 animation files, 4 skinning and instance row, 5 placing and posing soldiers, 6 action selection pre-1914, 7 action selection 1914-1980s, 8 cues/events, 9 weapons in hand, 10 refined near meshes, 11 horse teams, 12 procedural builder and materials, 13 vehicles, 14 crew guns, 15 shells, 16 aircraft and helicopters, 17 trees, 18 baking plan, 19 bake file format, 20 Godot runtime, 21 budgets and repository, 22 (a)/(b)/(c) lists, 23 two-side assumptions, 24 unread.

---

## 0. Conventions

| Item | Web value | Godot action |
|---|---|---|
| Units | metres, seconds, radians, kg | same |
| Axes | right-handed, +y up, model forward **+z**, **+x = model's left** | Godot is also right-handed, y up. Keep +z as model forward; do not mirror. Never use `look_at()` / `-Z forward` helpers on these models |
| Yaw `h` | forward = (sin h, 0, cos h); `x'=c*x+s*z, z'=-s*x+c*z` | equals `new Basis(Vector3.Up, h)` |
| Matrix storage | 12 floats, row-major 3x4 `[r00 r01 r02 tx, r10 r11 r12 ty, r20 r21 r22 tz]` (`w1_mat.js:115`) | identical to the first 12 floats of a Godot MultiMesh 3D instance [V] |
| Triangle winding | CCW = front | Godot front = **CW**. Swap index 1 and 2 of every triangle at import |
| UV | `flipY=false`, v=0 is top row of the image | same as Godot, no flip |
| Colour texture | sRGB | `source_color` |
| Pack vertex colour | u8 **sRGB** | convert in shader: `pow(c, 2.2)` |
| Builder (WW1+) vertex colour | float **linear** RGB | no conversion |
| Normal map | RG = tangent xy, Y+ (OpenGL style), B = packed metal/rough | cannot be fed to `NORMAL_MAP` with B; see 1.4 |
| Sim tick | 20 Hz, `DT=0.05`; render interpolates `pos = prev+(cur-prev)*al`; render clock `now = s.t - DT + al*DT` (`view.js:95`) | same |

---

## 1. Unit packs `units/<k>.json`

845 files, 599,168,751 bytes of JSON [M]. Every file (written by `pack.py`, undone by `unpack.py`):

```
[ meta:object, modelBase64:string, colourWebpBase64:string?, normalWebpBase64:string? ]
```
The two images are absent for guns and limbers. `unpack.py` splits into `<k>.json`, `<k>.bin`, `<k>_c.webp`, `<k>_n.webp`. Runtime loader: `gfx.js:17` (`Loader.unit(k)` -> `{m,b,c,n}`; it also calls `redye`, see 1.6).
Other packed assets: `assets/<name>.b64.json = [base64]` for `anim*`, `build`, `trees`, `height`, `crop`, `props`.

### 1.1 meta
| Key | Type | Meaning |
|---|---|---|
| `name` | string | pack name |
| `bones` | int | bone count (2, 22, 23, 45, 46, 70..162) |
| `lods` | array[4] | see 1.2 |
| `sk` | [r,g,b]? | linear RGB of this unit's skin (748 packs). Shader finds hands/face by it. Used only for foot soldiers (`gfx.js:88`) |
| `dye` | object? | `{c:[hex..], t:[hex..], cb:num, tb:num, pair?:1}` coat list, trouser list, reference luminances (215 packs) |
| `rod` | 1? | bone 22 geometry (ramrod / arrow / second weapon) exists. The mesh already contains it |
| `hub` | 1? | shield boss already added; ignore |

### 1.2 LOD entry
`{tris, verts, idx32, V, N, U, J, W, C, I}`; each stream is `[byteOffset, elementCount]` into the model blob; offsets are 4-byte aligned; streams are separate (not interleaved).

| Stream | Element | Per vertex | Decode |
|---|---|---|---|
| V | f32 | 3 | metres, bind pose |
| N | i8 | 4 (w unused) | /127 |
| U | u16 | 2 | /65535 |
| J | u8 | nb | raw bone index |
| W | u8 | nb | /255, **renormalise after truncating influences** |
| C | u8 | 4 | rgb sRGB, a = marker (1.5) |
| I | u16, or u32 if `idx32` | - | triangle list |

`nb = J[1]/verts`: 4 for people, horses, elephants, chariots; 2 for guns and limbers. 32 B per vertex (28 B for guns).
Check example `fr_line` LOD0: tris 7491, verts 5122; V[0,15366] N[61464,20488] U[81952,10244] J[102440,20488] W[122928,20488] C[143416,20488] I[163904,22473]. LODs 7491/2687/715/136 triangles.

### 1.3 Census [M]
| bones | packs | kind | LOD0 tris avg (min..max) | LOD1 | LOD2 | LOD3 | LOD0 verts avg |
|---|---|---|---|---|---|---|---|
| 22 | 398 | foot soldier | 7761 (6730..9278) | 2707 | 721 | 141 | 5132 |
| 23 | 138 | foot soldier + bone 22 | 7704 (6988..8877) | 2723 | 711 | 145 | 5203 |
| 45 | 200 | rider + horse | 12564 (4196..14323) | 5727 | 1762 | 335 | 8386 |
| 46 | 18 | horse archer (+ bone 45) | 12347 | 5639 | 1691 | 344 | 8154 |
| 2 | 75 | guns and limbers, no textures | 2099 (1506..4304) | 1325 | 370 | 131 | 2739 |
| 70..162 | 16 | elephants, chariots with crews | 36.2k (22.9k..48.8k) | 12.8k | 3.9k | 1.4k | 25.0k |

Totals: LOD0 7.62 M tris / 5.19 M verts, LOD1 3.00 M / 2.43 M, LOD2 0.86 M / 0.83 M, LOD3 0.18 M / 0.22 M. All: **11.67 M triangles, 8.67 M vertices, 329.7 MiB decoded models, 98.3 MiB webp**. Largest single pack 3.95 MB of JSON.
Packs with 46 bones: ay_ha cr_turc el_hac ha_ha mg_ha mo_ha mo_kes nv_hac ot_aki pa_ha pe_sak qb_ha qn_cav tg_ha um_ha xn_gd xn_ha zo_ha.
Guns: ah au bk br c120 c75 cn dj ep f105 fk fl fr gat gb h5 jp k77 kr lh m32 md mi mx np ot p15 pr qo r9 re rn ru sw tq (each + `_gun`), and 40 limbers `lm_*`. Draft animals `dh_{n,o,p,c,d}`, mule `dm_m`.
Big: ca_ele70 cu_ch162 eg_ch94 el_ch94 ga_ch93 ht_ch115 ji_ch162 my_ch93 nv_ch162 pe_ch117 qn_ch162 se_ch117 se_ele138 yi_ch116 zo_ch162 zw_ch162 (number = bones).

### 1.4 Textures
| kind | size (colour and normal each) | packs |
|---|---|---|
| foot | 1024x1024 | 536 (164 dyed, with alpha) |
| cavalry | 2048x1024; left half = rider atlas, right half (u > .5) = horse | 218 (40 dyed) |
| big | 3072x2048 (13), 2560x2048 (1), 2048x2048 (2) | 16 |

Sampling: clamp, trilinear mips, anisotropy 4 (`gfx.js:19`).
Colour alpha on dyed packs: `a=(A-.7843)/.2157`; a>0 = trouser weight, a<0 = coat weight `-a`.
Normal webp: `n.xy = RG*2-1`, `n.z = sqrt(max(1-dot(xy,xy),.05))`; `B>.51 -> metallic=1, rough=(B-.52)/.48`; else `metallic=0, rough=B/.48`.
Tangents do not exist in the packs. The web uses a derivative frame (`glsl.js:41 bump`): T from uv.x gradient, B from uv.y gradient, `N' = T*q.x - B*q.y + N*z`. In Godot multiply T and B by `sign(dot(cross(dFdx(p),dFdy(p)),N))` so the result does not depend on the y direction of `dFdy`.

Atlas regions (x,y,w,h, origin top-left, `kit_geo.js` REG): torso .0 .0 .5 .375; armL .5 0 .25 .3; armR .75 0 .25 .3; legL 0 .375 .25 .35; legR .25 .375 .25 .35; head .5 .3 .3 .3; hat .8 .3 .2 .2; tail .5 .6 .2 .2; pack .7 .6 .3 .2; shoe 0 .725 .2 .12; hand .2 .725 .12 .12; plate .32 .725 .18 .12; musket 0 .86 .6 .14; misc .6 .8 .4 .2; collar .8 .5 .2 .1. For cavalry divide x and w by 2.

### 1.5 Vertex colour alpha marker
255 normal; `< .5` hair or fur (`hr = 1-smoothstep(.3,.7,a)`); 205/255 = head block marked by `tidy`; 200/255 occurs on dyed packs. RGB is the average colour, used alone at LOD3 and mixed in at LOD2 when the mip level is 4.4..6.2.

Use the pack header `stk` **and** the 205 marker for the jaw correction. Foot soldiers and riders share the same bind-pose jawline. For cavalry, restrict the correction to the rider half of the atlas and use the pack's `meta.sk` there. Some bearded riders also have 205 vertices without `stk`. For a visual check, compare `fr_cuir` and `br_grey` with `br_lg` (no black stock) and `ru_cos` (beard) in `TroopScene play=row`.

### 1.6 Load-time mesh and texture patches (bake their results, do not port)
| Function | Applies | Effect |
|---|---|---|
| `redye(k,pack)` `dye.js`, called in `Loader.unit` | about 37 Cold-War packs (va_rif va_mar va_crw va_hq va_tnk va_plt va_jet vb_par vb_tnk zb_tnk vb_plt vb_jet vr_vdv vr_hq zr_hq vr_plt vr_jet zr_jet vc_plt vn_reg vn_crw vn_hq vn_sap za_rif za_ran za_crw za_hq za_tnk za_plt za_jet zb_par zr_vdv zc_hq zc_plt zc_jet) | recolours the texture on a canvas **and** the vertex colours |
| `tidy(g)` `hires.js:35` | all foot and cavalry | lowers the neckcloth by up to 26 mm, rounds pompoms, sets marker 205, `userData.stk=1` |
| `hair(g,lod)` `mane.js:12` | cavalry LOD0 and LOD1 | adds mane 330 + forelock 26 + tail 230 strips (LOD0), 80 + 60 (LOD1), bound to neck/tail bones, colour picked from the tail texels |

`tidy` and `hair` are exported; `unitGeo` (`gfx.js:82`) that chains them is not: `geo(buf,lod,true)` -> `tidy` unless gun/big -> `hair` if cavalry and lod<2.

---

## 2. Skeletons

There is **no skeleton hierarchy at runtime**. The animation texture stores final skinning matrices (bind to pose, inverse bind already multiplied). Hierarchy matters only if you author new clips.

### 2.1 Human, 22 bones (+1)
0 hips, 1 spine, 2 chest, 3 neck, 4 head, 5 clavL, 6 uarmL, 7 farmL, 8 handL, 9 clavR, 10 uarmR, 11 farmR, 12 handR, 13 thighL, 14 shinL, 15 footL, 16 thighR, 17 shinR, 18 footR, **19 weapon**, 20 tailL, 21 tailR (coat tails), optional **22 rod** (ramrod, nocked arrow, or second weapon).

### 2.2 Horse, 23 bones
| i | name | parent | rest (x,y,z) m | i | name | parent | rest |
|---|---|---|---|---|---|---|---|
|0|body|-1|0,1.38,-.35|7/11|fuL/fuR|1|±.17,1.20,.62|
|1|fore|0|0,1.38,.18|8/12|ffL/R|7/11|±.155,.93,.44|
|2|neck1|1|0,1.40,.56|9/13|fcL/R|8/12|±.147,.50,.475|
|3|neck2|2|0,1.66,.86|10/14|fhL/R|9/13|±.144,.165,.455|
|4|head|3|0,1.93,1.12|15/19|htL/R|0|±.15,1.26,-.50|
|5|tail1|0|0,1.43,-.74|16/20|hgL/R|15/19|±.185,.95,-.36|
|6|tail2|5|0,1.05,-.90|17/21|hcL/R|16/20|±.157,.60,-.70|
| | | | |18/22|hhL/R|17/21|±.152,.175,-.665|

### 2.3 Composite layouts
| layout | order | bones |
|---|---|---|
| cavalry | human 22, horse 23 (horse bone j = 22+j; head 26, tail 27-28) | 45 |
| horse archer | + bow/arrow bone 45 | 46 |
| gun | 0 carriage, 1 wheels (axle rest 0,.74,0) | 2 |
| limber | 0 body, 1 wheels (rest y .56) | 2 |
| elephant E | 25: body fore neck head tr1..5 earL earR tail1 tail2 fuL ffL fcL fuR ffR fcR htL hgL hhL htR hgR hhR; + 1 howdah | 26 |

Big sets (`assets-src bigsets.py` LAY; A driver 22, V cart+left wheel+right wheel 3, H horse 23, B/C crew 22 or 23): elt = A E B22 B22 C23 C23 = 138; elj = A E B22 = 70; chs = A V H×4 = 117; chq, chn = A V H×4 B23 C22 = 162; chc, chm = A V H×2 B22 = 93; che = A V H×2 B23 = 94; chh = A V H×2 B22 C22 = 115; cht = A V H×2 B23 C22 = 116.
Wheel radius: chq .675, chs .66, chc .46, che .48, chm .47, chh .50, cht .70, chn .72; chq track .94 m.

**Collapsed bones.** Things are hidden by a matrix whose 3x3 part is 0 and whose translation is a point (riderless horse clips put all rider bones at (0,1.50,.42); weapon hidden while throwing; etc.). A quaternion+translation re-encode must therefore keep a scale factor (0 or 1).

---

## 3. Animation files

`assets/anim.json` = `{inf, cav, gun}` + `assets/anim.b64.json`; `assets/anim-<file>.json` + `anim-<file>.b64.json` hold one set each, except `anim-tow` = `{drv, lim, tow}` (`view.js:18` AF).

```
anim-<file>.json = { <set>: { off:int, frames:int, bones:int, clips:{ <name>:{ s, n, loop, v, T } }, pt?:... } }
```
| field | meaning |
|---|---|
| `off` | byte offset in the decoded blob |
| data | `frames * bones * 3 * 4` float16 LE = `frames*bones*24` bytes. Texture RGBA16F, width `bones*3`, height `frames`. Texel `(3*bone+r, row)` = row r of the 3x4 matrix |
| `s`,`n` | first row, row count |
| `loop` | loop: row = `s + floor(phase*n)`, next row wraps to `s`. One shot: `f = clamp(t/T,0,1)*(n-1)`, next row clamps |
| `v` | ground speed the feet match, m/s |
| `T` | clip length, s |
| `drv.pt` | per clip, per frame 6 floats: [0..2] bit (horse mouth), [3..5] rider's right hand, model space |

Row spacing is `T/n` (loop) or `T/(n-1)`; mostly 20 Hz, but **read it from the file, there is no global frame rate**. Decoded total 29,707,632 bytes [M].

| set | rows | bones | bytes | used by |
|---|---|---|---|---|
|inf|2030|23|1,120,560|musket age|
|cav|534|45|576,720|sabre cavalry, generals|
|gun|50|2|2,400|field guns, small limbers|
|axe / bow / pik / swd / spr|1170/1252/1147/1136/1139|22,23,22,22,22|617,760 / 691,104 / 605,616 / 599,808 / 601,392|melee and bow foot|
|jav / leg / slg / rif|1311/1556/1308/1849|22,23,22,22|692,208 / 858,912 / 690,624 / 976,272|javelin, legion, sling, bolt/breech rifles|
|lan / hbw / hgn / hjv|534/795/798/798|45,46,45,45|576,720 / 877,680 / 861,840 / 861,840|lance, horse bow, horse gun, horse javelin|
|wwi|2158|22|1,139,424|all WW1..1980s people|
|drv / lim / tow|214/10/22|45/2/2|231,120 / 480 / 1,056 (off 0 / 231120 / 231600)|horse teams|
|elt / elj|753|138/70|2,493,936 / 1,265,040|elephants|
|chs|376|117|1,055,808|scythed chariot|
|chq, chn / chc / che / cht|680|162/93/94/116|2,643,840 each / 1,517,760 / 1,534,080 / 1,893,120|chariots|
|chm / chh|416|93/115|928,512 / 1,148,160|chariots|

### 3.1 Unit to set (`view.js:17,19`)
```
setOf(k): TYPES[k] (fr_line br_line br_rifle fr_art br_art -> inf; fr_cuir br_grey br_roy fr_gen br_gen -> cav; fr_gun br_gun -> gun)
  | /^d[hm]_/ -> drv
  | /^lm_/ -> (/^lm_(fr|pr|au|gb|ep|ru|re|rn)$|1$/ ? lim : gun)
  | /^(w[abdfiruw]|x[bfduirjc]|v[abrcn]|z[abrc])_/ -> wwi
  | GUNS has k -> gun
  | KIND[k].set | (cls cav|gen -> cav) | inf
model pack = KIND[k].model || k;  cls 'veh' and 'air' have no pack
```
Export the evaluated map as data (18.4); do not port the regexes.

### 3.2 `inf` clips (name s,n,T,v; L = loop)
step 0,23,1.06,.8 L; march 23,20,.92,1.75 L; jog 43,17,.78,2.35 L; run 60,15,.70,3.45 L; charge 75,14,.655,3.95 L; flee 89,14,.655,3.7 L; fleeN 103,14,.64,3.7 L; turn 117,21,.94,0 L; sideL 138,20,.92,.5 L; sideR 158; back 178,20,.9,.62 L; sideLP 198; sideRP 218; backP 238; idle 258,51,6.4 L; order 309,84,12; order2 393,120,12; ready 513,43,4.8 L; aim 556,23,1.1; fire 579,26,1.25; aimK 605,25,1.2; fireK 630,31,1.5; reload 661,187,12.4; span 848,47,4.2; guard 895,30,2.5 L; thrust 925,25,1.0; thrustH 950,26,1.05; butt 976,29,1.15; parry 1005,15,.7; parryB 1020,15,.7; kneel 1035,35,4.4 L; flinch 1070,16,.85; duck 1086,23,1.35; cheer 1109,26,1.3 L; cheer2 1135,39,2.8 L; dieF 1174,30,1.45; dieB 1204,25,1.2; dieS 1229,33,1.6; dieK 1262,39,2.4; dieT 1301,29,1.4; dieX 1330,25,1.2; hurt 1355,48,6 L; bmarch 1403,20,-,1.75 L; brun 1423,15,-,3.45 L; sideLB sideRB backB; bidle 1498,42,6 L; gidle 1540,64,8 L; gpush 1604,22,1.02,1.25 L; gwalk 1626,22,1.0,1.15 L; gram 1648,52,3.2; gstaff 42 rows,6 L; gload 40,2.8; gvent 24,3 L; ghold 28,4 L; gtouch 36,2.2; gaim 33,3 L; gheave 25,1.15,.55 L; gcover 37,2.6; ghaul grow gpadL gpadR (boat/haul).

Suffixes: none = weapon at shoulder, `P` = weapon levelled, `B` = flag bearer, `S` (set `leg` only: idleS orderS readyS stepS marchS jogS runS) = sword out after the pilum is spent.

### 3.3 Differences that affect timing (T in s)
| set | values |
|---|---|
| axe | thrustH 1.3, thrust 1.25, butt 1.3; no aim/fire/reload |
| bow | aim 1.1, fire 1.2, reload 3.2, melee 1.15 |
| pik / swd / leg | thrust 1.1 / 1.05 / 1.05; H and butt 1.15 |
| spr / jav | thrust 1.05, H 1.18, butt 1.12 |
| jav / leg | aim 1.1, fire .95, reload 2.4, throw 1.45 |
| slg | aim 1.286, fire 1.05, reload 3.1 |
| rif | reload 4.4 + crew clips |
| cav, lan, hbw, hgn, hjv | idle idle2 7; walk 1.346 m/s,1.15; trot 3.307,.72; canter 5.977,.58; gallop 10.333,.5; charge; lgallop lwalk graze 8 (riderless); cutR cutL stab 1.15; guard 2; rear 2; gcutR gcutL 10.333 m/s,1.0; die 1.5; dieR 1.7 (rider falls, horse bones hidden) |
| hbw hgn hjv add | aim 1.1, fire 1.2, reload 3.2, gshoot gshootB 3.0 s (84 rows = 6 strides) |
| gun | idle; roll 8 rows,.4 s,.969 m/s; fire 40 rows,1.95 s, recoil -.90 m |
| chariots | idle 4.8 walk 2.3 trot 2.1 canter 1.8 charge/gallop 2.0 shoot/wshoot 4.5 gshoot 4.2 guard 3 die 2.75 |
| elephants | idle idle2 4.8; walk 1.5 s @1.204; trot .9 @2.236; charge .65 @4.128; mad 1.3 @4.128; guard; goreL/R 1.65; stomp 1.95; trumpet 2.55; shoot wshoot 4.5; die 3.65 |
| drv | idle idle2 walk trot canter stand sit die; lim: idle, roll .4 s @.733; tow: idle, roll .4 @.969, lift 12 rows .9 s |

`wwi` clips: idle idle2 walk jog run charge flee turn sideL sideR back | aim fire auto reload | crouch: cidle caim cfire cauto creload cduck cwalk crun | prone: pidle paim pfire pauto preload pduck crawl down up pdie | throw cthrow rgren | pistol: sidle saim sfire kidle kaim kfire swalk srun scrun swaim sraim | hip: haim hauto hkaim hkauto whip jhip rhip waim | MG/mortar crew: mgG mgF mgL mgS mgSF mgT carry moL moI | gun crew: gidle gwalk gpush gheave gcover gsit gbr gsh | bino cbino wave guard thrust butt parry parryB flinch duck cheer | dieF dieB dieS dieK dieT dieX hurt cdieF cdieB.

**Clip lengths that rules depend on** (put these in the C# sim or sim data, not in the view): hit moments 6.1, horse-archery release 2.3 s into `gshoot`, chariot/elephant bow cycle 4.5 s with release at phase .4445, gun recoil 1.95 s.

---

## 4. Skinning and instance row

### 4.1 Per-instance data (12 floats, `gfx.js:233`)
| attr | x | y | z | w |
|---|---|---|---|---|
| iA | world x | y | z | yaw |
| iB | `f0` row (integer) **+ fraction = torso twist code** | `f1` next row | `mx` 0..1 lerp f0->f1 | `look + seed`: floor = cloth variant (0 as painted, 1 red->green, 2 red->blue), fraction = per-man seed (`rnd*.98`) |
| iC | `pr` row of the previous clip **+ fraction = recoil code** | `pw` weight of previous clip | uniform scale | `< 8`: ground slope dy/dz; `>= 16`: packed seat tilt (4.3) |

### 4.2 Vertex algorithm (`gfx.js:89-133`)
```
NB = people [4,3,2,1][lod], guns [2,2,2,1][lod]
sk(row)  = sum_{i<NB} bone(row, J[i]) * W[i] / sum_{i<NB} W[i]
M = sk(int f0);  if lod<3 && mx>.01: M = mix(M, sk(int f1), mx);  if lod<3 && pw>.01: M = mix(M, sk(int pr), pw)
p = M*(pos,1);  n = mat3(M)*normal            (matrices are blended linearly, no re-orthonormalising)
foot soldiers only: twi(p, n, tw, fract(f0), fract(pr))
tlt(p, n, iC.w, scale)
world = Ry(yaw)*p + iA.xyz;  N = Ry(yaw)*n    (normalised in the fragment shader)
```
Twist weight `tw = sum w_i * tj(bone_i)` with tj = .42 for bone 1, 1 for bones 2..12 and 19, else 0.
```
twi(p,n,w,t,k):  if w<.01 return;  k*=w;  p.y += k*.055*max(p.z-.05,0);  p.z -= k*.034
                 if t<=0 return;  a=(t-.5)*3.4*w;  rotate p.xz and n.xz: x=c*x+s*z, z=c*z-s*x
```
Encoding: twist fraction `= clamp(angle/3.4+.5, .02, .98)`; 0 means none.

### 4.3 Slope and seat tilt
```
tlt, w<8 :  p.y += p.z*w;  p *= scale                      (shear along the body; n untouched)
tlt, w>=16: q=w-16; c=q mod 4; q=floor(q/4); roll=((q mod 2048)/2048-.5)*2pi; pitch=(floor(q/2048)/1024-.5)*pi
   c>0 hides legs inside a hull, before scaling: h = c==1 ? .47 : .94
     if c==1 && p.y<1.05 { p.x=clamp(p.x,-.225,.225); p.z=min(p.z,.34) }
     if p.y<h { p.y=h; p.x=clamp(p.x,-.17,.17); p.z=clamp(p.z,-.16,.14) }
   p*=scale; p = Rx(-pitch)*Rz(roll)*p; same for n
```
Encoder `M4.seat(m,x,y,z,h,c)` (`w1_mat.js:123`). **In Godot do not pack**: both cases are plain affine transforms, so put them in the instance transform (20.2) and pass only `c`.

### 4.4 Fragment features to rewrite by hand (`gfx.js:134-223`)
| Feature | Formula or rule |
|---|---|
| tint | `r=smoothstep(.035,.16,c.r-max(c.g,c.b)*1.75)`; look 1: mix to `(.13,.21,.10)*c.r*1.25`; look 2: `(.12,.16,.33)*c.r*1.05`; then `c *= .84+.30*fract(seed*13.7)` |
| dye | `l=dot(rgb,(.3,.55,.15))`; `i=int(fract(seed*29.7)*nc)`, `j = pair ? i : int(fract(seed*53.3)*nt)`; coat `c=mix(c, Dc[i]*min(l/cb,1.9), wc*.94)`; trousers likewise with tb, wt |
| skin | distance to `sk`; warm tone, less mud |
| moustache | probability by prefix: xb .10 xf .22 xd .05 xu .03 xi .16 xr .14 xj .20 xc .05 va .04 vb .09 vr .05 vc .02 vn .02 za .05 zb .07 zr .08 zc .02, else .46; none for ancient prefixes (`BARE` regex, line 89) |
| MED (ancient and medieval metal) | roughness +.17, albedo *.86 |
| kit parts (attribute aM, LOD0 only) | x crevice, y metallic, z roughness, w kind; w=255 -> old textured surface; else colour from vertex; kinds 0 painted/bare metal, 1 wood, 2 leather, 3 cloth, 4 skin, 5 rope, 6 horn, 7 fur, 8 glass; +32 = never muddy |
| far | LOD3: vertex colour only; LOD2 fades to vertex colour at mip 4.4..6.2; final saturation .88 |
| dirt | by bind-pose height, grows with `battleTime/900` |
| sides | double-sided, back faces darkened |

---

## 5. Placing and posing soldiers

### 5.1 Which LOD
Quality table `view.js:12-16`: `lod` = metres for LOD0/1/2 limits.

| q | lod | hero radius m | hero segments | corpses drawn | trees full detail | tree cards to | impostor N x F |
|---|---|---|---|---|---|---|---|
| low | 14,55,230 | 4 | 1.34 | 600 | 18 | 160 | 8x96 |
| mid | 32,140,480 | 9 | 1.6 | 1800 | 36 | 310 | 9x128 |
| high | 55,230,800 | 17 | 2 | - | 62 | 480 | 10x144 |
| ultra | 95,420,1400 | 30 | 2.6 | - | 110 | 720 | 12x160 |

`L[i] = lod[i] * (40/fov) * far * clamp(h/1000,.75,1.7)`; compare `dist/bl` with bl = 1 foot, 1.55 cavalry, elephants 2.2 (elj 2.1), chariots chs chq 1.75, chc che chm 1.7, chh cht 1.72, chn 1.8; guns use `L0*2.2, L1*2, L2*2`. Shadow mesh LOD: near cascade `dist<26*bl ? 1 : 2`, second cascade `dist<75*bl ? 2 : 3` (LOD0 never casts).

### 5.2 Transform per man (`view.js:103-118`)
```
j1=(rnd*91.7)%1-.5; j2=(rnd*53.1)%1-.5
X,Z = lerp(prev,cur,al);  yaw = lerpAngle(prev,cur,al)
formation jitter jt: foot .21, cavalry .42, 0 for garrison, generals, skirmishers, elephants/chariots:  X+=j1*jt; Z+=j2*jt
alive & not big: yaw += j1*(cav .12 | foot .17)           (gunners at a station: 0)
dead, age = now-t0: if fallSpeed v0>.6: slide m = v0*(big .24|cav .42|foot .30)*(1-exp(-3.4*age)) along dir
                    yaw += j2*(big .2|cav .5|foot 1.5)*min(1,1.1*age)
scale: foot .955+.085*rnd; cavalry .97+.06*rnd; big .955+.09*rnd
look+seed = look + rnd*.98;  Y = terrain height
slope (only when dist < min(L1,90)*bl*1.6): h=.45 foot|1 cav|2 big; s=(y(+h fwd)-y(-h))/(2h); cavalry Y = average of both
```
Gunners and bikes: the drawn position chases the station (6.6) at `min(1.5, .35+2.2*d)` m/s; closer than .28 m = arrived; while moving play `gwalk` (rammer `step`) with phase from distance, facing motion. Rearing horse offset chases at `min(5,1+1.6*d)` m/s.
Flag: carried by the living man closest to the formation centre, held at .21 m forward, 1.02 m up (times scale).

### 5.3 Playing a clip (`act.js:105-108`)
```
play(i,set,name,now,rnd):
  unknown clip -> 'idle'
  if clip changed:
     D = FADE[name] ?? .24
     first time: no fade
     if new == clip we are still fading from: reverse the fade: cT = now - D*(1-e/oldD)   (e = time since cT)
     else prevClip=old, prevFrame=current frame, cT=now, cD=D
  loop: f = (phase given ? phase : fract(now*(.92+.16*rnd)/T + rnd*7.3)) * n ;  f1 wraps
  once: f = clamp(t/T,0,1)*(n-1) ;  f1 clamps
  f0 = s+floor(f); mx = fract(f)
  x=(now-cT)/cD in [0,1): pw = 1-smoothstep(x); pr = prev clip row (held; but if both clips are locomotion, or both '?sh*' shooting clips, use prev clip at the same phase); else pw=0
```
FADE seconds: aim .14, aimK .2, fire fireK .05, thrust thrustH butt .10, parry parryB .08, cutR cutL stab .12, flinch .08, duck .12, order order2 .7, hurt .9, rear .16, dieF .10, dieB .09, dieS .10, dieK .12, dieT .08, dieX .05, die dieR .10, throw .22, idle .4, ready .32, guard .24, gidle gstaff .3, graze .8, default .24; fireK->reload .7. (WW1+ overrides exist in `w1_act.js`, same structure.)

### 5.4 WW1+ (`w1_view.js:37-53`)
Same as 5.2 with: foot height smoothed (rise 3.0..4.2 m/s, 2.0 when the step is over .5 m), corpse slide .26, slope clamped to ±.6 with half length .8 for prone and dead, `f0 += twist fraction`, `pr += recoil`. The weapon is a second draw with the same row (section 9).

---

## 6. Action selection before 1914 (`act.js`)

Inputs per man: alive, sim state `S` (idle march run charge aim fire reload ready guard kneel melee push thr), `t0` (state start), speed v, side-step code `mo` (2 fwd, 3 left, 4 right, 5 back), `sw` time to next blow, `foe`, `rnd` (rn), unit flags (`charge`, `engaged`, `state`, `form`, `still`, `fat`), last-event override `ov/oT` (1 flinch, 2 duck, 3 rear, 4 trumpet).

### 6.1 Blow timing
`HIT` (`act.js:4`): thrust .41, thrustH .43, butt .45, cutR cutL stab .42 s. The clip starts when `sw < HIT` at time `HIT-sw`, so the visual hit falls on the tick where the sim resolves the blow (sw wraps up). After the hit it plays on from HIT.

### 6.2 `man()` priority list (`act.js:46-71`)
1. Dead. Cavalry: horse dies -> `die`, only the rider -> `dieR`. Foot, q = rn*23%1, `how` 0 bullet, 1 explosion, 2 cannon; `fall` 1 back, 0 front, 2 side: cannon & fall 1 & q<.8 -> dieX; fall 1: q<.62 dieB else dieT; fall 0: q<.55 dieF else dieK; fall 2: q<.6 dieS else dieK. `dieB` with rn*71%1<.16 becomes `hurt` for 1.3 s < age < 12+30*rn.
2. State thr: `ready` before t0, then `throw`.
3. Melee: side-step clip `side*/back*`+`P` while shifting and no blow pending, else 6.4.
4. Side-stepping (mo>1, v>.12): suffix '' idle/march, `P` levelled, `B` bearer; mo 2 -> `step` (bearer `bmarch`).
5. Rear: ov 3 for 2 s.
6. Horse archer moving v>3.6 in aim/fire: `gshoot`, or `gshootB` when the target is more than 1.5 rad off the front; time c = 2.3 - timeLeft while aiming, 2.3 + age after release; phase aligned to the stride (per = T/6).
7. v>.25: gait (6.3); `phase += dt*clamp((v+lag)/K.v,.32,1.5)/K.T`; foot in formation pull their phase toward the unit phase `vph+(rn-.5)*(.26 line | .34)` at 1.1/s; `vph` advances at `clamp(v/K.v,.5,1.5)/K.T`.
8. Standing cavalry: idle / idle2 / guard / aim / fire / reload.
9. Artillery -> crew (6.6) or `gidle`; bearer `bidle`.
10. ov 1 for .85 s `flinch`; ov 2 for 1.35 s `duck` (idle or ready only).
11. State: aim/fire (kneeling `aimK/fireK` for skirmishers with rn<.6 or the front row of units with fire depth fd>2); reload: need = reload*(.86+.28*rn)*(1+.35*fatigue), q = timeLeft->progress; `inf` stretches the 12.4 s clip over q; rif jav slg play it once then `ready`; bow shows `ready` for the first 38 %; crossbow uses `span` time curve `span(x)` (`act.js:12`): x<.10 7x; <.60 .7+.95*(.5-.5cos(2pi*5*(x-.10)/.5)); <.70 .7+1.7*sm((x-.6)/.1); <.84 2.4+.6*(x-.7)/.14; else 3+1.2*(x-.84)/.16. ready (or cheer rn<.75), guard (pike rows behind the 4th stay `ready`), kneel.
12. Unit cheering & rn<.85: cheer / cheer2. Turning faster than .35 rad/s: `turn`.
13. Unit still for more than 5+2.5*rn s: order / order2 (rn<.3). Else idle.

### 6.3 Gait thresholds (m/s, hysteresis in brackets)
Foot: rout v>1.6 flee (fleeN when rn*17%1<.45); charging v>2.4 charge; run >2.8 (+.15/-.15); jog >2.12 (±.12); march >1.2 (±.1); step. Crew: gpush when pushing else gwalk. Bearer: brun >2.55.
Horse: >7.4 (±.3) gallop, or charge; >4.7 (±.25) canter (charge if charging); >2.3 (±.2) trot; walk.
Elephant: mad >1.5; charge 3.7, trot 1.95. Chariot: 7 / 4.4 / 2.3. Elephant/chariot archers: phase `fract(c/4.5+.4445)` with c = now - lastShot, active while c > -2.45; standing `shoot`, slow `wshoot`, chariot v>4.3 `gshoot`.
Loose horses (rider killed): run 7.2 m/s for 11 s (+4*w), walk 1.35 to 24 s (+6*w), then graze; clip fade .5 s.

### 6.4 `fight()` clip choice (`act.js:83-90`)
h = fract(rn*13.7 + n*.618), n = blow counter. Cavalry moving >3.4: gcutL/gcutR by side of the foe, rate clamp(.55..1.4). Cavalry standing: h>.8 stab, else cutL/cutR by side. Foot: h<.52 thrust, <.82 thrustH, else butt; foot shooters without bayonet (`nosq` and range, set inf): h<.22 thrust else butt. The victim plays parry (h<.5) or parryB for .7 s when the coming blow is under .26 s away and he has more than .5 s to his own.

### 6.5 Dodge events
Bullet death: neighbours within 1.9 m (cannon 3.4 m) of the same side, chance .42 (.55): flinch or duck. Cannonball ground hit (size>.9): within 6 m, chance .5 duck. At most one per 1.4 s per man, only when idle, ready or guard. Enemy unit routs: units of the winning side cheer (**two-side assumption**, 23).

### 6.6 Gun crews (`act.js:92-103`)
6 men per gun, role c = index%6. Gun-local coordinates: right is -x, left +x, +z = muzzle; third value = facing relative to the gun.

| station | value | station | value |
|---|---|---|---|
| ram | -.55, 2.30, pi/2 | vent | -.42, -.81, .9 |
| stand | -.95, 2.15, pi/2.4 | touch | .74, -1.25, -.75 |
| load | .52, 1.93, -pi/2 | aim | .02, -3.25, 0 |
| brk (breech) | -.44, -.95, .75 | feed | .40, -1.45, -.12 |
| heave[0,1] | ∓.92, -1.2, 0 | back[0,1] | 1.75,-2.5,-.1 / 1.45,-.75,-.25 |
| rest[0..5] | -1.2,1.3,0 / 1.2,1.3,0 / -.72,-1.35,0 / .92,-1.55,-.2 / -1.25,-3.1,.1 / 1.9,-3.5,-.1 | | |

Muzzle-loader timeline, t since shot, r seconds to the next shot, q = reload/17.5: t<.95 cover (`gcover` from 1.5 s, igniter `gtouch` from .98); t<2.3 two men heave the gun back; r>11.8q sponge; 11.8..8.8q load; 8.8..5.2q ram; r<4.4 aim; r<1.5 cover ears, igniter touch at .98-r. Breech loader (`bl`): breech man and loader only. Machine gun (`mg`): crank, magazine, aimer.
Gun recoil offset z(t): 0..25 % `-.9*sm(t/.25)`, hold to .95, back over 1.0 s (total 1.95); scaled by unit `rc`.

---

## 7. Action selection 1914-1980s (`w1_act.js`)

Set `wwi` for everybody. Posture `sta` 0 stand, 1 crouch, 2 prone -> prefix '' / `c` / `p`. Weapon family: `p` pistol, `h` hip-fired (flamethrower, Villar Perosa), else `r`.

| Order | Condition | Clip |
|---|---|---|
| dead | prone pdie; crouched cdieB/cdieF; else as 6.2 | |
| throwing | state thr | throw / cthrow from t=.48 (release) |
| melee | sword `dao`: `throw` used as an overhead cut from 1.08 s; else thrust .41 / butt .45 as 6.1 | |
| posture change | to prone: `down` .86 s (clip t+.09); from prone: `up` .74 s (x1.35 speed to standing) | |
| moving v>.22 | unset gun: carry (mg, mortar), gpush (first 4, v>.3), gwalk; prone crawl; crouch scrun (pistol), crun >1.75±.15, cwalk; rout flee >2 else walk; **firing on the move** (`wT>=0`): pistol sraim >2.3±.15 / swaim, others rhip >3.15±.15, jhip >1.95, whip or waim; charge >2.7; run >3.05±.15; jog >1.95±.15; walk; pistol srun/swalk; `phase += dt*clamp(v/K.v,.4,1.55)/K.T` | |
| just fired | rifle grenade rgren from 1.38 for .86 s; hip hauto .5 s (flamethrower 1.15); pistol sfire .8; smg, lmg auto .42; rifle fire 1.35 (.5 for `gar` and anti-tank rifles) | |
| cheer / wave / officer | cheer rn<.8; wave 1.8 s after a new order; officers bino 42 % and wave of an 8 s cycle | |
| state | aim caim paim saim haim; reload: n = max(1,round(T/3.3)) cycles of the clip mapped 0..3.2 s | |
| suppressed | prone/crouched and (ducked or suppression>34): pduck / cduck | |
| idle | pidle cidle sidle kidle; turn >.6 rad/s; idle2 when rn<.34 | |

Twist: target = clamp(aimYaw-bodyYaw, -1.1, 1.4), approach rate min(1, 9*dt), max 4.5 rad/s, only for clips waim whip jhip rhip swaim sraim aim saim haim.
Recoil: `kf = (smg .5 | lmg .75 | 1) * (r<.03 ? r/.03 : exp(-(r-.03)*(burst ? 16 : 9)))`, r = time since last round of the burst; BURST [rounds, interval s]: lew 4,.11; cha 2,.23; m08 4,.115; bar 3,.11; mp 4,.12; vil 8,.042; hmg 5,.115 + `BURST2/3` in `w2_arms.js/w3_arms.js`.
Clips in which no hand weapon is drawn (`BARE`, line 5): mgG mgF mgL mgS mgSF mgT carry moL moI gidle gwalk gpush gheave gcover gsit gbr gsh bino cbino.

Crew stations (`w1_act.js:57-61`, gun-local x,z,facing): MG gunner 0,0,0 mgG/mgF; loader -.64,-.30,.95 mgL; on a parapet 0,-.62,0 mgS/mgSF and -.78,-.42,.72 mgT; mortar loader -.50, muzzle.z-.03, pi/2 moL; mortar second .72,-.18,-1 moI; field gun layer .45,-.78,0 gsit; breech -.52,-.98,pi/2 gbr (t-.55); shell man .10,-1.72,0 gsh (t-1.5); fourth .95,-2.5,-.6 moI.

---

## 8. Cues (sound/effect moments inside clips)

Fired when clip time passes the mark; only for men within `max(0, 70-max(0,camHeight-8)*1.6)` m; at most 48 queued (`act.js:7-10,20`).

| clip | s -> cue |
|---|---|
| aim / aimK | .24 cock / .4 cock |
| reload (inf) | 1.5 pouch, 3.6 pan, 4.4 butt, 5.5 rod, 6.8 rodin, 8.4 8.82 9.24 tamp, 9.5 rod, 10.9 rodin, 12.1 slap |
| gram / gload | .6 sponge, 1.25 1.75 ram, 2.35 sponge / 1.9 load |
| dieF dieB dieS dieK dieT dieX | .95 fall / .8 / 1.1 / .45 knee + 2.0 fall / .95 / .75 |
| die / dieR / rear | .12 neigh + .95 horsefall / .95 fall / .12 neigh |
| duck / span | .25 knee / 1.75 crank, 2.95 pouch, 3.65 cock |

Set overrides: elt elj die .1 bara 1.7 bigfall, goreL/R .35 gruff, stomp .8 bigstep, trumpet .35 bara; bow aim .3 draw, reload 2.1 pouch; hbw aim .3 draw, reload 2.2 pouch; rif aim .24 cock, reload .7 bolt 2.0 pouch 3.5 bolt; other melee and chariot sets none.

---

## 9. Weapons in hand

- **Before 1914** the weapon is part of the unit pack, bound to bone 19 (and 22). Nothing to attach.
- **1914 on** soldiers have empty hands. The weapon is a separate mesh drawn with the same instance row, bone 19 only: `p = bone(row,19)*pos`, twist weight 1, then the same slope/yaw/scale (`w1_mat.js:8-9 ARMV`, `Rigs.arm(key,geo,animTex,bone=19)`). The flamethrower tank `pack` uses bone 2.
- Weapon space: **+y muzzle, +z up, origin = right-hand grip**. Builder space is +z muzzle, +y up, +x left; `grip()` applies `(x,y,z)->(-x,z,y)`.

`armGeo(k)` (`w1_gun.js:54`; `w2_gun.js` and `w3_gun.js` extend tables R rifles, A automatics, H hi-detail, SN, PST, ACT, MAGS, NZ). Import order: `w1_gun.js`, `w2_gun.js`, `w3_gun.js`.

| Key form | Meaning |
|---|---|
| `<k>` | normal mesh |
| `h_<k>` | near version (hero range*1.06); falls back to the normal one |
| `b_<k>` | bayonet of rifle k (`BAY(k)` returns the key or null); drawn on charge/melee within 3.4*L0 |
| `s_<k>` | with telescope |
| `lo` | generic far rifle beyond 1.15*L1; pistols are not drawn there |
| `pack` | flamethrower tank |

Key resolution: `armKey(ALIAS[a]||a, nat2)`; `'snp' -> 's_'+SN[nat]`, `'pst' -> PST[nat]||'pstA'` (`w1_gun.js:49`). ALIAS (`w3_arms.js:29`): t69r->rpg7, hn5->sa7, jvl->blp, mor51->mor2.
Keys: WW1 smle leb ber g98 k98 m17 m03 car mos m95 lew cha m08 bar mad szl mp18 vil sho flm pstR pstA pstL atr; WW2 crb g43 svt bren sten tho piat boys mor2 fm24 ma38 mg34 mg42 mp40 stg pzs br2 m19 baz bd30 mab sol brx dp pps ptr mr50 t96 t100 t97 t89 zb hjg c96 dao t27 pst3 pstT pstN pstC gar ari mas fst (list from code reading; enumerate at bake time); Cold War m16 m79 m60 m249 m40 m24 law drg stn slr stl l7 cg l85 l86 l96 l80 blp akm rpk rpd pkm svd rpg7 rpg2 sa7 igl t56 sks pstM.
Corpses keep the weapon for 150 s, or as long as they are within 90 m.

---

## 10. Refined near meshes ("hero" tier)

Purpose: replace LOD0 within the hero radius (5.1). Guns: `refine` twice, r*1.5. People: tier 0 inside r (cavalry 1.5r, big 2.4r), max 420 instances; tier 1 inside sqrt(.18)*r, max 160 (`gfx.js:226-234`). Built in a worker the first time a unit gets close.

`kit_run.js:11 run(job)`, pure JS, callable on the main thread after `await load()`:
```
job = { k, e: meta.lods[0], buf: ArrayBuffer (blob up to the end of LOD0 indices), cav:0|1, big:0|1,
        lv: tier?2:1, seg: tier?2.4:1.3, cfg:null, meta:{sk,dye,bones},
        px: { S, c: RGBA S*S colour, n: RGBA S*S normal, f: RGBA 512*512 colour } }        (px as built in kit_w.js; image stretched to S x S, S = image width)
returns { g:{ attributes:{ position f32x3, normal i16x4 snorm, uv u16x2, color u8x4, aJ u8x4, aW u8x4, aM u8x4 }, index, userData:{stk,pl} }, log, n1 }
```
Order: `tidy` -> split into connected parts -> each module `plan` (horse gun blade shd gear mod hat body cloth: find old weapon, hat, shoes, straps; drop them; add builder-made replacements, bevel 1.4 mm) -> remove dropped triangles -> `hires` = `lv` passes of 1->4 subdivision with bulged edge midpoints (`hires.js:6-28`) -> `aM`=(0,0,0,255) -> module `post` (cloth folds, strap thickness) -> append parts -> `hair(o,0)` for cavalry -> `fur` on bearskins (2600 tufts), plumes 900, 420. Elephants and chariots: subdivision only. `log` lists failed modules.
Triangles: tier 0 about 35-60k, tier 1 above 120k per man [E]. `KS.ms` in the running game logs `[k,tier,ms,tris]`.

`hires.js` (about 40 lines) is worth porting to C#: it needs only the pack and gives 4x triangles for guns, elephants and men without storing anything. The kit modules (about 900 KB of JS) are not worth porting: bake.

---

## 11. Horse teams (`v_team.js`, `limber.js`)

Data: `towOf(kindId, KIND)` -> spec `{s:'n'|'o'|'m' team type, f, rn, lm?, ...}` from `TW`/`TWW` tables (`limber.js:7-24`).
Models: horse i -> m: dm_m; o: i%3==1 ? dh_d : dh_c; n: (f==2 && i even) ? dh_n : ((i>>1)%2 ? dh_p : dh_o). Limber `lm||'lm_'+gun(without _gun)+(f==1?'1':'')`. The driver is `<artillery model>@drv`: the normal foot pack drawn with set `drv` at the horse's transform (bones 0..21 are the rider).
Geometry constants: pair pitch 2.75 m, gun axle to trail eye 2.40, hook .28, turning radius 4.2 (`limber.js:25`), half spacing of a pair .56.
Horse gait by speed .15 / 2.35 / 4.5 (walk, trot, canter), phase clamp .45..1.6, fade .32 s. Limber wheels: phase += v/(v_roll*T_roll)*dt. Gun on hook: clip `tow` lift .8 s, then `roll` backwards, slope -(hookY-Y)/2.38.
Ropes: thin tubes along a catenary `y -= sag*4t(1-t)`, from (±.345,1.125,-.60) to the next horse's (±.375,1.16,.36); lead reins use `drv.pt`.

---

## 12. Procedural builder (WW1 and later) and its materials

All WW1+ guns, vehicles, aircraft, hand weapons and shells are made by class `B` (`w1_geo.js:14-55`): box, loft, cyl, lathe, tube, bar, wire, extr, wheel, track... It has no dependency on WebGL; the repository already ran it headless.

### 12.1 Output of `b.out()`
| field | type | per vertex |
|---|---|---|
| p | f32 | 3 position |
| n | i8 snorm | 4 |
| c | f32 | linear r,g,b, **material id** |
| u | f32 | plate u, v, plate width, height. width>0 rivets along the edges; 0 rivets on a 1.04x1.6 m grid; -1 none; <-8 decal quad only; **h = -7** marks bevel strips |
| d | f32 | decal du, dv, radius, kind; for track plates (material 2): dx,dy,dz of one plate pitch, 1 |
| i | u16/u32 | indices |
| nv | int | vertex count |

`BQ={bev:1,seg:2}` (`bevel.js`): round parts get `round(n*seg/2)*2` sides, max 72. `bevel(g,e)` returns the same struct with chamfer strips; e: rigid parts .013 m, hand weapons .0035 (0 for `h_`), kit .0014, armGeo's own `fin` .0012. **Set BQ before calling any geometry function; caches are keyed by seg.**
`track plates`: vertex shader adds `d.xyz*fract(platesRolled)`; `platesRolled = -odometer/plateStep`.

### 12.2 Materials (from `FS`, `w1_mat.js:58-84`)
| id | name | rough | metal | look |
|---|---|---|---|---|
|0|paint|.58|wear*.5|camouflage, rivets, plate seams, worn edges (bevel strips lose paint first, rough .46), rust, mud|
|1|gun metal|.36+.25n|.85|albedo*(.75+.6n)|
|2|track|.55|.45|heavy mud 1.6|
|3|wood|.50|0|stretched grain noise, albedo*.74|
|4|cloth/canvas|.82|0|ribs spaced u.z, translucent .30; lozenge print when camo k=2|
|5|rubber|.92|0|mud 1.3|
|6|glass (opaque)|.10|0| |
|7|brass|.38+.2n|.8| |
|8|leather|.80|0| |
|9|sandbag|.95|0|weave|
|10|dark hole|1|0| |
|11|iron|.62|.6|rust|
|12|plywood|.36|0|grain|
|13|earth|.98|0|uses ground colour|
|14|skin|.6|0| |
|18|stone|.9|0| |
|19|concrete|.93|0|.42 m board marks, stains, moss|
|20|puddle|.06|0|animated ripples|
|21|clear glass|.07|0|separate transparent pass; `twin()` splits it (`w1_mat.js:92`, not exported: copy the filter "material of first index == 21")|

`n` = tiling noise. Instance values: seed, burn 0..1 (soot, rust), platesRolled, mud 0..1. Camouflage uniforms per part from `camo(key)`: `{a,b,c}` colours, `k` 1 blotches, 2 lozenge cloth, 3 bare aluminium (fraction of k biases the third colour), `s` noise scale (default .23), `e` black edges, `o` offset. A paint vertex takes camouflage only if its colour equals `a` within .012.
Decal kinds (`w1_mat.js:18-57`): 1-6 roundels, 7 8 14 crosses, 9 white-red-white, 10-13 stripes, 15 white star, 16 red star, 17 yellow star, 18 sun of China (KMT), 19 hollow triangle, 20-22 RAF, 23/39 US star and bars, 24 red disc, 25 star in ring, 26 fasces, 27 white cross, 28 British Pacific, 29/100 fin flash, 30 rudder stripes, 31-33 PRC, 34 Vietnam, 35 Soviet, 36 US low-vis, 37 UK low-vis, 38 arrow, 40-99 digits (units digit = number, tens 4 white 5 red 6 black 7 yellow 8 blue 9 red with white rim).

**Port choice:** keep this as one Godot spatial shader with the data in CUSTOM channels (19.3). The functions `badge`, `star`, `loz`, `SG` translate almost 1:1. Simpler fallback: vertex colour + material id only, and decals from a baked 4096 atlas (render `badge()` for every kind into 256 px cells).

---

## 13. Vehicles

Entry: `VE = import('./w1_veh.js')` (delegates to `w2_veh.js`; `w2_aa.js`, `w3_veh.js`, `w3_vehs.js` add to the table `V2`).
```
VE.pose(k, m, {nat, ang[], odo, st, rec[], brk:[l,r], gm, dr[], tm}) -> array of [partKey, matrix12, platesRolled, mud]; .t = turret matrix, .mz = muzzle points
VE.part(partKey) -> builder struct;   VE.camo(partKey) -> camouflage
```
| Vehicles | keys |
|---|---|
| WW1 (`w1_veh.js:69-78`) | mk5 mk5f whi ft ftm sch a7v lan aus jun |
| WW2 | she fir m10 m5 m3a3 cro chu mat car r35 s35 b1 p3 p4 stg3 pan tig s251 m8 p178 s222 ab41 ba10 m13 sem l6 t34 t85 kv1 is2 su76 t26 vic tk94 ha95 chi shi |
| WW2 AA | m16 cruaa sdk7 gaz t94a dov laf frd |
| NATO | m48 m60 m60a3 m551 m113 m113a m42 m163 m1 m2b cen chf chf10 ch1 sal f432 war scm rap |
| East | t55 t54 t59 t62l t62 t62m t69 t79 pt76 t63a b60 b80 bmp1 w86 bmp2 k531 w531 z57 t80a sp65 z4 tung t72 t80 |

Part keys: WW2+ `k/hull/nat`, `k/trk/nat` (both tracks), `k/tkl|tkr` one good track, `k/tbl|tbr` broken track, `k/rw|rx` road wheel (outer/inner of interleaved), `k/sp`, `k/id`, `k/rl` return rollers, `k/tur`, `k/gun`, `k/gun2`, `mg/<type>/nat`, `k/whl/nat/i`. WW1 `b/hull/nat[/f]`, `b/trk`, `b/tkl..`, `b/tur`, guns g57 g57a g37 g75 mgh mgm, wheels w1 w2.
Rig data in `V2[k]`: `T` {x inner x, w width, th thickness, rz[] road wheel z, rr radius, ry, sp [z,y,r], id [z,y,r], rl[] roller z, st plate step (.15), il interleave x, n teeth}; `tur` [x,y,z] turret ring; `gp` gun pivot on turret; `gun` [calibre m, length m, opts]; `g0` hull gun; `gun2`,`g2`; `mg` [[x,y,z(,anything = on turret)]]; `mgk` types; `wh` [[x,z,r,w]]; `bz` barrels of AA guns.

Assembly (`w2_veh.js:156-160`): wheel matrix = `m * pose(0,Y,z,0,-odo/r)`; turret `t = m*pose(tur, ang[0])`; weapon i = `(onTurret ? t : m)*pose(q, onTurret ? (q.z<-.4 ? pi : 0) : ang[i], pitch dr[i])`; recoil shifts by -rec[i] along z; wheeled: front wheels yaw by `st`, right side turned by pi. Weapon order: main gun, second gun, then mgs; it matches `VEH[k].w`.
`M4.pose(x,y,z,h,p,r) = T*Ry(h)*Rx(-p)*Rz(r)` (p>0 = nose up, r>0 = right side down).

Placement (`w1_view.js:68-71`): 7 samples per track at ±.42 width over 80 % length; upper support line through the samples -> height, pitch slope, roll slope; smoothing `1-exp(-7dt)` (angles *.7); recoil .28 m fading over .5 s; knocked-out weapon droops -.35 (gun -.11). Wrecks: burn from fire/soot, turret toss matrix `tm`, `brk` for broken tracks.
Extras: `stow(hull,k)` (`stow.js:7`) puts crates and tools on hulls of `W2K` vehicles that have no visible crew seats (`SV`), applied in `WView.put` (`w1_view.js:25`). Hit boxes `BOX[k]={h,t,u}` (`w1_box.js`) and seats `SV` (`v_veh.js:5`) are data for the sim/vehicle spec.

**Nation codes.** `nat2 = NW[kind.slice(0,2)]`: wb gb, wf fr, wd de, wu us, wi it, wr ru, wa ah; xb gb2 xf fr2 xd de2 xu us2 xi it2 xr ru2 xj jp2 xc cn2; va us6 vb gb6 vr ru6 vc cn6 vn vn6 za us8 zb gb8 zr ru8 zc cn8. Paint overrides `PNT`: m60a3 and m163 us8->usm, t79 cn8->cnp.
**Web bug found by reading (not run):** `NAT(n) = n.endsWith('2') ? n : NT[n]||'gb'` (`w1_view.js:143,70`) turns every Cold-War code into `gb`, and `w2_veh.js:136` then falls back to `us2`. So on the battlefield all Cold-War ground vehicles appear to get WW2 US olive and no national turret mark. The Soviet and Chinese turret numbers, stars and the `us8`/`gb8` camouflage exist in the code but are unreachable this way. In the port **pass the real code** (`us6`, `ru8`...).

---

## 14. Crew-served guns

Pre-1914 guns are packs with 2 bones and set `gun`. WW1+: `gunGeo(k)` = `F[k]()` (`w1_gun.js:311`; extended by `w2_mount.js:35`, `w3_gun.js:228`). Enumerate `Object.keys(F)` **after** importing all three; `GUN8` lists only WW1.
```
{ pv:[x,y,z] trunnion, parts:{ base, top, tube?, wh?, bog?, bcl? }, mz:[..] muzzle in top space, wheels?:[..], wr? wheel radius, rec? recoil m, field?, tr? trail length, mor?, piv? }
```
Pose (`w1_view.js:57-64`): base on terrain; `top = m*pose(pv, yaw, elevation)`; `tube` = top shifted by -rec*rc with rc 0->1 in .16 s, back between .3 and 1.5 s; wheels -odo/wr; whole gun hops -.03 m for .4 s (not pivot guns). Elevation: MG aims at the target, clamp to [-.25, .35]; mortar 1.12-.00055*D clamp to [.80, 1.12], kick .05 m for .35 s; howitzer .18+.0006*D clamp to [.25, .62]; flat guns .00006*D + slope, clamp to [-.08, .24]; rocket launchers .30+.00045*D clamp to [.35, .85]. `bog` = travelling bogie, `bcl` = closed base (pivot guns not set up).
Keys: WW1 wb_vic wd_mg8 wf_hot wu_brw wi_fia wr_max wa_sch ww_stk wd_mw wr_mor wa_mw wb_18p wb_h45 wf_75 wf_155 wd_77 wd_105 wi_75 wr_76 wr_122 wa_8 wa_100; WW2 xd_mg42 xi_b37 xj_92 xc_m24 xb_m3 xr_120 xb_6p xb_17p xf_25 xf_47 xd_p40 xu_57 xi_47 xr_45 xr_zis xj_47 xc_37 xj_70 xb_25 xd_105 xu_105 xr_122 xj_75 xj_105 xc_75 xd_88 ...; Cold War va_m2 va_106 va_81 va_m102 vb_bof vb_gpm vb_wom vb_81 vb_l5 vr_dsk vr_b10 vr_82 vr_d30 vr_sag vr_t12 vc_54 vc_75r vc_82 vc_85 vn_dsk vn_75r vn_82 vn_zpu vn_122 za_m2 za_mk19 za_81 za_tow za_m198 zb_gpm zb_mil zb_81 zb_l118 zr_nsv zc_77 zc_82 zc_hj zc_h8 ... `KIND[*].gun` names the one a unit uses.
There is also a small `crate` mesh in `w1_view.js` (not exported).

## 15. Shells and grenades
`shGeo(k)`, table `SH` (exported, `w1_gun.js:319`, `w2_gun.js:94`, `w3_gun.js:188`): mills stk rg14 rg mor bomb f1 oto gam hhl rgt rpg t99 bnd rk0 rk1 rk2 fst rkA rem pg7 pg2 rkL hea ffar g40 m67 l2 rgd rkg + missile bodies named by `MSL[..].s`. Drawn with `M4.pose(x,y,z,heading,elevation,roll)`; bombs and mortar shells scale `clamp((kg/11)^.33*.62,.5,1.25)`; hand grenades spin -8.5 rad/s.

---

## 16. Aircraft and helicopters

`PL = import('./w1_pln.js')`; needs `w2_pln.js`, `w2_bmb.js`, `w3_pln.js`, `w3_hel.js` imported.

| Call | Result |
|---|---|
| `PL.real(k)` | `{g builder struct with clear canopy, s:[[headX,y,z,yaw,gunner?]..], f:[halfWidth,y0,y1]}` - **use this one** (land battles seat real figures) |
| `PL.part('k/body')`, `PL.part('k/prop')` | body with modelled dummies / propeller |
| `PL.PROPS[k]` | [[x,y,z,radius,blades]..] |
| `PL.camo(key)` | camouflage |
| `PL.pose(k,m,{run,spin})` | part list; running propellers are a blurred disc drawn by the view |
| `body(k,mask)`, `piece(k,bit)` (`v_acut.js:21-22`) | wreck: airframe minus / only 1 left wing, 2 right wing, 4 tail; needs `AB[k]` (`air_box.js`) |

Keys: WW1 cam dh4 dhu spa bre dva hal han nie alb bra cap ily; WW2 spi typ d52 b69 b109 f190 stu p51 p47 c202 s79 yak il2 ki43 a6m ki51 p40 haw sb2 lan b17 pe8 p108 f222 h177 mos b25 j88 pe2 leo ki21; jets f4 a1 b52 hun can vul m21 su7 i28 t16 m17 j6 f16 a10 f111 har tor m29 su25 su24 t22m q5 b52g vul8 (+ variants m21v j7 h5 h6); helicopters uh1 uh1c ah1 ch47 ch47b ch47d uh60 s70 ah64 wes sco lyn mi4 mi4v z5 mi8 mi8m mi24 z9 gz. The table `P` is also extended by the naval files (`nv_pln.js`) if those are imported.

Helicopters (`w3_hel.js:142-181`): `PL.pose` -> `hpose(k,m,{sp:[angle..],rm ramp 0..1,mk lost parts bits (4 tail boom, 8 main rotor, 16 tail/second rotor),gr gear})`. Rotor spec `ROT[k]` = [[id 'm'|'t'|'n', x,y,z, R, blades, chord, revs/s, dir, isTail?, cant?]]. Parts `k/body`, `k@m/body`, `k@t/body`, `k@n/body` (ch47 rear), `k@r/body` ramp, `k@l`,`k@q` clam doors, `k@g/body` gear (mi24 z9). Seats `CRW[k]`, `PAX[k]` = [clip, x, feetY, z, yaw, role P/C/G]; door guns `DG` + `dgun(type)` (`v_air.js:75`).

---

## 17. Trees

`tree3.js`: `SPEC[k]` parameters; `build(k)` (`:62`) returns
`{k,o,L:[[wood,leaf] LOD0,[wood,leaf] LOD1,[wood,leaf] near shadow,[wood,leaf] far shadow], cy,sx,sy,h}`.
Species: oak oak2 ash aspen poplar willow pine bare olive thorn fruit mulb fir larch sugi cypress palm bamboo bush maq thornb sage dry hedge fern ichu cact agave.
Geometry attributes: position f32x3, normal i16x4, uv f32x2, colour u8x4 (R ambient light, G per-card random, B 0..1 along the card for flutter, A 1 leaf / 0 dead). LOD0 leaf card = 3x3 vertices (8 tris); LOD1 card = 2 tris with every 3rd-4th card enlarged 1.55-1.72. Oak: 3500 cards = about 28k leaf tris at LOD0, 1.75k at LOD1 [R]. Deterministic (seeded by name).
Leaf textures: `twig(k,S,an)` (`twig.js:73`) -> `{c,n}` DataTextures RGBA8 S x S (S 512-1024) with coverage-preserving mips, drawn on a canvas; `SAME={oak2:oak,bush:haw,hedge:haw}`. Bark tint table `tree3.js:15`.
Distances: full mesh to `tree0*clamp(sqrt(h/13),.26,1.12)`, cards to `treeR*(same kind of factor)`, then octahedral impostors N x N frames, F px each, two targets (colour, normal with AO). Rebake impostors in Godot from the exported meshes.
Older static sets `trees.b64.json`, `tree2/t2_{a,b,c}.json` + `assets/tree2/*.webp` (15 files, 3.9 MB) are still in the folder; who uses them: see the terrain spec.

---

## 18. Baking plan

### 18.1 What needs the browser at all
| Source | Browser needed? |
|---|---|
| Unit packs (geometry, animation) | **No.** JSON + base64; a C# console tool converts them. Exceptions: dye.js recolour (needs canvas), `tidy` and `hair` (pure JS; run in browser or port, about 40 lines each) |
| Procedural guns, vehicles, aircraft, hand weapons, shells, trees | Yes, any JS engine; no WebGL. Leaf textures need canvas 2D |
| Refined tier 0/1 | Yes (canvas to read pixels; all else pure JS) |

### 18.2 Setup
1. Copy `game/` to a work folder; put `three.module.js` and `three.core.js` 0.182 next to it and point the importmap of a new `bake.html` at them (the original loads three.js from a CDN, `index.html:103`).
2. Serve over http (ES modules do not load from `file://`). A PowerShell `HttpListener` on `http://localhost:8123/` is enough: GET = file (`.js` as `text/javascript`), `POST /dump/<path>` = write body to `bake/<path>`. Reject `..` and bind only to localhost.
3. `bake.html` runs the loops below and POSTs binary. Do them one after another; free results between items.

### 18.3 Dump code (skeleton, checked against module exports, not executed)
```js
import {BQ,bevel} from './js/bevel.js';
import * as G1 from './js/w1_gun.js'; import './js/w2_gun.js'; import './js/w3_gun.js'; import './js/w2_mount.js';
import * as VE from './js/w1_veh.js'; import './js/w2_aa.js'; import './js/w3_veh.js'; import './js/w3_vehs.js';
import * as PL from './js/w1_pln.js'; import './js/w2_pln.js'; import './js/w2_bmb.js'; import './js/w3_pln.js';
import * as HEL from './js/w3_hel.js'; import * as CUT from './js/v_acut.js'; import {AB} from './js/air_box.js';
import {W2K} from './js/w2_veh.js'; import {SV} from './js/v_veh.js'; import {stow} from './js/stow.js';
import {M4} from './js/w1_mat.js'; import {KIND} from './js/data.js'; import {NW,VEH,AIR,ARM} from './js/w1_arms.js'; import {ALIAS} from './js/w3_arms.js';
import {build,SPEC} from './js/tree3.js'; import {twig,SAME} from './js/twig.js';
import {Loader,geo} from './js/gfx.js'; import {tidy} from './js/hires.js'; import {hair} from './js/mane.js'; import * as KR from './js/kit_run.js';
const post=(p,b)=>fetch('/dump/'+p,{method:'POST',body:b});
BQ.bev=1; BQ.seg=2;                                              // before anything is built

// one builder struct -> blob: u32 nv, u32 ni, f32 p[3nv], i8 n[4nv], f32 c[4nv], f32 u[4nv], f32 d[4nv], u32 i[ni]
const enc=g=>{const h=new Uint32Array([g.nv,g.i.length]);return new Blob([h,g.p,g.n,g.c,g.u,g.d,Uint32Array.from(g.i)])};
const safe=k=>k.replace(/\//g,'~');

// vehicles: part list comes from pose() itself
const pairs=new Set; for(const k in KIND){const q=KIND[k]; if(q.cls==='veh') for(const v of [q.vh,q.pair].filter(Boolean)) pairs.add(v+'|'+NW[k.slice(0,2)])}
const seen=new Set, rig={};
for(const s of pairs){const [v,nat]=s.split('|'), Z=[0,0,0,0,0,0,0,0];
  for(const brk of [[0,0],[1,1]]){
    const wwi1={ft:1,ftm:1,sch:1,a7v:1,lan:1,aus:1,jun:1}[v];
    const L=VE.pose(v,M4.id(),{nat:wwi1?undefined:nat,ang:Z,odo:0,st:0,rec:Z,brk,dr:Z});
    rig[s+(brk[0]?'|b':'')]={parts:L.map(e=>[e[0],e[1],e[3]??1]),mz:L.mz};
    for(const [key] of L){ if(seen.has(key)) continue; seen.add(key);
      let g=VE.part(key); if(/\/hull/.test(key)&&W2K.has(v)&&!SV[v]) g=stow(g,v);
      await post('veh/'+safe(key)+'.bm',enc(bevel(g)));
      rig['camo:'+key]=VE.camo(key); }}}
await post('veh/rig.json',JSON.stringify({rig,V2:VE.V2,HT:VE.HT,SV}));   // JSON.stringify drops the builder functions
// guns
for(const k in G1.F){const q=G1.gunGeo(k); for(const p in q.parts) await post(`gun/${k}~${p}.bm`,enc(bevel(q.parts[p]))); await post(`gun/${k}.json`,JSON.stringify({...q,parts:Object.keys(q.parts)}))}
// hand weapons: every rifle, automatic, their bayonet, scope and near version
const arms=new Set(['lo','pack','h_pack']); for(const k of [...Object.keys(G1.R),...Object.keys(G1.A)]){arms.add(k);arms.add('h_'+k);if(G1.BAY(k))arms.add('b_'+k)}
for(const k of [...Object.values(G1.SN)]) arms.add('s_'+k), arms.add('h_s_'+k);  for(const k of Object.values(G1.PST)) arms.add(k), arms.add('h_'+k);
for(const k of arms){try{const g=G1.armGeo(k); await post('arm/'+k+'.bm',enc(k[1]==='_'&&k[0]==='h'?g:bevel(g,.0035)))}catch(e){console.warn(k,e)}}
// shells
for(const k in G1.SH) await post('shell/'+k+'.bm',enc(bevel(G1.shGeo(k))));
// aircraft
for(const k in AIR){ if(HEL.isHel(k)) for(const e of PL.POSE[k](k,M4.id(),{sp:[0,0],rm:0,mk:0,gr:1})) await post('air/'+safe(e[0])+'.bm',enc(bevel(e[0]===k+'/body'?PL.real(k).g:PL.part(e[0]))));
  else { const r=PL.real(k); await post('air/'+k+'.bm',enc(bevel(r.g))); if(PL.PROPS[k]?.length) await post('air/'+k+'~prop.bm',enc(bevel(PL.part(k+'/prop'))));
         for(const b of [1,2,4]) if(AB[k]) await post(`air/${k}~cut${b}.bm`,enc(bevel(CUT.piece(k,b)))); if(AB[k]) await post(`air/${k}~core.bm`,enc(bevel(CUT.body(k,7)))) }
  const r=PL.real(k); await post(`air/${k}.json`,JSON.stringify({seats:r.s,f:r.f,props:PL.PROPS[k],camo:PL.camo(k+'/body'),rot:HEL.ROT[k],crw:HEL.CRW[k],pax:HEL.PAX[k],dg:HEL.DG?.[k]})) }
// trees: BufferGeometry -> attribute dump; twig textures: .image.data
// units: dyed packs and cooked meshes
const ld=new Loader; for(const k of packList){const a=await ld.unit(k); /* a.m meta, a.b buffer, a.c / a.n textures (a.c.image is a canvas after redye) */ }
```
Refined tier 0 for a chosen list: `await KR.load(); const r=KR.run({...})` with the job of section 10; free `a` afterwards. Expect .2-2 s per unit [E].

Log for every file: key, vertices, triangles, AABB, material ids present. The web repository has no such list, and the counts in 21.1 marked [E] must be replaced by it.

### 18.4 Tables to dump as JSON
`KIND` (functions stripped), evaluated `setOf(k)`, `modelOf(k)`, look, `NW`, `ALIAS`, `SN`, `PST`, `VEH`, `AIR`, `ARM`, `BOX`, `SV`, `AB`, `ROT CRW PAX RMP DG GEAR`, `V2` rig, `HOUSE`-type tables of the other specs, `TW TWW LIM` (limbers), animation `clips` of all sets (one merged file `clips.json`, about 60 KB [E]).

### 18.5 LODs
Unit packs have 4 LODs. **Procedural meshes have none in the web game.** Generate offline: meshoptimizer via Godot `ImporterMesh.GenerateLods` in an editor/CLI tool [V], targets: vehicle parts 100 / 30 / 8 % at 40 / 120 / 350 m; hand weapons near/normal/`lo`; aircraft 100 / 25 / 6 %. For MultiMesh use separate meshes per LOD (Godot picks a mesh LOD for the whole MultiMesh, not per instance [V]). Lock borders between materials; remove material 21 into its own surface.

---

## 19. Bake file format (`.qmb`)

Little endian; whole file zstd-compressed (Godot and .NET side: use `ZstdSharp` or Godot `FileAccess.OpenCompressed` [V]).

### 19.1 Header
```
u32 magic 'QMB1'; u16 kind (0 skinned, 1 rigid, 2 tree); u16 lodCount; u16 bones; u16 nb; u32 streamMask
f32 aabbMin[3], aabbSize[3]; f32 skin[3]; f32 pad
lod[lodCount]: u32 vertCount, indexCount, vertByteOffset, indexByteOffset, surfaceCount, surfaceTable; f32 switchDist
```
### 19.2 Skinned vertex, 24 bytes
| bytes | content | Godot slot |
|---|---|---|
| 0-5 | position u16x3 unorm in AABB (men: 2.2 m/65535 = .03 mm; elephants .1 mm) | ARRAY_VERTEX (floats at load, or raw with `ARRAY_FLAG_COMPRESS_ATTRIBUTES` [V]) |
| 6 | marker alpha | CUSTOM2.a |
| 7 | flags (kit kind for refined meshes) | CUSTOM3 |
| 8-11 | normal octahedral i16x2 | ARRAY_NORMAL |
| 12-15 | uv u16x2 unorm | ARRAY_TEX_UV |
| 16-19 | bone u8x4 | CUSTOM0 RGBA8_UNORM |
| 20-23 | weight u8x4, sorted descending, sum 255 | CUSTOM1 RGBA8_UNORM |

LOD2 and LOD3 add colour RGBA8 (CUSTOM2). LOD0/1 do not need vertex RGB except hair strips (tone in rgb): keep colour for cavalry LOD0/1, i.e. 28 bytes. Guns: colour always (no texture). Refined meshes: + aM u8x4 = 32 bytes.
Sort influences so truncation to 3/2/1 bones keeps the heaviest. Packs are almost, not fully, sorted (fr_line LOD0: 2 of 5122 vertices out of order, all sums 255 within 3 [M]).

### 19.3 Rigid builder vertex, 32 bytes
position u16x3 + material id u16 | normal oct i16x2 | colour RGB8 + bevel flag (linear->sRGB encode, 4 B) -> CUSTOM0 | u half4 -> CUSTOM1 RGBA_HALF | d half4 -> CUSTOM2 RGBA_HALF.
Do **not** weld vertices across different `u`/`d`. Keep triangle order (material ranges) or re-optimise per material.

### 19.4 Animation
Concatenate: `clips.json` + raw float16 blobs per set (28.3 MiB). Keep the 3x4 half-float matrices: GPU memory is trivial and collapsed bones work. Optional halving: quaternion + translation + scale bit = 8 halfs per bone (2 texels); changes the blend result slightly and costs shader work; not recommended.

---

## 20. Godot runtime

### 20.1 Draw structure
For each (pack, LOD) used by the battle: one `MultiMesh` for colour, one for shadows (LOD+1, `cast_shadow = SHADOWS_ONLY`), and for WW1+ one per (weapon key, tier). Buckets are filled each frame by C# worker threads from the sim snapshot, then `RenderingServer.MultimeshSetBuffer(rid, float[])`. Set a large `custom_aabb`; do frustum and distance culling yourself as the web does. Allocate `InstanceCount` in powers of two and set `VisibleInstanceCount`; the buffer passed must match the full capacity [V].
A battle with 8 factions x 10 unit types x 4 LODs = 320 colour draws + 240 shadow draws: fine for Forward+.

### 20.2 Instance layout (20 floats: transform 12, COLOR 4, INSTANCE_CUSTOM 4)
```
c=cos(yaw), n=sin(yaw), s=scale, w=slope
r0 = [ c*s, 0,  n*s,  X ]
r1 = [ 0,   s,  w*s,  Y ]          seated man instead: rows of M4.pose(X,Y,Z,yaw,pitch,roll) with the 3x3 part * s
r2 = [ -n*s,0,  c*s,  Z ]
INSTANCE_CUSTOM = ( f0 + twistCode, f1, mx, pr + recoilCode )
COLOR           = ( pw, look+seed, hide (0|1|2 of 4.3) + 4*factionIndex, wear )
```
The shear is the exact equivalent of the web `tlt`. The faction index is new: use it for armbands/flags or an outline so 2-8 factions with identical uniforms stay readable.
Warnings [V]: (1) if the mesh has `ARRAY_COLOR`, Godot multiplies it with the instance colour, so never store mesh colours in ARRAY_COLOR here; (2) Forward+ keeps instance colour/custom as 32-bit floats, the Compatibility renderer packs them to 16-bit half floats, which cannot hold row numbers above 2048 with a fraction. Use Forward+, or in Compatibility put the rows into an RGBA32F data texture indexed by `INSTANCE_ID`.

### 20.3 Soldier shader (vertex part)
```glsl
shader_type spatial;
render_mode cull_disabled, diffuse_burley, specular_schlick_ggx;
uniform sampler2D anim : filter_nearest, repeat_disable;      // RGBAH, width bones*3, height rows
uniform sampler2D tex_c : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
uniform sampler2D tex_n : hint_default_white, filter_linear_mipmap_anisotropic, repeat_disable;
uniform int nb = 4;                 // 4,3,2,1 by LOD
uniform bool foot = true;
varying vec3 bind_pos; varying flat vec2 look_seed; varying vec4 vcol;

void add_bone(int row, int b, float w, inout vec4 r0, inout vec4 r1, inout vec4 r2){
  int x=b*3; r0+=texelFetch(anim,ivec2(x,row),0)*w; r1+=texelFetch(anim,ivec2(x+1,row),0)*w; r2+=texelFetch(anim,ivec2(x+2,row),0)*w; }
void pose_row(int row, float k, ivec4 j, vec4 w, inout vec4 r0, inout vec4 r1, inout vec4 r2){
  for(int i=0;i<nb;i++) add_bone(row, j[i], w[i]*k, r0, r1, r2); }
float tj(int b){ return b==1 ? .42 : ((b>=2&&b<=12)||b==19 ? 1. : 0.); }

void vertex(){
  ivec4 j = ivec4(CUSTOM0*255.0+.5);  vec4 w = CUSTOM1;
  if(nb<4) w.w=0.; if(nb<3) w.z=0.; if(nb<2) w.y=0.;  w /= max(w.x+w.y+w.z+w.w, 1e-4);
  int f0=int(INSTANCE_CUSTOM.x), f1=int(INSTANCE_CUSTOM.y), fp=int(INSTANCE_CUSTOM.w);
  float mx=INSTANCE_CUSTOM.z, pw=COLOR.r;  if(mx<=.01) mx=0.;  if(pw<=.01) pw=0.;     // weights always sum to 1
  vec4 r0=vec4(0.), r1=vec4(0.), r2=vec4(0.);
  pose_row(f0,(1.-mx)*(1.-pw),j,w,r0,r1,r2);
  if(mx>0.) pose_row(f1,mx*(1.-pw),j,w,r0,r1,r2);
  if(pw>0.) pose_row(fp,pw,j,w,r0,r1,r2);
  vec4 P=vec4(VERTEX,1.);  vec3 p=vec3(dot(r0,P),dot(r1,P),dot(r2,P));
  vec3 n=vec3(dot(r0.xyz,NORMAL),dot(r1.xyz,NORMAL),dot(r2.xyz,NORMAL));
  if(foot){ float t=fract(INSTANCE_CUSTOM.x), k=fract(INSTANCE_CUSTOM.w);
    if(t+k>.001){ float tw=tj(j.x)*w.x+tj(j.y)*w.y+tj(j.z)*w.z+tj(j.w)*w.w;
      if(tw>.01){ k*=tw; p.y+=k*.055*max(p.z-.05,0.); p.z-=k*.034;
        if(t>0.){ float a=(t-.5)*3.4*tw,c=cos(a),s=sin(a); p.xz=vec2(c*p.x+s*p.z,c*p.z-s*p.x); n.xz=vec2(c*n.x+s*n.z,c*n.z-s*n.x);} } } }
  int hide=int(COLOR.b)&3;
  if(hide>0){ float h = hide==1 ? .47 : .94;
    if(hide==1&&p.y<1.05){ p.x=clamp(p.x,-.225,.225); p.z=min(p.z,.34);}
    if(p.y<h){ p.y=h; p.x=clamp(p.x,-.17,.17); p.z=clamp(p.z,-.16,.14);} }
  bind_pos=VERTEX; look_seed=vec2(floor(COLOR.g),fract(COLOR.g)); vcol=CUSTOM2;
  VERTEX=p; NORMAL=normalize(n); }
```
Compile one variant per NB/foot instead of branching if the profiler shows it matters. Cost: people LOD0 worst case 4 influences x 3 rows x 3 texels = 36 fetches; most men are not fading, so 24.
Weapon shader: same with a single constant bone 19 and tw=1, no CUSTOM0/1.
`fragment()`: port 4.4; set `ALBEDO`, `METALLIC`, `ROUGHNESS`, build the normal from derivatives (1.4). With LOD3 use `pow(vcol.rgb,vec3(2.2))` only.
Motion vectors: Godot knows the instance transform but not the skinning, so TAA/FSR2 will smear limbs [V]; prefer MSAA 2x/4x or SMAA.

### 20.4 Vehicles
Up to about 100 vehicles: either one node per part set, or MultiMesh per part key (as the web does: capacity 2-8 growing). Instance colour = (seed, burn, platesRolled, mud); vertex shader adds `CUSTOM2.xyz*fract(platesRolled)` for material 2 with w>.5. Merge parts that never move relative to the hull (hull, rollers) at load.

### 20.5 Loading
Load only packs of the chosen factions on worker threads. Per foot pack: about .25 MB mesh, textures 2.7 MB as BC7 or 10.7 MB as RGBA8 with mips (both maps). Cavalry double. 8 factions x 10 types with BC7: 200-400 MB; uncompressed about 1 GB.

---

## 21. Budgets and repository

### 21.1 Triangles and size per category
| Category | items | triangles each | baked size |
|---|---|---|---|
| Foot packs | 536 | 7.8k/2.7k/.7k/.14k [M] | with cavalry, big, guns: about 265 MiB raw at 24 B, about 160 MiB zstd [E] |
| Cavalry | 218 | 12.5k/5.7k/1.8k/.3k + mane about 7k strip tris at LOD0 [M,E] | |
| Elephants, chariots | 16 | 23-49k [M] | |
| Old guns, limbers | 75 | 1.5-4.3k [M] | 6 MiB |
| Unit textures webp | 1540 files | - | 98 MiB [M] |
| Animation | 28 sets | - | 28.3 MiB raw [M] |
| Vehicles | about 97 x 6-14 unique parts | 15-35k whole vehicle after bevel [E] | 60-120 MiB raw at 32 B with 3 LODs [E] |
| Crew guns | about 80 | 5-15k [E] | 20 MiB [E] |
| Hand weapons incl. near versions | about 200 | 2-8k, near 10-25k [E] | 30 MiB [E] |
| Aircraft, helicopters + cut pieces | about 85 | 8-25k [E] | 60 MiB [E] |
| Trees | 28 species | oak about 28k + wood / 1.75k [R] | 25 MiB + leaf textures 20 MiB [E] |
| Refined tier 0, all packs | 770 | 35-60k [E] | about 800 MiB raw: **do not commit** |

National variants of one vehicle differ only in colours and decals: dump once per (part, nat), then hash geometry and store colours separately if size matters.

### 21.2 Repository layout (limits: 100 MB per file, aim below 1.5 GB)
```
/game (Godot project)   /sim (C# library)   /tools/bake (bake.html, C# converter)
/game/data/units/<k>.qmb + <k>_c.webp + <k>_n.webp      about 260 MiB
/game/data/anim/<set>.bin, clips.json                   28 MiB
/game/data/proc/{veh,gun,arm,air,shell,tree}/*.qmb      100-200 MiB zstd
/game/data/tex                                          ground etc., 25 MiB
```
Total about 450-550 MiB, largest file under 5 MB: **no Git LFS needed**. Commit bakes rarely: every re-bake adds its full size to history. Do not commit `.godot/` (import cache), the old `units/*.json`, or raw dumps. Put the optional refined tier in a GitHub Release asset (limit 2 GiB per file) or build it on first run with the C# port of `hires`.
Texture import choice matters more than the repo: as VRAM-compressed BC7 all 1540 textures come to about 2.8 GiB in the exported game (1024² = 1.33 MiB with mips). Import as **Lossy (WebP)**, or load the webp yourself, to stay near 100 MiB; transcode to BC only what a battle needs and cache it in `user://` [V: `Image.Compress` may be missing in export templates].

---

## 22. Lists

### (a) Exported automatically
Everything in 18.3/18.4: unit packs (offline converter), redye results, animation, procedural meshes and rigs, trees, twig textures, refined meshes on demand.
### (b) Rewritten by hand (C# / Godot shader)
1. Soldier vertex + fragment shader (4), weapon shader (9), rigid shader with materials, camouflage, decals (12.2).
2. `Act`, `WAct` state machines (6, 7) in C#, working on read-only sim arrays; `play()` (5.3).
3. Placement: LOD buckets, jitter, corpse slide, foot smoothing, gun crews, vehicle terrain fit, turret/recoil pose, propeller/rotor discs, helicopter pose (13, 14, 16).
4. Horse-team drawing and ropes (11). 5. Tree wind and impostors (17). 6. Optional `hires` port.
### (c) Pitfalls
1. Winding is CCW; Godot wants CW.
2. Bake with `BQ.seg`/`BQ.bev` set first; the kit runner changes `BQ` globally (tier 1.3 / 2.4). Reset before dumping other things.
3. `F`, `SH`, `V2`, `P`, `PROPS`, `CM` fill up as import side effects; missing an import silently loses keys. `VE.HT` (hatches) fills when `part()` runs.
4. Fractions in `f0` and `pr` carry data: use `int()` (truncate), never round, and never interpolate rows between instances.
5. Collapsed bones (2.3): a zero 3x3 gives a zero normal; guard `normalize`.
6. Cavalry and big packs use sets with different bone counts; a pack must be drawn with its own set. Driver models reuse foot packs with set `drv` (45 bones): valid because bones 0-21 coincide. A 23-bone pack in a 22-bone set reads outside the texture for bone 22: clamp the bone (`b >= bones -> 19`).
7. `redye` runs inside `Loader.unit`: converting packs offline without it gives wrong colours for about 37 Cold-War packs.
8. `armGeo('h_x')` is drawn without extra bevel, others with .0035.
9. `KIND[k].model` shares packs; many kinds have no pack of their own.
10. The Cold-War vehicle paint bug (13): do not reproduce it.
11. Clip `hurt`, `cheer`, `order` choice uses `rnd` of the man: keep `rnd` in the sim snapshot, and keep all view randomness out of the deterministic sim (`act.js` uses `Math.random`).
12. Weapons before 1914 cannot be swapped: they are welded into the packs.

---

## 23. Two-side assumptions found here
| Where | Assumption | Change |
|---|---|---|
| `act.js:24` | loose horse runs to `sides[side].home>0?0:PI` | away from the nearest enemy, or to the faction's spawn |
| `act.js:27` | on a rout message `side===e.good` units cheer | the event must carry the faction that caused it |
| `act.js:44`, `w1_act.js:14` | single winner side `over.win` / `end` cheers | set of surviving factions |
| `view.js:127` `hide(u)` | fog for one viewer side | per-viewer faction mask |
| `view.js:119` `flag(u)` | flag from `sides[side]` | flag per faction |
| `gfx.js:134` look 1/2 | only two alternate uniform colours | faction index + identity mark (20.2) |
| `w1_view.js:70,75` `u.k.cap ? 'de'` | captured vehicles are always German | capturing faction's nation |
| `act.js:22` `near(...,side)` | -1 = any side, else one side | fine for N factions |
Cross-era battles: animation sets and packs of all eras can be mixed freely in one scene (each draw binds its own set). Pre-1914 men have no crouch/prone/crawl clips and no reaction to suppression, and `wwi` men have no pike/shield guard clips. Decide in the sim that old-era men stay standing or kneel (`kneel`, `duck` exist in most sets).

---

## 24. Not read or unverified
- Bodies of `kit_{horse,gun,blade,shd,gear,mod,hat,body,cloth}.js`: only the runner and interfaces were read.
- Bodies of `w2_gun`, `w3_gun`, `w2_mount`, `w2_bmb`, `w3_veh`, `w3_vehs`, `w2_aa`, `v_air`, and most of `v_veh`: registries and entry points only. Key lists come from reading; enumerate them at bake time.
- Real triangle counts of procedural meshes; baked sizes; bake time.
- Rest positions of chariot V bones and elephant bones (in `assets-src/*.py`; not needed at runtime).
- The dump code in 18.3 was not run. It assumes that every `AIR` key is also a key of the mesh table `P`; not checked for all.
- Users of `trees.b64.json` / `tree2`.
- Godot points marked [V].
