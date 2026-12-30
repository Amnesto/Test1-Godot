# Visuals, audio and the Godot 4.8 rendering plan

Source root: `D:\Claude\Test1-main\game\js\` (all `file.js:line` references). Units: metres, seconds, radians unless stated.
Status tags: **[SRC]** read in the web game source; **[DOC]** read in official Godot docs / Godot 4.8-stable source / Microsoft docs (URL given); **[EST]** my own estimate or design choice; **[UNVERIFIED]** not confirmed, test before relying on it.

Contents: 1 conventions, 2 lighting/sky/fog, 3 post, 4 shadows, 5 troop rendering, 6 animation selection, 7 terrain, 8 grass and crops, 9 trees, 10 water, 11 particles, tracers, explosions, 12 decals, craters, blood, corpses, 13 flags, 14 vehicles, wrecks, destruction, 15 quality tiers, 16 audio, 17 Godot 4.8 technical plan, 18 exports, 19 hand rewrite list, 20 pitfalls, 21 two-side assumptions, 22 URLs, 23 not read.

---

## 1. Conventions

| Item | Web value | Godot action |
|---|---|---|
| Axes | right-handed, Y up | same |
| Model forward | **+Z**; heading `d`: forward = (sin d, 0, cos d) | keep +Z, use `new Basis(Vector3.Up, d)`; it maps +Z to (sin d,0,cos d). Do not convert to Godot's -Z |
| Front face | counter-clockwise (three.js) | Godot front face is clockwise: swap 2 indices per triangle at bake |
| Textures | `flipY=false` everywhere (gfx.js:19, fx.js:225, view.js:46) | UV origin top-left, no flip needed |
| Matrix rows | 3x4 row-major (anim texture, rigs `i0,i1,i2`) | same order as the MultiMesh buffer |
| Colour space | shaders work in linear; colour textures tagged sRGB | uniforms are linear: do NOT add `source_color` to uniforms ported from the tables. `Light3D.light_color` and `Environment` colours are treated as sRGB by the engine: pass `LinearToSrgb(x)` |
| Height field | 401x401 R32F, spacing 3 m, covers x,z in [-600,600]; `q=clamp((p+600)/3,0,399.999)`; triangle split along `f.x+f.y<1` (gfx.js:54-57) | reproduce the triangle split exactly in shader, sim and collision |
| Near ground maps | cover +-700 m: `uv=(p+700)/1400` | same |
| Far map | +-6000 m: `uv=(p+6000)/12000` | same |
| Grass/crops | culled beyond +-598 m | same |
| Time | `uTime` seconds since start | Godot `TIME` wraps at 3600 s (`rendering/limits/time/time_rollover_secs`) [DOC U5]; use your own global uniform `u_time` for anything storing absolute spawn times. If TAA/FSR2 is used also keep `u_time_prev` (17.5) |

Heading and all cloth/leaf/smoke randomness are derived from a per-soldier `rnd` in [0,1).

---

## 2. Lighting, sky, fog

### 2.1 Global uniforms (gfx.js:4-6) [SRC]

| Name | Default (linear) | Meaning |
|---|---|---|
| uSun | normalize(-.55,.60,.50) | direction TO sun |
| uSunC | 3.05,2.78,2.35 | sun colour x intensity |
| uZen / uHor / uGnd | .34,.45,.68 / .52,.56,.62 / .17,.155,.115 | hemisphere ambient: up, horizon, down |
| uFgC / uGlo / uDisc | .545,.61,.69 / 1.05,.96,.80 / 1,.9,.72 | fog colour, glow around sun, sun disc |
| uFg | (x near mult, y far mult, z sky veil 0..1, w sun halo + cloud shadow 0..1) | weather scalars |
| uWind | 1.15,.10,-.42 m/s | smoke drift |
| uDst / uSoi | .62,.52,.40 / .225,.162,.099 | dust / soil colour (per region, amb.js) |
| uWorn | min(1, simTime/900) | dirt on troops |
| uClr | cloud shadow strength | |

### 2.2 Weather table (view.js:75) [SRC]

`[Fg.x, Fg.y, Fg.z, Fg.w, SunC, Zen, Hor, FgC]`

| wx | x | y | z | w | SunC | Zen | Hor | FgC | sky photo |
|---|---|---|---|---|---|---|---|---|---|
| sun | .45 | .30 | 0 | 1 | 3.75,3.36,2.76 | .25,.42,.80 | .50,.60,.74 | .52,.67,.86 | sunny |
| clear | 1 | 1 | 0 | 1 | 3.05,2.78,2.35 | .34,.45,.68 | .52,.56,.62 | .545,.61,.69 | broken |
| dull | 2.2 | 1.4 | .82 | 0 | 1.02,1.02,1.0 | .56,.60,.66 | .56,.58,.60 | .54,.57,.60 | over |
| mist | 17 | 26 | .93 | 0 | 1.10,1.04,.94 | .62,.65,.69 | .62,.635,.64 | .66,.675,.68 | over |

For `sun` and `clear` the map palette `P.l=[SunC,Zen,Hor,FgC]` (pal.js) overrides the four colours.
Sky photos: `assets\sky2\{sunny,broken,over}.webp`.

### 2.3 Time of day multipliers (tod.js) [SRC]

Applied component-wise on the weather row; `d` is the sun direction before normalising.

| key | dawn | dusk | night |
|---|---|---|---|
| d | 1,.165,.30 | -1,.145,.26 | same direction (moon) |
| c (sun) | 1.00,.74,.55 | 1.14,.54,.23 | .118,.150,.245 |
| z | .70,.74,.86 | .58,.56,.65 | .135,.150,.165 |
| h | .98,.88,.88 | 1.06,.66,.50 | .098,.120,.155 |
| f | 1.02,.90,.84 | 1.04,.66,.48 | .060,.075,.104 |
| g | .66,.66,.72 | .60,.52,.50 | .11,.12,.14 |
| gl | 1.16,.86,.64 | 1.28,.58,.22 | .064,.078,.108 |
| di | 1,.70,.46 | 1,.40,.12 | .135,.140,.145 |
| A (uTwA) | .88,.57,.42 | 1.0,.40,.11 | - |
| B (uTwB) | .50,.45,.56 | .68,.33,.27 | - |
| fg | 2.1 | 1.15 | 1 |

Overcast: sun x.75 (night x.55). Moon colour forced to r=.72 b, g=.84 b. `uTod=(k 0 day/1 twilight/2 night, azimuth shift, 39 deg, sun elevation deg)` rotates and vertically remaps the sky photo so its painted sun sits on `uSun`.

### 2.4 Surface shading (glsl.js:26-39) [SRC]

```
F0 = mix(.04, alb, me);  a = ro*ro;  a2 = a*a
D  = a2 / (pi * (nh*nh*(a2-1)+1)^2)
k  = (ro+1)^2/8;  G = 1/((nl(1-k)+k)*(nv(1-k)+k))        // nv >= .02
F  = F0+(1-F0)(1-vh)^5;  sp = min(D*G*.25, 24)*F
c  = (alb*(1-me)/pi*2.9 + sp) * SunC * nl * shadow
env = mix(Gnd*1.2, skyDir(R with y>=.02, lod=2+7*ro), smoothstep(-.12, .20+.3*ro, R.y))
Fr = F0+(max(1-ro,F0)-F0)(1-nv)^5
c += (alb*(1-me)*amb(N) + env*Fr*(1-.55*ro)) * ao
c += alb*(1-me)*lamps(N)
amb(n) = n.y>0 ? mix(Hor,Zen,.62*n.y) : mix(Hor,Gnd,-n.y);  + Hor*.10*max(dot(n, sun horizontal),0)
```

Metal on troops (`MED` define present): `lod=max(lod,5.7+2.2*ro)`. Ancient/medieval (MED=1): only where me>.5, env=mix(luma,env,.35)*(1.22,1.18,1.12). Other eras: env=mix(luma,env,.38)*(1.08,1.04,1). Purpose: armour must not look painted blue by the sky.

Cloud shadow: `n=noise(p/2600+t*(.0011,.0006)).r*.65+noise(p/900+t*(.002,0)).g*.35`; factor `mix(mix(mix(.86,.38,Fg.w),1,Clr*.93),1,smoothstep(.62,.44,n))` (GLSL smoothstep with reversed edges is undefined in the spec: write `1-smoothstep(.44,.62,n)`).

Lamps (glsl.js:25): at most 8 per frame, chosen from at most 160 alive (tod.js): `s += colour*(max(N.L,0)*.75+.25)*(1-q)^2/(1+22q)`, `q=d2/r2`. Muzzle/shell flash r=min(900,9+20s), I=min(9,1.1+.11I), life .09-.16 s, colour (1,.66,.34); burning object r=10+11s, colour (1,.48,.16), life .7; star shell r 330, I 2.1, colour (1,.95,.86).

### 2.5 Fog (glsl.js:23) [SRC]

```
d=|w-cam|; v=dir; h=max((cam.y+w.y)/2,0)
k = 1-exp(-d*.000145*Fg.x*exp(-max(h-20,0)*.004) - d*d*6e-9*Fg.y)
k = min(k, mix(.94,.995,Fg.z))
f = mix(FgC, Glo, pow(max(dot(v,sun),0),6)*.55*Fg.w)
k3 = 1-pow(1-k, mix(vec3(.74,.96,1.42), vec3(1), Fg.z))       // blue scatters first
out = mix(c, f*mix(vec3(1),vec3(.95,.99,1.05),k*(1-Fg.z)), k3)
```

### 2.6 Sky (gfx.js:73-74, glsl.js:22) [SRC]

Full-screen: photo texel squared x1.8 -> twilight recolour `todC` -> saturation 1.25 -> x1.32; sun disc `smoothstep(.99985,.99996,s)*9 + s^900*1.6 + s^40*.12` (times uDisc), horizon fog below y=.10, stars at night (cell hash `d*210`, threshold .986). Elevation mapping: `v=(90-el)/94`; azimuth `u=atan(d.x,-d.z)/2pi+uTod.y`.

### 2.7 Godot mapping

| Web | Godot 4.8 |
|---|---|
| SunC | one `DirectionalLight3D`; `light_color = LinearToSrgb(SunC/max)`, `light_energy = .923*max(SunC)`. Reason: web diffuse is `alb/pi*2.9*SunC`; Godot's BRDF divides by pi [DOC U10] and the CPU side multiplies non-physical energy by pi [UNVERIFIED, from memory]. Test: white Lambert plane facing the sun must give 0.923*SunC |
| specular | the engine specular is then 2.9x stronger than the web for the same diffuse: set `light_specular = 0.345` [EST from both formulas] |
| amb(N) | write `IRRADIANCE = vec4(amb(N),1.0)` in every custom spatial shader (output exists [DOC U7]) or use `ambient_light_disabled` and add to EMISSION. Prefer IRRADIANCE so SSAO still acts on it. Check the scale with the same white plane |
| env reflection | `RADIANCE = vec4(env*(1-.55*ro),1.0)` with the ported `skyDir`, or a `ShaderMaterial` sky and the engine's radiance cubemap. First option keeps the MED desaturation |
| sky | `Sky` with a ported sky shader; radiance size 256; `process_mode` incremental, update only when weather/time changes |
| fog | write `FOG` in every custom shader. It has one alpha only, so use `FOG.a=k3.g; FOG.rgb=f*tint*k3/k3.g`. In-scattering is exact, only extinction of the surface colour loses the per-channel curve [EST]. Built-in Environment fog stays off (non-custom materials would need it) |
| lamps | real `OmniLight3D` pool of 16-32 without shadows. Forward+ allows 512 clustered elements in view [DOC U13]; keep the formula by using `omni_attenuation` tuned by eye, or port `lamp()` in `light()` |

`light()` built-ins give `ATTENUATION` (shadow included), `LIGHT_IS_DIRECTIONAL`, `LIGHT_COLOR` [DOC U7]: multiply the directional part by `cloudSh(world xz)`, and put skin wrap, leaf translucency and six-way smoke there.

GI: use none by default. SDFGI in 4.8 is unchanged (4 cascades, 204.8 m max by default, no contribution from MultiMesh vertex animation) [DOC U6]; its successor HDDAGI is an **open, unmerged** PR (#119869) with known Intel device loss [DOC U14]. The web look is hemisphere ambient + AO; reproduce that. Optional ultra: SDFGI for towns only [EST].

---

## 3. Post chain (fx.js:244-260) [SRC]

Order: HDR half-float + MSAA scene -> AO -> bloom -> (exposure, tint, sharpen, vignette, AgX, dither).

| Stage | Web parameters | Godot 4.8 |
|---|---|---|
| AO | half-res spiral, 0/8/12/18 samples by tier, radius `clamp(d*.030,.55,4.5)` m, strength 2.7, fades out 260-520 m, final x.95, only .55 on bright sunlit pixels; transparent layers write "scene visibility" into dst alpha so smoke is not darkened | Environment SSAO: radius 1.5, intensity 2.7, power 1.5, `ssao_light_affect .4`. SSAO in Forward+ runs on opaque depth before transparency, so the dst alpha trick is unnecessary |
| Bloom | 5 levels, threshold 1.05, clamp 24, up-sample weight .8, intensity .16 | Glow: ADDITIVE, `glow_hdr_threshold 1.05`, `glow_hdr_luminance_cap 24`, `glow_intensity .16`, levels 1-5 = 1,.8,.64,.51,.41 [EST] |
| Exposure | 1.26 fixed, no auto exposure | `tonemap_exposure 1.26` |
| Tint | (1.03,1,.955) | colour-correction LUT |
| Tone map | AgX: inset/outset matrices, log2 range -12.47393..4.026069, polynomial sigmoid, look pow 1.36, saturation 1.16 | `tonemap_mode = AGX (4)`, `tonemap_agx_white 16.29`, `tonemap_agx_contrast` start 1.36, `adjustment_saturation 1.16` [DOC U6 for the property names]. Not identical curves: compare one screenshot, then absorb the residual into a 3D LUT (`adjustment_color_correction`) |
| Sharpen | .16 unsharp | final full-screen canvas shader, or FSR1 at scale .99 for RCAS [DOC U11] |
| Vignette | 1-.34 r^2 | same canvas shader |
| Dither | .011 | `rendering/anti_aliasing/quality/use_debanding` [UNVERIFIED name] or in the canvas shader |

New in 4.8 and worth using: screen-space contact shadows for directional lights (`rendering/lights_and_shadows/contact_shadow/enabled`, default false; `shadow_length` 1; `surface_thickness` .01) and multi-bounce AO (`.../multi_bounce_occlusion/enabled`) [DOC U1, U5]. Contact shadows ground distant troops cheaply.

---

## 4. Shadows [SRC gfx.js:25-30, glsl.js:16-18, view.js]

Web: three ortho cascades (not frustum-split; centred ahead of the camera).

| Level | radius | redraw | casters |
|---|---|---|---|
| near | `r0=clamp(d*.55,18,sh0*2.4)` | every frame | troops LOD1/2, near trees, props |
| mid | `r1=max(sh1*(d>250?1.5:1),2.2*r0)` | every frame | troops LOD2/3, mid trees, impostor shadows |
| far | `sh2` 1100-3400 | only when camera moved >12 % of radius, sun changed, something collapsed, or every 240 frames | houses, tree impostors, terrain |

Centre = camera + .75*(target-camera). Bias in metres = max([.07,.16,.8][i], texel*[1.3,1.5,1.6][i]) * (1+1.8(1-nl)); 9-tap tent (5 on low); cascade cross-fade .42->.49 of the map; far fades to lit .38->.49.
Troop shadow LOD: near cascade uses mesh LOD `dist<26*bl ? 1 : 2`, mid cascade `dist<75*bl ? 2 : 3`; LOD0 never casts; LOD3 never in the near cascade.

Godot: PSSM 4 splits, `directional_shadow/size` 4096 (8192 ultra), max distance = tier `sh1*2` capped at 1500 m, split 1/2/3 ratios .06/.18/.45 [EST], `light_angular_distance` 0 (PCSS is expensive [DOC U13]), 16-bit depth off if acne appears at 1500 m. An object spanning all splits is drawn five times per frame [DOC U13], therefore:
- visual MultiMeshes: `cast_shadow = OFF`; separate **shadow-only** MultiMeshes (`SHADOWS_ONLY`) filled with LOD2/LOD3 proxies, grouped per regiment with tight custom AABB so each cascade culls whole regiments;
- a shadow proxy LOD per split is not selectable by the engine [UNVERIFIED]; a vertex shader can read `IN_SHADOW_PASS` [DOC U7] and infer the split from `PROJECTION_MATRIX[0][0]`, then collapse unwanted proxies to a degenerate position [EST, untested];
- terrain far shadow: Godot has no cached far cascade; bake a sun-dependent terrain self-shadow/horizon map (512^2, CPU, on sun change) and multiply it in `light()` beyond the shadow distance [EST].

---

## 5. Troop rendering

### 5.1 Data on disk [SRC gfx.js loader; counts measured]

`game\units\<key>.json` = `[meta, base64 bin, base64 webp colour, base64 webp normal]`. **845 files, 571 MB** (about 430 MB as raw binary).

`meta`: `name, bones, lods[4], sk (skin RGB), dye {c:[hex],t:[hex],cb,tb,pair}`.
`meta.lods[l]`: `tris, verts, idx32, V,N,U,J,W,C,I` each `[byteOffset, elementCount]`:

| Key | Type | Per vertex |
|---|---|---|
| V | f32 x3 | position (bind pose, metres) |
| N | i8 x4 normalised | normal, w unused |
| U | u16 x2 normalised | uv |
| J | u8 x nb | bone indices, nb = J.count/verts (4 people, 2 guns) |
| W | u8 x nb normalised | weights |
| C | u8 x4 normalised | vertex colour (LOD3 colour source) |
| I | u16, or u32 if idx32 | indices |

Typical sizes measured from the files:

| Class | verts LOD0/1/2/3 | tris LOD0/1/2/3 | bones |
|---|---|---|---|
| infantry | 4630-5520 / 2040-2250 / 585-830 / 164-202 | ~7300 / 2700 / 700 / 150 | 22-23 |
| rider + horse | 8190-8350 / 4280-4340 / 1550-1610 / 394-400 | ~12600 / 5700 / 1770 / 340 | 45 |
| gun | 2806 / 2035 / 635 / 235 | 2324 / 1454 / 386 / 200 | 2 |
| chariot (zw_ch) | 29815 / 13402 / 4862 / 2298 | 43500 / 15600 / 4640 / 1690 | 162 |

Weights used per LOD: people 4,3,2,1; guns 2,2,2,1; LOD3 also skips frame interpolation.
`dye.js redye(k,p)` recolours cold-war uniforms at load time (DYE table exported): apply it before exporting textures.

### 5.2 Animation textures [SRC]

`assets\anim*.json` = `{set:{bones,frames,off,clips:{name:{s start row, n frames, T seconds, v m/s, loop}}}}`; the pixels `anim*.b64.json` = RGBA16F, width `bones*3`, height `frames`; texels 3b,3b+1,3b+2 = rows of the 3x4 bone matrix (bind -> pose, model space).
Sets: `inf cav gun` in anim.json; `pik swd bow lan spr axe hbw rif jav leg hjv slg hgn elt elj chs chq chc che chm chh cht chn wwi tow` in one file each (0.3-3.4 MB base64, all together about 39 MB base64).

### 5.3 Per-instance data (12 floats) [SRC gfx.js:80-222]

| Slot | x | y | z | w |
|---|---|---|---|---|
| iA | world x | y | z | heading |
| iB | row0 + frac = upper body twist | row1 | mix 0..1 | look + seed: floor = tint class (0,1 green,2 blue), frac = seed |
| iC | previous clip row + frac = recoil | previous weight | scale | ground slope; for seated crew (w>8) packed `(pitch10bit*2048+roll11bit)*4+cut+16` |

Skinning: `M = mix(row0,row1,mix)` summed over weights, then `mix(M, prev, prevWeight)`; twist +-: `t=(t-.5)*3.4*w` around Y above the waist; recoil lifts and pulls the torso.

### 5.4 Material [SRC gfx.js:80-222]

- Colour texture alpha = dye mask: `m=(A-.7843)/.2157`; positive = trousers, negative = coat; skin tint class from vertex/texture.
- Normal texture: xy = tangent normal; z packs metal and roughness: `metal=smoothstep(.49,.53,z)`; `rough = metal ? (z-.52)/.48 : z/.48`. Metal roughness >= .4 for ancient/medieval.
- LOD2 fades from texture to vertex colour when mip > 4.4..6.2; LOD3 vertex colour only (`pow 2.2`).
- Near detail: procedural cloth weave k1 (9-24 m), k2 (2.5-7 m); mud from the feet up scaled by uWorn; moustaches by nation; rim `(1-nv)^3.5`; skin wrap tint (1,.42,.26)*.55; output desaturated to .88 and clamped to .98 beyond 40 m (below the bloom threshold, keeps far crowds from sparkling).
- Hero meshes carry `aM` = (crevice AO, metal, rough, material kind 0 metal,1 wood,2 leather,3 cloth,4 skin/plain,5 cord,6-7 hair; >=32 = no mud).

### 5.5 LOD rule [SRC view.js:12-16,234; main.js:4]

```
L_i = lod[i] * (40/fov) * far * clamp(viewportHeight/1000, .75, 1.7)
dist = |soldier - camera| / bl          // bl: infantry 1, cavalry 1.55, elephants 2.2/2.1, chariots 1.7-1.8
guns: L0*2.2, L1*2, L2*2
lod = dist<L0 ? 0 : dist<L1 ? 1 : dist<L2 ? 2 : 3
```
Hero meshes (subdivided + clothes/hair, kit.js `want`): radius `r = hero*min(1.4,far)*(big 2.4, cav/gun 1.5, else 1)`; the finest level when d^2 < .18 r^2, the second when d<r; cap 420/160 instances; computed in 1-4 web workers per (unit, level), cached.

### 5.6 Godot implementation

Buffer per instance = **20 floats = 80 bytes**: 12 transform (3 rows of basis+origin), 4 colour, 4 custom, row-major [DOC U2, U3 `stride_cache`].

| MultiMesh slot | Contents |
|---|---|
| transform | full rigid transform incl. scale and slope tilt, so normals, AABB and motion vectors are right |
| COLOR | row0+twist, row1, mix, look+seed |
| INSTANCE_CUSTOM | prevRow+recoil, prevWeight, flags (tint class, corpse, wet, burning) as packed uint in float, faction colour index |

Engine fact: the shader does `color_interp *= transforms.data[offset]`, i.e. the instance colour is **multiplied with the vertex colour** [DOC U4]. So do not give the mesh an ARRAY_COLOR; store the vertex colour in a CUSTOM channel. Then `COLOR` in `vertex()` is the raw instance value (test values > 1 once; Forward+ stores 32 bit per channel [DOC U2b]).

Mesh channels: VERTEX, NORMAL, TEX_UV, CUSTOM0 = 4 bone indices RGBA8_UNORM (`uint(x*255.+.5)`), CUSTOM1 = 4 weights RGBA8_UNORM, CUSTOM2 = vertex colour RGBA8_UNORM, CUSTOM3 = aM (hero only). Avoid ARRAY_BONES/WEIGHTS: they switch on engine skinning paths that need a Skeleton [EST].

```glsl
shader_type spatial;
render_mode world_vertex_coords;           // or default; the multimesh transform is applied by the engine
uniform sampler2D anim : filter_nearest, repeat_disable;   // RGBAH, width bones*3
global uniform float u_worn;
varying flat float v_seed;
mat3x4 bone(int b, int row){ int x=b*3; return mat3x4(texelFetch(anim,ivec2(x,row),0),
        texelFetch(anim,ivec2(x+1,row),0), texelFetch(anim,ivec2(x+2,row),0)); }  // rows; v' = vec4(p,1)*M
```
(GDShader may lack `mat3x4`; if so keep three `vec4` rows by hand [UNVERIFIED].)

CPU pipeline each rendered frame (10k soldiers, no GPU compute needed) [EST]:
1. take the two latest sim snapshots (17.4) and alpha;
2. `Parallel.For` over regiments: frustum test of the regiment AABB, then per soldier LOD, clip rows, packing into preallocated `float[]` slices, one per (unit type, LOD, pass);
3. `RenderingServer.MultimeshSetBuffer(rid, span)` + `MultimeshSetVisibleInstances` + `MultimeshSetCustomAabb`.

10,000 x 80 bytes = 0.8 MB per frame plus shadow proxies: trivial for the bus. The buffer passed must have exactly `instance_count*20` floats or nothing is drawn [DOC U2]: allocate capacities in powers of two per regiment and re-allocate rarely.

One MultiMesh = one draw per surface, culled all-or-nothing by its AABB, no per-instance culling; the docs advise splitting spatially [DOC U8]. Recommended granularity: **per regiment x LOD** (about 60-150 regiments x up to 4 LODs + 1-2 shadow proxies; only non-empty ones visible). Automatic mesh LOD picks one level for the whole MultiMesh from its AABB [DOC U9], so do the LOD yourself and create the meshes without automatic LODs.

Triangle budget, 10k soldiers on "high" [EST]: 300 LOD0 (2.2 M) + 1500 LOD1 (4.1 M) + 6000 LOD2 (4.2 M) + 2200 LOD3 (.3 M) = about 11 M, about the same again for the depth prepass, about 3-5 M for shadow proxies. To stay under control: L0 40 m, L1 160 m, L2 600 m, and add LOD4 = 2-triangle octahedral impostor beyond 900 m for mass battles (bake as the tree impostors, one 8x8 atlas per unit type for 4 poses).

Indirect draw exists: `multimesh_allocate_data(..., use_indirect=true)` and `multimesh_get_command_buffer_rd_rid` (5 uints per surface; instanceCount is the second) [DOC U2]. A compute shader could cull and write instances into `multimesh_get_buffer_rd_rid`. Limits: one instance count is shared by all passes (camera-culled soldiers would lose shadows, so shadow MultiMeshes still need their own list) [EST]; with motion vectors active the engine doubles the buffer and swaps halves each frame, and the active half is not exposed [DOC U3]. Conclusion: use CPU binning for troops; keep GPU-driven instancing for grass only if the plain approach is too slow.

---

## 6. Animation selection (act.js) [SRC]

Pure function of sim state -> (clip, frame, previous clip, weight). Keep it in the presentation layer; the sim must not depend on it, but strike times must match.

### 6.1 Strike alignment and fades
Impact time inside clip (s): thrust .41, thrustH .43, butt .45, cutR .42, cutL .42, stab .42 (aligned with sim swing timer reaching 0).
Cross-fade seconds: aim .14, aimK .2, fire/fireK .05, thrust/thrustH/butt/dieF/die/dieR/dieS .10, parry/parryB/flinch/dieT .08, cutR/cutL/stab/duck/dieK .12, dieB .09, dieX .05, order/order2 .7, hurt .9, rear .16, throw .22, idle .4, ready .32, guard .24, gidle/gstaff .3, graze .8, default .24; reload after fireK .7. Weight = 1 - smoothstep((now-start)/D); interrupted reverse fades keep continuity (act.js:106).

### 6.2 Gaits (thresholds m/s, hysteresis in brackets)
- Infantry: v>.25 moves; step -> march at 1.2 (-.1) -> jog at 2.12 (.12) -> run at 2.8 (.15); colour bearer bmarch/brun at 2.55 (.2); rout v>1.6: flee/fleeN; charging and v>2.4: charge.
- Cavalry: walk -> trot 2.3 (.2) -> canter 4.7 (.25) -> gallop 7.4 (.3); charging replaces canter/gallop.
- Elephant: walk/trot at 1.95 (.2)/charge at 3.7 (.3). Chariot: walk, trot 2.3, canter 4.4, gallop/charge 7.
- Phase advance `gdt*clamp(v/clip.v,.32,1.5)/clip.T` so feet do not slide. March/step soldiers are pulled to the regiment phase `u.vph` at rate 1.1/s with spread .26 (line) or .34 (else).
- Idle variety: after `still > 5+2.5*rnd` s -> order/order2; cheers for 6 s after an enemy within 150 m routs; hurt loop for 16 % of backward falls.

### 6.3 Death clips
fall direction 0 -> dieF 55 %/dieK; 1 -> dieB 62 %/dieT; else dieS 60 %/dieK; artillery with fall 1 and rnd<.8 -> dieX; cavalry: half lose only the rider (dieR) and a riderless horse is spawned (loose list, bolts at 7.2 m/s for ~11 s, then 1.35 m/s, then grazes), half `die`.

### 6.4 Gun crews (act.js:92-103)
6 men per gun by index: 0 rammer, 1 loader, 2 vent, 3 igniter, 4 layer, 5 spare. Stations are gun-local (x,z,heading) in `POST`; the clip and time follow gun timer `r` (seconds to ready) scaled by `q = reload/17.5`: >11.8q ram, >8.8q load, >5.2q ram again, <4.4 aim, <1.5 touch; recoil curve 0 -> -.9 m in .25 s, hold to .95 s, back by 1.95 s.

### 6.5 Sound cues inside clips
`CUE` (act.js:7) lists (time, sound) per clip, only for soldiers near the camera (radius `cr`), max 48 per frame.

---

## 7. Terrain [SRC terra.js]

### 7.1 Baked macro maps
`bake(R,W,size,hT)` renders on GPU: `size` 2048 over 1400 m (0.68 m/texel):

| Target | r | g | b | a |
|---|---|---|---|---|
| gC | macro colour (sRGB) | | | |
| gM | crop height/1.8 | dirt | cobble | crop row direction .5+- |
| gN | normal.x*.5+.5 | normal.z*.5+.5 | wetness | 1 |
| gL | leaf litter | rock | shore | special (snow, ash) |
| fC | far colour 2048^2 over 12 km | | | |

`fcell` (field subdivision, land.js:146) must match between bake, crops and sim (cover!).

### 7.2 Layers
7-layer arrays: 0 grass,1 dirt,2 cobble,3 leaf litter,4 rock,5 shore (`P.sh`),6 special (`P.sp`); files `assets\tex2\<name>_c/_n.webp` plus `assets\{ground,grass,dirt,cobble}_*`; `tex2\mean.json` = mean colour per layer. Normal green is flipped for tex2.

### 7.3 Ground shader (terra.js:102-156)
```
macro = gC*sat 1.10*.84*(.80+.40*bigNoise)
layer tile sizes m: grass 3.1 dirt 2.7 leaf 2.4 rock 5.2 shore 2.2 special 3.0 (snow 4.2) cobble 2.6
each layer: sample at s; at 3.7*s rotated 90 deg; at s/4.3 when close (fades 9-34 m)
albedo = macro * mix(1, tex/mean, detail)      detail fades out 200 -> 900 m
rough: grass .93 dirt .86 rock .82 shore .7 cobble .66 puddle .07 (ice .24)
furrows: sin(k*4.6) along row direction; puddles: noise + wetness
trample map: R flattens grass colour, G crater darkens (AO .25)
```
FINE variant uses attribute aT = (light, dug soil, water, fine relief) for trench ground (w1_field.js, half-metre chunks 60 m, 120x120 cells, rebuilt when a shell changes the dig map).
Outside +-600 m: procedural hills `hills(kind)` in a ring of 5200-10400 m (veld, dry, steppe, ea, med, low, alp) and `volcano()`.

### 7.4 Palettes
`pal.js PAL` (exported, plain data): eu aut eng hol win snow med dry mes des step loe nch sch jp mx and veld omaha city ash mud nor viet falk hindu cri; plus crop colours CC.

### 7.5 Godot implementation
- Mesh: 20x20 chunks of 60 m at the 3 m grid (same triangle split as 1), each a normal `ArrayMesh`/server instance so frustum, shadow and occlusion culling work; one more 12 km skirt ring. 160k cells = 320k triangles: no terrain LOD needed.
- Dig layer: chunks touched by trenches or craters switch to a 0.5 m mesh rebuilt on a worker, uploaded on the main/render thread.
- Material: `Texture2DArray` 7 layers colour + normal, BC7/BC5 with mips; ported shader above. Turn the per-pixel cost down with the distance fades (they are essential).
- Physics: `HeightMapShape3D` with 401x401 map data, body scaled 3 m; Jolt's ghost-collision mitigation applies to it [DOC U15]. Its diagonal split direction may differ from the web split [UNVERIFIED]: the sim uses its own height function; Jolt terrain is only for debris.
- Do not add a terrain add-on: map size is small and the material must match.

---

## 8. Grass and crops [SRC grass.js]

Three rings, all computed in the vertex shader from the cell hash:

| Ring | radius | cell m | blades per cell | segments | width |
|---|---|---|---|---|---|
| fine | bladeN | .25 | blades (9/13/15) | 5 | 1 |
| mid | grassN | .5 | max(5,.62*blades) | 2 | x1.5 |
| far | tuftN | 1.1 | max(6,.66*blades) | 1 | x1.5 |

Tile = 16x16 cells; `gl_InstanceID & 255` = cell; CPU frustum-culls tiles and sorts near to far. Density and height from gM, trample map and noise. Wheat = stalks with ears when gM height > .36; maize/sorghum (>1.45 m, uBio.x>.5) = crossed textured quads, atlas crops2.webp 4x2, cell .74 m; CPU `high()` keeps an 88x88 max height grid for occlusion of the camera and sight.
Laid flat by `smoothstep(.12,.75,trample)`; wind `(noise(p/70+t*(.035,.018))-.5)*.55+.12*sin(2.1t+.7x+..)`; blade width x(1+.085D); translucency `.30+.75*pow(max(dot(-V,sun),0),3)`; ring hidden when camera height > 1.35 R.

Godot: one `ArrayMesh` = one cell's blades; one shared `MultiMesh` of 256 instances per ring (cell offsets in the transform); many `RenderingServer` instances of that MultiMesh, one per visible tile, each with tile transform and custom AABB; the engine culls tiles, sorts opaque front to back, and `cast_shadow=OFF` (contact shadows give the grounding). Blade vertex uses `MODEL_MATRIX` origin + `INSTANCE_ID` for the hash. Update the tile set only when the camera crosses a tile. Tile counts at "high" [EST]: fine 4 m tiles within 150 m = ~4400 (frustum ~1100), mid 8 m within 330 m = ~5300 (~1300), far 17.6 m within 440 m = ~1960 (~500). That is 3000 visible instances x 256: heavy vertex load (fine ring ~1100*256*13*10 tris = 36 M); **reduce the fine radius to 60-80 m and use MSAA + alpha-free geometry**. The web build pays the same cost; measure first.
Grass is opaque geometry: it needs no alpha test. Interaction: sample the wear map (12.1).

---

## 9. Trees [SRC tree3.js]

`build(k)` (exported) grows species k deterministically: `{k,o,L,cy,sx,sy,h}`, `L[0]` near [wood geo, leaf geo], `L[1]` reduced (1/2-1/4 of leaf cards, each enlarged 1.3-1.72x), `L[2]` and `L[3]` shadow versions. Attributes: position f32x3, normal i16x4 norm, uv f32x2, color u8x4 = (sky visibility AO, random, position along card, alive). `SPEC` lists 28 species: oak oak2 ash aspen poplar willow pine bare olive thorn fruit mulb fir larch sugi cypress palm bamboo bush maq thornb sage dry hedge fern ichu cact agave.. with height h and radius R. `twig(k,S)` (twig.js, exported) draws the leaf-spray textures {c,n}.

LOD: `kh=clamp(sqrt(h/13),.26,1.12)`; near mesh d<`r0=tree0*kh`; reduced to `r1=treeR*(h<4?clamp(h/4,.35,.8):1)`; beyond: hemi-octahedral impostor NxN views (8-12) of F px (96-160), 2 targets (sqrt colour + coverage; normal scaled by AO). Transitions: interleaved-gradient-noise dither over 4 % of the distance. Cap 2600 instances per list.
Wind: bend `.022*hy^1.5*min(h,12)`, leaf flutter amplitude `.012+.03*gust`.
Leaf light: `al*(nl*.74+.26)*.98` front, translucency `al*(1.42,1.50,.46)*(max(-nl*.6+.3,0)*.42+b^3*.62)`, ambient `amb*(.30+1.02*ao)`; alpha test .46 with derivative sharpening + alpha to coverage; tree tint and snow uniforms.

Godot: export the 4 geometry variants per species; MultiMesh per (species, 64 m cell, LOD) with `visibility_range_begin/end` (margin 0, fade mode disabled or own dither: the built-in fade forces transparency [DOC U16]); keep `alpha_to_coverage` render mode + `ALPHA_ANTIALIASING_EDGE` [DOC U7]; port the impostor shader; bake impostors in Godot once with a SubViewport or export the web render targets. Shadow: near split uses L[2], others L[3] or the impostor drawn facing the sun.

---

## 10. Water (terra.js:166-179) [SRC]

Ripples: two flow-mapped noise phases, period 1/.16 s; Fresnel `.02+.98(1-nv)^5`, max .86; reflection = sky at lod 2.2, dark bank below R.y .22; absorption `al=1-exp(-depth*q*1.9)`, body `mix(wt,w,..)` from the palette; sun glint `nh^420*7+nh^60*.18`; foam at shoreline, shallows, sea swell. Blend mode premultiplied, renderOrder 4.
Godot: spatial shader, `blend_mix`, `depth_draw_never`, read `hint_depth_texture` for depth, sky function for reflection; SSR optional on ultra. Swell and naval water are out of scope (land first).

---

## 11. Particles, smoke, tracers, explosions

### 11.1 Smoke and debris sprites (fx.js) [SRC]

Ring buffer of N (3000/5500/9000/14000) sprites; call `add(x,y,z,vx,vy,vz,life,s0,s1,kind,alpha,t)`.
Motion: `p = p0 + v*(1-e^{-1.6 a})/1.6`; wind drift `wind*(a-(1-e^{-.8a})/.8)*(.75+.5seed)`; size `mix(s0,s1,1-e^{-3.2k})*(1+.55k)`, k=a/life; alpha `*smoothstep(0,.05,k)*(1-k)^1.35`; soft intersection with ground height and fade near the camera.

| kind | what | colour | extra |
|---|---|---|---|
| 0 | black-powder smoke | .86,.86,.88 | |
| 1 | soil clod | uSoi | ballistic y -4.9t^2 |
| 2 | soil dust | uSoi | no wind |
| 3 | dust | uDst | |
| 4 | dark grey | .30,.27,.24 | |
| 5 | lyddite yellow | .58,.52,.20 | |
| 6 | water spray | .86,.93,.97 | -4t^2 |
| 7 | flame | emissive x(2.2+7h) | |
| 8 | earth column | uSoi | drag .85, -3.9t^2, fade exponent .75 |
| 9 | black smoke | .085,.080,.075 | |

Light: six-way lighting from three 4x4 flipbooks `smoke_a` (+axes), `smoke_b` (-axes), `smoke_d` (density). CPU bucket sort back to front, 2048 buckets of .5 m.
Recipes (fx.js:43-67): musket (flash .75 m, puff alpha .62, cloud life 17-34 s, .26 -> 2.3-3.8 m), smokeless, cannon (17 puffs life 15-30 s + 5 dust), jing, mg, shell, he, shrap, dirt, wade, dust. Copy the numbers literally.
Flash list: 400, additive, life .07 s (.11 s if > 2 m).

Godot: one MultiMesh quad mesh, capacity N, CPU radix/bucket sort in the job system each frame, 14 parameters packed into the 20 floats (transform rows used as raw data with `skip_vertex_transform`, read back through `MODEL_MATRIX`; node transform identity; fixed custom AABB of the map). Material `shaded` with `light()` doing the six-way mix: it then receives the engine's real shadows (whether the web smoke samples its shadow maps was not checked). `render_mode blend_premul_alpha, depth_draw_never, cull_disabled`; additive flames use the same shader with premultiplied alpha 0. No GPUParticles: the sim needs persistent, sortable, inspectable smoke because smoke blocks sight.
Draw smoke at half resolution? Not supported by a built-in switch [UNVERIFIED]; limit overdraw by merging old puffs (k>.6) and by the near-camera fade.

FogVolume: Forward+ only; finite range (`volumetric_fog_length` 64 m default), 64x64x64 froxels, ghosting on moving volumes, thin volumes flicker [DOC U17]. Use only as an optional close-range layer (gas clouds, smoke screens, morning mist within ~150 m), never as the main powder smoke.

### 11.2 Tracers, shells, arrows [SRC w1_view.js, fx.js]
- Tracer: max 700, additive colour (5,2.6,.9), length 9 m, width `.05+.0016*D`, speeds 520 default, AA 620, heli 650, some 680; every second MG round; AP shells at real speed.
- Round shot: 64 spheres r .10, scaled + d*.007.
- Arrows: 1500, ballistic in shader `p=A+d*q/T, y+=4.9q(T-q)`, stick for 14-28 s; visual speeds bolt 62, javelin/pilum 21, stone 38, bola 19, default 46; lengths .46/1.45/1.9/.1/.2/.86.
- In the port **all of these are drawn from the sim's projectile SoA** (one physics model): instance = previous and current tick position; stretch between interpolated positions. No separate visual ballistics.

### 11.3 Explosions (w1_view.js:94-104) [SRC]
Scale `q=(kg TNT/6.5)^(1/3)`. For q=1: 7 flash sprites, 38 clods, 34 earth-column sprites in 6-9 jets up to 29 m/s, 9 black, 10 grey, 13 ground-ring puffs; variants for hand grenade, air burst and water. A global per-second budget throttles counts in barrages. Camera shake `.24q*exp(-d/46q)`, decays `exp(-5dt)`; general shakes use `max(cshake,.14*exp(-d/60))`.
Dust: cavalry v>5: rate `G*(.3+1.1*dry)`; walkers v>.9; wading in water types 3,4,5. Region dryness DRY (amb.js): des 1, dry 1, loe .85, mes .8, veld .8, med .75, mx .7, step .6, and .6, cri .6, nch .5, snow .4, eu .22, sch .12, jp .12, win .12, aut .10, eng .10, hol .08, default .2.

### 11.4 Weather and ambience (amb.js)
Snow 1300/3000/5000 flakes, leaves 50/110; birds (crow, gull, kite, dove, stork) shader-animated; windmill sails; chimney/campfire smoke within 950*fd m from 8/16/26/36 emitters. Use GPUParticles3D attached to the camera for snow and leaves.

---

## 12. Decals, craters, blood, corpses

### 12.1 Wear map (view.js) [SRC]
1024^2 canvas over 1400 m, blend 'lighten'. R = trampled, G = crater (G>.82 kills grass, darkens). Stamps `(r,g,b,a)`: corpse (235,50,0,.95) radius .62 * (1.9 infantry/2.6 cavalry/4.6 big) px; crater radial (255,255,0) centre -> (230,150,0,.8) at .55 -> 0; infantry steps (190,60,0,.55), cavalry (215,80,0,.6); updated every 8 ticks (main.js:59).
Godot: 2048^2 RGBA8, CPU byte array written by the presentation job, dirty 64x64 tiles uploaded with `RenderingDevice.TextureUpdate`/`ImageTexture.Update`; B = blood, A = scorch (both new).
Real craters in WW1+ maps change geometry (dig layer, 7.5); pre-gunpowder and Napoleonic craters are only the wear map plus normal darkening.

### 12.2 Blood
**The web game draws no blood at all** (grep for blood/gore/血 over js found only sword fullers, eye veins, elephant 'gore' events and naval code) [SRC]. Any blood in the port is new design: wear map channel B plus at most 256 short puffs; provide an off switch.

### 12.3 Corpses
Soldiers stay as instances in the last frame of the death clip. Limits by tier: 600/1800/unlimited/unlimited. Port: move settled corpses into a static per-cell MultiMesh (LOD1-3) that is never rewritten; hide weapons below LOD2.

### 12.4 UI ground markers (view.js `dec/box`)
Max 1600 quads: dA(x,h,z,rot) dB(w,l,kind 0 quad/1 ring/2 chevron) dC rgba, height +.12 m, no depth test. Godot: one MultiMesh, `depth_test_disabled`, priority high.

### 12.5 Impact marks on armour (v_veh.js:58-59) [SRC]
First draw: ray (from 1.6 m outside, 4.5 m long) against the hull/turret part mesh, then a mark is glued there. Calibre c in m: k1 penetration `hol` r=max(.022,.66c); k2 HEAT `sot` .16+1.2c + `hol` max(.018,.34c); k3 HE-type `sot` .35+2.2c + `hol` .05+.9c; k4 splinters `sot` .22+2.4c; else glance `gou` max(.018,.62c). Each is a small mesh, not a texture. Same approach works in Godot (MultiMesh of 3 mark meshes parented to the vehicle matrix). Engine `Decal` nodes count towards the 512 clustered elements: do not use them for hundreds of marks.

---

## 13. Flags (fx.js) [SRC]

`flagTex(k)` draws a 512x448 canvas per key; not exported, but `Flags` is: `need(k)` then `.s[k].tex.image`. Keys: fr gb pr nl es sp fv fb fk sw hr au px ge az gk mk pe qn zo ro ca se ga ri pa de ha xn eg ht my yi zw nv el ji cu mf um vk ag nm tg cr ay mo sg en fq ot mg pt te jn ec nd mi jn_wo ic ic_hu ep ao ru am us cs pk fi ah bx bw bc rs qg qb bk bk_ai aoi jn_tk jn_ue jn_im jn_to jn_is bk_ch ec_r fz gz uz zu jp. Keys in the `ZIB` set need un-mirrored text on the back face.
Cloth: plane 18x10, about .98 x .88 m on a 3 m pole, analytic vertex shader (fx.js:232), max 32 per type. In the port the faction may be any of 8: add a neutral faction-colour pennant or selection tint so eras can be told apart in the free-for-all [EST].

---

## 14. Vehicles, wrecks, buildings (visual side)

- Rigs (w1_mat.js): instance rows i0,i1,i2 (3x4) + iS(seed, burn, track phase, mud); vertex attributes aC (rgb + material id), aU, aD (badge or track offset). Material ids: 0 painted plate with rivets,1 steel,2 track,3 wood,4 fabric,5 rubber/dirt,6 dark glass,7 gunmetal,8,9 sandbag,10,11 rusty,12 varnish,13 soil,14,18,19 concrete/stone,20 water,21 see-through glass (separate pass). Camo `uCm.x` 1 blotch,2 lozenge,3 bare metal; badges 1-40, stencil digits 40-99.
- Visible crew (v_veh.js:5-9 table `SV`): clip, seat position, heading, in turret or not; drawn within 420*fd m; commander rises from the hatch (1.45 m below eye) at .9/s, sinks at 1.6/s; loader animation runs 3.6 s after each shot; two men repair a thrown track.
- Blown turret (v_veh.js:65): parabola, T=1.5-2.1 s, height 3.2-7.4 m, lands 1-3 m beside the hull, 65 % upside down; scorched ring stays. In the port give this to Jolt with an initial impulse.
- Fire: flames for `u.fir`, ramps over 2.2 s, 26 flames/s + 12 dark puffs/s; damaged engine 3-4.5 puffs/s.
- Buildings (wreck.js): on first hit the house's triangle range is hidden in the static mesh and cut (worker, shards.js) into pieces: farm 1250, landmark 820, house 460, times .6/.9/1.25/1.5 by tier. Pieces carry load through neighbours to the ground; unsupported pieces fall. Impact velocity `clamp((J||900)/mass,.8,13)` m/s. At most 180/420/800/1300 pieces in flight, more settle instantly; crumbs 450/1100/2200/3600. Integration step <= .024 s, gravity 9.81, drag `exp(-.8*h*dr)`. Piece transforms live in a float texture 64 pieces per row x 3 texels (pivot+age, pos+visible, quaternion).
  Godot: keep the cutting and the support graph as plain C# (sim side, because cover and paths change), draw with the same texture technique or a per-building MultiMesh; let Jolt move only the loose pieces (17.8).

---

## 15. Quality tiers [SRC view.js:12-16, main.js:4,68-71]

| Setting | low 流畅 | mid 均衡 | high 精细 | ultra 极致 | meaning |
|---|---|---|---|---|---|
| hero | 4 | 9 | 17 | 30 | hero mesh radius m |
| fd | 1.5 | 1.8 | 2.3 | 3 | detail distance factor for props |
| sh | 1024 | 2048 | 4096 | 4096 | shadow map px |
| sh0 | 46 | 58 | 70 | 85 | near cascade |
| sh1 | 300 | 420 | 520 | 620 | mid cascade |
| sh2 | 1100 | 1700 | 2500 | 3400 | far cascade |
| msaa | 0 | 4 | 4 | 8 | |
| ao | 0 | 8 | 12 | 18 | samples |
| px | .8 | 1.25 | 1.75 | 2 | max device pixel ratio |
| lod | 14/55/230 | 32/140/480 | 55/230/800 | 95/420/1400 | troop LOD m |
| grassN | 0 | 230 | 330 | 460 | |
| tuftN | - | 300 | 440 | 600 | |
| bladeN | - | 92 | 150 | 220 | |
| blades | - | 9 | 13 | 15 | per cell |
| cropN | 230 | 380 | 560 | 720 | crop radius |
| treeR | 160 | 310 | 480 | 720 | tree mesh radius |
| tree0 | 18 | 36 | 62 | 110 | full tree radius |
| impN/impF | 8/96 | 9/128 | 10/144 | 12/160 | impostor views/px |
| smokeN | 3000 | 5500 | 9000 | 14000 | |
| corpses | 600 | 1800 | unlimited | unlimited | |
| anim budget | 12 | 22 | 36 | 36 | loose horses etc. |

Adaptive ladder (main.js:4): `[resolution scale, far factor]` = [.5,.5][.58,.55][.68,.6][.78,.7][.88,.8][1,.85][1,1][1,1.25][1,1.6][1,2.1], start index 6; every 60 frames: smoothed frame time > 25 ms -> down one step (hold 12 s, doubles up to 240 s if an upgrade failed), < 18.6 ms -> up one; if 5 consecutive downgrades give < 6 % gain the GPU is not the bottleneck and quality is restored. "细节距离" fixes `far` (up to 4). Port this logic with `Viewport.Scaling3DScale` and the LOD factor.

Camera (view.js:81): fov 40 (52 portrait; three.js fov is vertical, same as Godot KEEP_HEIGHT), near `clamp(d*.02,.25,3)`, far 14000, distance 5-620 m, pitch .03-1.35, smoothing `1-exp(-9dt)`, looks at ground+1.3+min(1.2,.02d), at least 1.25 m above ground.

---

## 16. Audio

### 16.1 Generation [SRC synth.js, w1_snd.js, w3_snd.js, ruinsnd.js, audio.js]
Everything is synthesised into mono `Float32Array` by plain array maths; no WebAudio needed. HI=44100, LO=22050 Hz. `Math.random` is used, so takes differ per run: render once, ship the files.

| List | Module | Keys |
|---|---|---|
| LIST `{k,sr,n,f}` | synth.js:115-116 | bara gruff bigstep bigfall elwalk mus musF can canF drA drT bass tramp wind steel sabre wood rodU rodD flesh body grunt cry yell dirt trot gallop walk runL hurrah vive roar brawl neigh snort horseF ball zip groan roll wheels trump bugle lark twang whoosh thud conch whoop hue tepo rifle gat shell horn gong |
| extra | synth.js | rattle (3 variants, `FAR.rattle([musF takes])`), `impulse(sr,ch)` 2.6 s stereo reverb IR |
| RLIST | ruinsnd.js | stone crash smash fire |
| WLIST | w1_snd.js | hmg hmgF lew lewF rifF gren heb tube whis flut cha smg vil ping clang tank trk car aero flam whst front debr |
| W2L (private) | w1_snd.js | m34 m42 m42F stg pps ac acF garS clip bazS rktS siren flkS tank2 |
| W3L (function) | w3_snd.js | m16 akm ak7 arF m60 pkm saw m50 avc c1 c1F mini gatF gat2 agsS rot2 rot4 rotB jet mslS hiss |
| NLIST | nv_snd.js:27 | sea wash creak ... (naval, not needed) |

Suffix F = far version.

### 16.2 Playback model
gain `g*ref/(ref+d*ro)`, culled < .0032; start delay `min(1.8,d/340)` s; low-pass `max(320, f0/(1+d/85))` Hz (f0 16000); reverb send `min(1.1,.10+d/330)`; rate jitter +-7 %; pan from camera yaw +-.88; 60 voices (84 with priority); near/far take cross-fade musket 50-130 m, cannon 100-230 m, generic `two(m=170,w=90)`; buses sfx 1, vox .85, mus .8, amb 1; compressor -20 dB 2.6:1 then limiter -4 dB 20:1; loops for hooves, wheels, engines, rotors, brawl, fire; Doppler `clamp(1/(1+vr/320),.8,1.25)`. Drum patterns `DR`, nation shouts `WHO/HUR/CN`.

### 16.3 Godot
Export 16-bit WAV, import as `AudioStreamWAV` (loop points for the loops). Own voice manager with 64 `AudioStreamPlayer3D` (or `AudioServer` polyphony via `AudioStreamPolyphonic`), `attenuation_model` disabled, volume/pitch/filter set by the formulas above; delay by queueing the start time. Sound speed: with a universal physics model use 340 m/s and drop the 1.8 s cap for artillery on large maps. Buses: AudioEffectCompressor, AudioEffectHardLimiter, AudioEffectReverb. A convolution reverb is not known to be built in [UNVERIFIED]: approximate the IR with AudioEffectReverb, or pre-render a wet far take.

---

## 17. Godot 4.8 .NET technical plan

### 17.1 Version facts
- Godot **4.8 stable** was released 10 December 2026 [web coverage U18; release page U1]. **.NET 10 SDK is the minimum**, C# 13/14 available, Visual Studio 2026 for VS users [DOC U1, U19]. Neither Godot nor the SDK is installed on this machine (task statement); the .NET build of the editor and matching export templates are needed.
- On Windows new projects default to **D3D12** (since 4.6); Vulkan selectable with `rendering/rendering_device/driver.windows` or `--rendering-driver vulkan` [DOC U5, U20]. Test both; ship the faster, keep fallback on.
- Jolt is the default 3D physics for new projects since 4.6 [DOC U5].
- Relevant 4.8 additions: texture mip streaming (experimental, off by default), contact shadows, multi-bounce AO, non-allocating physics queries, lower C#/C++ interop cost [DOC U1].

### 17.2 Solution layout
```
/sim        QianNian.Sim.csproj        net10.0 class library, no Godot reference, deterministic, tests + headless runner
/sim.tests  xUnit
/cli        console app: balance runs, replays
/game       Godot project (.csproj Sdk="Godot.NET.Sdk/4.8.0"), <ProjectReference Include="..\sim\..."/>
/tools      baker page (JS) + converter
```
The docs do not describe project references explicitly [DOC U19]; it is ordinary MSBuild and works like any other library [EST].

### 17.3 Threads
Rules [DOC U21]: scene tree is main thread only; servers may be called from other threads only when their thread-safe setting is on; `Rendering > Driver > Thread Model = Separate` exists but **has known bugs**; `physics/3d/run_on_separate_thread` default false and called experimental for Jolt [DOC U15].

Recommendation [EST]:
- keep the rendering thread model at its default (I believe "Safe" [UNVERIFIED]; not "Separate") and call RenderingServer from the main thread only (the upload is ~1-3 MB per frame);
- the sim runs on its own dedicated .NET thread at 20 Hz; inside a tick use a fixed partition over regiments/cells with a custom pool or `Parallel.For` with preallocated per-worker buffers. Order-dependent reductions are merged in partition order so results do not depend on thread timing;
- use .NET threads for all C# work, not `WorkerThreadPool`: its tasks go through `Callable` marshalling. Leave 1-2 cores to the engine (it uses its own pool for culling above 1000 instances: `threaded_cull_minimum_instances` [DOC U5]);
- mesh/texture creation from loaded files: decode on worker threads, create server objects on the main thread with a per-frame budget (2 ms).

### 17.4 Sim to view handover
Three snapshot buffers (SoA, pinned arrays): sim writes C, publishes with `Interlocked.Exchange`; the view reads A,B and interpolates with alpha = (now - tB)/0.05, i.e. rendering is one tick (50 ms) behind. Snapshot per soldier: x,y,z f32; heading f32; action u8, clip start tick, target, speed, flags = 32 bytes; 10k = 320 KB. Projectiles: position at tick start and end + spawn/impact sub-tick time, so shots start at the muzzle and end at the body.

### 17.5 Anti-aliasing and motion vectors
- The vertex shader runs **twice** when motion vectors are on: once with the previous multimesh half, previous transforms and previous TIME, once with the current ones [DOC U4]. So instance data stored in the MultiMesh gives correct motion vectors for free, but only if **the same soldier keeps the same instance index** in consecutive frames, and global uniforms/textures updated by you are the current ones in both passes.
- LOD binning changes indices constantly: TAA/FSR2 would ghost. Default choice therefore: **MSAA 4x + SMAA** (both available in Forward+ [DOC U12]), alpha-to-coverage for leaves, as the web build does. Offer FSR1 for low-end scaling. FSR2/TAA only after giving soldiers stable slots (hidden instances scaled to zero).
- There is no DLSS/XeSS in the official docs [DOC U11].

### 17.6 Upload path and garbage
- C# bindings mark packed-array arguments as `ReadOnlySpan<T>` compatible [DOC U22]; `MultimeshSetBuffer` should accept a span over a reused `float[]`. Check the overload in IntelliSense [UNVERIFIED overload]. Each call still copies into a native PackedFloat32Array.
- Documented costs: passing arrays/strings marshals; implicit string -> StringName/NodePath allocates [DOC U19]. Cache `StringName`s, use `Rid`s and servers, never per-soldier nodes.
- No allocations in the tick or frame path: struct events in preallocated rings, no LINQ, no closures in `Parallel.For` (cache the delegate), `ArrayPool` only at load.
- GC: workstation + background GC are the defaults; keep them (`ServerGarbageCollection=false`, `ConcurrentGarbageCollection=true`) [DOC U23]; at battle start `GC.Collect()` then `GCSettings.LatencyMode = SustainedLowLatency` [EST].

### 17.7 Loading custom binary meshes
Two routes:
1. `ArrayMesh.AddSurfaceFromArrays(primitive, arrays, blendShapes, lods, flags)` with managed arrays. Custom channels: `PackedByteArray` for RGBA8 formats; format bits `ARRAY_CUSTOM_RGBA8_UNORM(0) << ARRAY_FORMAT_CUSTOM0_SHIFT(13)`, 16, 19, 22 for CUSTOM1-3 [DOC U24]. Optional `ARRAY_FLAG_COMPRESS_ATTRIBUTES` (needs normals+tangents or positions only) [DOC U24]. Simple and robust: use this first.
2. `RenderingServer.mesh_create_from_surfaces(Array<Dictionary>)`: raw vertex/attribute/index byte buffers, keys primitive, format, vertex_data, vertex_count, aabb, ... [DOC U2]. Faster, but the layout is internal and versioned: only if route 1 is measured as too slow.

Asset container [EST]: at bake time write per unit `<key>.qnb` (little endian): magic, version, meta (JSON), 4 LOD blocks already in Godot winding and channel layout, textures as BC7 (colour+dye alpha) and BC5/BC7 (normal+packed z) with mips. 845 units: do not load all; load the units of the chosen battle asynchronously (typically 20-40 types, ~20 MB). WebP can be decoded by `Image.LoadWebpFromBuffer`, then `Image.GenerateMipmaps()`; run-time BC7 compression is slow, so compress once and cache in `user://` or do it in the bake.
Animation texture: `Image.CreateFromData(w,h,false,Image.Format.Rgbah,bytes)` -> `ImageTexture`; nearest filter, no mips, never streamed or compressed. Max width 162 bones*3=486, height = frame count (< 16384).

### 17.8 Jolt for debris and ragdolls
Settings under `physics/jolt_physics_3d/` with defaults [DOC U5]: `limits/max_bodies` 10240, `max_body_pairs` 65536, `max_contact_constraints` 20480 (exceeding pairs/constraints drops collisions at random), `temporary_memory_buffer_size` 32 MiB, `max_linear_velocity` 500 m/s, `simulation/velocity_steps` 10, `position_steps` 2, `allow_sleep` true, `sleep_time_threshold` .5 s, `sleep_velocity_threshold` .03 m/s, `bounce_velocity_threshold` 1.

Recommended [EST]: 60 Hz physics, velocity_steps 4, position_steps 1, sleep_velocity .1, max_bodies 16384, temp buffer 64 MiB. Create through `PhysicsServer3D` (BodyCreate, BodySetSpace, BodyAddShape with shared shapes, BodySetState, `BodySetForceIntegrationCallback` avoided; read transforms by `BodyGetState` each frame for awake bodies or by the state sync callback). Budgets: 800 awake pieces "high", 1500 "ultra"; pieces collide with terrain/buildings, not with each other beyond the 300 newest (layer/mask), freeze to static after sleep, then merge into a static mesh/MultiMesh.
Ragdolls: at most 24-40 at once near the camera (6-11 bodies each, cone-twist joints; Jolt ignores soft-limit parameters [DOC U15]); map physics bodies onto the vertex-animation skeleton by writing a per-ragdoll matrix block into a small dynamic float texture with the same 3-texel layout, and draw that soldier with row = ragdoll row. Everyone else plays death clips.
Hard rule: **Jolt results are cosmetic**. The sim (hits, cover, rubble height) never reads them; Jolt run in the engine is not part of the deterministic sim. Projectile speeds exceed 500 m/s and would tunnel: projectiles stay in the sim.
`get_contact_impulse()` is only an estimate made in advance [DOC U15].
4.8 has non-allocating ray query classes [DOC U1]: use them for camera collision and picking if you use engine physics for that; otherwise use the sim's height function.

### 17.9 Occlusion and culling
CPU occlusion (Embree raster of occluders; tests each instance's AABB) [DOC U25]. Regiment AABBs are large and rarely fully hidden; expected gain is small on open fields. Use it only on town maps: `BoxOccluder3D` per house (toggle visibility on collapse; moving occluders force a BVH rebuild), terrain as one coarse `ArrayOccluder3D`. MultiMesh geometry is not baked into occluders automatically [DOC U25].
Visibility ranges are measured from the camera to the AABB centre [DOC U16]: use small cells for trees/props.

### 17.10 Command line, headless, screenshots, export
- `--headless` = display driver headless + dummy audio, no rendering device is created [DOC U20, U26]: good for sim tests inside Godot, **cannot take screenshots**. Pure sim tests should not need Godot at all.
- Official offscreen rendering is not merged (proposal #5790, PR #103062, #94530) [U26]. So visual tests need a real GPU session with a window (it may be small/minimised off-screen).
- Movie writer: `Godot_v4.8_console.exe --path game --write-movie out/frame.png --fixed-fps 30 --quit-after 120 --resolution 1920x1080 -- --scene=waterloo --cam=3` writes a lossless PNG sequence + WAV; window size is clamped to the screen [DOC U20, U27]. `--fixed-fps` makes view time deterministic.
- Single shots: own `TestShot` node reads `OS.GetCmdlineUserArgs()`, loads scene/camera/seed, runs the sim N ticks synchronously, waits ~10 frames (shader compile, AO/glow settle), then `await ToSignal(RenderingServer, RenderingServer.SignalName.FramePostDraw); GetViewport().GetTexture().GetImage().SavePng(path); GetTree().Quit()`. A SubViewport allows sizes larger than the screen.
- Shader compile stutter: draw every material once behind the loading screen; pipeline cache on disk is on by default [DOC U5].
- GPU timings: `--gpu-profile`; `--benchmark` editor only [DOC U20].
- Export: preset "Windows Desktop" in `export_presets.cfg`, x86_64; `godot --headless --path game --import`, then `godot --headless --path game --build-solutions --quit`, then `godot --headless --path game --export-release "Windows Desktop" build\QianNian.exe` [DOC U20 for the options]. Needs export templates of exactly the same version, .NET flavour, and the .NET 10 SDK. Output = exe + pck + `data_<assembly>_windows_x86_64\` folder with the runtime [EST from 4.x behaviour]. Embedded pck limit ~3.75 GB [DOC U28]. Code signing optional (SignTool).
- Big data: keep `.qnb` files outside the resource system (add `*.qnb` to the export filter, or ship a separate folder/pck) so the editor does not import 845 units.

### 17.11 Recommended project settings (start values)
```
rendering/renderer/rendering_method = forward_plus
rendering/rendering_device/driver.windows = d3d12     ; compare with vulkan
rendering/anti_aliasing/quality/msaa_3d = 2 (4x); screen_space_aa = SMAA; use_taa = false
rendering/lights_and_shadows/directional_shadow/size = 4096 ; soft_shadow_filter_quality = 2
rendering/lights_and_shadows/contact_shadow/enabled = true
rendering/lights_and_shadows/multi_bounce_occlusion/enabled = true
rendering/lights_and_shadows/use_physical_light_units = false
rendering/textures/default_filters/anisotropic_filtering_level = 3
rendering/textures/streaming/enabled = false          ; experimental
rendering/limits/cluster_builder/max_clustered_elements = 512
physics/3d/physics_engine = "Jolt Physics" ; physics/common/physics_ticks_per_second = 60 ; physics_interpolation = false
rendering/occlusion_culling/use_occlusion_culling = false (true on town maps)
```

### 17.12 Work order [EST]
1 bake one infantry unit + anim.json -> troop shader + 10k static test, measure; 2 LOD binning + shadow proxies; 3 terrain chunk + ground shader + fog/tonemap comparison screenshots against the web; 4 sim snapshot interpolation; 5 smoke + tracers; 6 grass/trees; 7 vehicles, buildings; 8 audio.

---

## 18. (a) What can be exported automatically from the browser

Run the web game (needs a local static server and a browser, not available in this task), then use dynamic `import()` in the console; `window.G` is the game (main.js:73), `G.view` the view, `G.view.W` the world. Vertex data are plain typed arrays; download as Blobs or POST to a local receiver.

| What | Call | Shape / size |
|---|---|---|
| Unit meshes, textures | no browser needed: parse `units\*.json` directly (base64) in C#; except cold-war recolour: `dye.js redye(k,p)` or port the DYE table | 845 files, 571 MB base64 |
| Animations | parse `assets\anim*.json` + `.b64.json` directly | ~39 MB base64 |
| Hero meshes (clothes, hair, subdivided) | `kit.js want(k, a, t)` with t=0/1; returns null first, poll until a BufferGeometry; `a` = loaded unit pack from the view (`want` needs `a.buf,a.meta,a.c,a.n,a.cav,a.big`) | per unit 20-60k triangles, attributes incl. aM; bake only for units in use |
| Weapons, gun crews' arms | `w1_gun.js gunGeo(k)` for k in `GUN8`; `armGeo(k)`; `shGeo(k)` for k in `SH`; `armKey(kind,nation)` | {p,n,c,u,d,i,nv} |
| Vehicles | `w1_veh.js part(key)`, `pose(k,m,o)`, `camo(k)`, `HT` hatches, `gunAt` | same geometry record; key `<veh>/<part>/<nation>` |
| Aircraft | `w1_pln.js part(key)`, `pose`, `camo`, `PROPS` | same |
| Bevel level | `BQ.seg` in w1_geo.js affects tessellation; set as for "ultra" before calling | |
| Impact marks | `v_veh.js part('hol'|'gou'|'sot'|'hch'|'hcq'|'rng')` | small meshes |
| Trees | `tree3.js build(k)` for k in `SPEC` -> `.L[0..3][0..1]`; `twig.js twig(k,1024)` -> {c,n} textures (GPU, read back); impostor targets via the grove material uniforms `uImC,uImN` | 28 species, 4 levels, leaf textures 1024^2 |
| Houses | `house.js construct(W,D)` -> `Mk` {P,N,U,C,L,I arrays, rec} per map | per map mesh |
| Ground bake | `G.view.lr[mapId].g` = {gC,gM,gN,gL,fC,P,so}; read with `renderer.readRenderTargetPixels` | 4x 2048^2 RGBA8 + 2048^2 far |
| Palettes | `pal.js PAL, CC` -> JSON | small |
| Flags | `new Flags(..)`; `need(k)`; `.s[k].tex.image.toBlob` | ~95 PNG 512x448 |
| Sounds | `Audio` instance `.raw` = [{k,sr,d:Float32Array}] (`G.audio.raw`) or run the lists of 16.1 | ~150 clips, est. 30-60 MB WAV |
| Reference screenshots | `cv.toBlob` after `G.view.draw`, fixed seed (`G.seed`) and camera (`G.view.c`) | for the colour match |

Direct file copies: `assets\*.webp`, `tex2`, `tree2`, `sky2`, smoke flipbooks, noise.webp, crops2.webp, height/world/props/build/crop JSON.

## 19. (b) What must be rewritten by hand
1. All GLSL: troop, hero, ground, grass, crops, tree (leaf, bark, impostor), water, house material (`hmat`), wreck, rig material, smoke, flash, tracer, flag, sky, cloud shadow, fog, markers.
2. Presentation logic: act.js clip choice, crew stations, LOD lists, view.js events -> effects, w1_view.js/w3_view.js event tables, VehLife, wreck physics presentation.
3. Audio mixer and music/shout logic (audio.js), the synth itself stays in JS as a bake tool.
4. Camera, quality ladder, markers, minimap textures.
5. Shadow caster lists; everything three.js did through `Shadows` is replaced by the engine.

## 20. (c) Pitfalls
- Winding order and `cull` (1). Mirrored parts in vehicles rely on negative scales baked in the geometry record.
- Instance COLOR multiplies vertex COLOR (5.6).
- `multimesh_set_buffer` needs exactly capacity x 20 floats; wrong size draws nothing.
- MultiMesh without custom AABB recomputes the AABB on the CPU for every buffer update [DOC U3]: always set `custom_aabb`, enlarged by animation reach (pikes 5-6 m).
- Engine LOD, visibility range and occlusion act on the whole MultiMesh.
- `TIME` wraps after 3600 s; float precision of absolute times: keep times relative to a moving epoch.
- Light colours are sRGB in the inspector, web tables are linear.
- Web sun specular uses the /pi in D while its diffuse is x2.9: use light_specular .345 or metals burn out.
- AgX curves differ: match with a LUT, not by editing palettes.
- Trample/crater logic is view-only in the web for early eras but cover-relevant later: the sim must own craters now.
- Hero meshes are generated per unit at run time in the web (CPU seconds): bake offline.
- 571 MB of JSON: never load whole; never let the editor import it.
- Procedural `Math.random` in sounds and effects: bake once, seed effects in C#.
- Fixed limits in web code (smoke, flags 32 per type, lamps 8, tracers 700, arrows 1500, 160 heroes) were browser budgets, not design; re-tune.
- `smoothstep(a,b)` with a>b appears in several web shaders; rewrite as 1-smoothstep(b,a).
- MSAA with `discard` leaves needs alpha-to-coverage; without it use alpha hash + SMAA.
- Movie/screenshot runs need a window; headless gives no image.

## 21. Two-side assumptions found in the visual/audio code
- `view.side`, `view.hide(u)` = `sim.hidden(u, side)`: one viewer side, all others enemy. Needs viewer faction id + visibility mask per faction.
- Flags: `sc.sides[u.side].flag || nat`; `home>0 ? 0 : PI` for fleeing horses (act.js:24): each side's home edge is +z or -z. Needs a per-faction flee vector.
- main.js: `ai[1-side]`, `sides[1-side]`, `zones[side]`, `start(1-this.side)`, camera facing by `home>0`, over/`win` tests, `e.to[this.side]`.
- act.js:27,44: cheering when the *enemy* routs (`u.side===e.good`), `over.win===u.side`.
- act.js:22 `near(..., side, ...)`: "side<0 or same side".
- audio.js: `Dr=[0,1].flatMap(w=>units of side w)` drummers; `over` event `e.win<2`, `sides[e.win]`; music choice for two camps.
- view.js colours: own/enemy marker colours are binary. Needs 8 faction colours that stay readable on all palettes.
- Troop tint class iB.w has only 3 values (none, green, blue): extend to a faction index.

## 22. URLs
- U1 release page: https://godotengine.org/releases/4.8/
- U2 RenderingServer: https://docs.godotengine.org/en/4.8/classes/class_renderingserver.html and https://raw.githubusercontent.com/godotengine/godot/4.8-stable/doc/classes/RenderingServer.xml ; U2b MultiMesh: https://docs.godotengine.org/en/4.8/classes/class_multimesh.html
- U3 multimesh internals: https://raw.githubusercontent.com/godotengine/godot/4.8-stable/servers/rendering/renderer_rd/storage_rd/mesh_storage.cpp
- U4 Forward+ scene shader: https://raw.githubusercontent.com/godotengine/godot/4.8-stable/servers/rendering/renderer_rd/shaders/forward_clustered/scene_forward_clustered.glsl
- U5 ProjectSettings: https://docs.godotengine.org/en/4.8/classes/class_projectsettings.html
- U6 Environment: https://docs.godotengine.org/en/4.8/classes/class_environment.html
- U7 spatial shaders: https://docs.godotengine.org/en/4.8/tutorials/shaders/shader_reference/spatial_shader.html ; shading language: https://docs.godotengine.org/en/4.8/tutorials/shaders/shader_reference/shading_language.html (no storage buffers as uniforms listed; 16 per-instance uniforms max)
- U8 using MultiMesh: https://docs.godotengine.org/en/4.8/tutorials/performance/using_multimesh.html
- U9 mesh LOD: https://docs.godotengine.org/en/4.8/tutorials/3d/mesh_lod.html
- U10 light BRDF: https://raw.githubusercontent.com/godotengine/godot/4.8-stable/servers/rendering/renderer_rd/shaders/scene_forward_lights_inc.glsl
- U11 resolution scaling: https://docs.godotengine.org/en/4.8/tutorials/3d/resolution_scaling.html
- U12 3D antialiasing: https://docs.godotengine.org/en/4.8/tutorials/3d/3d_antialiasing.html
- U13 lights and shadows: https://docs.godotengine.org/en/4.8/tutorials/3d/lights_and_shadows.html
- U14 HDDAGI PR (open): https://github.com/godotengine/godot/pull/119869
- U15 Jolt: https://docs.godotengine.org/en/4.8/tutorials/physics/using_jolt_physics.html
- U16 visibility ranges: https://docs.godotengine.org/en/4.8/tutorials/3d/visibility_ranges.html
- U17 volumetric fog: https://docs.godotengine.org/en/4.8/tutorials/3d/volumetric_fog.html
- U18 4.8 coverage: https://hwbusters.com/news/godot-4-8-brings-texture-streaming-to-rein-in-vram-and-makes-net-10-mandatory-for-c-projects/ ; https://www.linuxcompatible.org/story/godot-48-stable-release-putting-all-the-pieces-together-lands-december-10-2026/
- U19 C# basics: https://docs.godotengine.org/en/4.8/tutorials/scripting/c_sharp/c_sharp_basics.html
- U20 command line: https://docs.godotengine.org/en/4.8/tutorials/editor/command_line_tutorial.html
- U21 thread-safe APIs: https://docs.godotengine.org/en/4.8/tutorials/performance/thread_safe_apis.html
- U22 C# bindings generator: https://raw.githubusercontent.com/godotengine/godot/4.8-stable/modules/mono/editor/bindings_generator.cpp
- U23 .NET GC settings: https://learn.microsoft.com/en-us/dotnet/core/runtime-config/garbage-collector
- U24 Mesh formats: https://docs.godotengine.org/en/4.8/classes/class_mesh.html
- U25 occlusion culling: https://docs.godotengine.org/en/4.8/tutorials/3d/occlusion_culling.html
- U26 headless/offscreen: https://github.com/godotengine/godot/pull/98247 ; https://github.com/godotengine/godot-proposals/issues/5790 ; https://github.com/godotengine/godot/pull/103062
- U27 movie writer: https://docs.godotengine.org/en/4.8/tutorials/animation/creating_movies.html
- U28 Windows export: https://docs.godotengine.org/en/4.8/tutorials/export/exporting_for_windows.html
- compositor effects (render thread, C# supported, runs before upscaling): https://docs.godotengine.org/en/4.8/tutorials/rendering/compositor.html

Docs and source pages were read through a summarising fetch tool, not word by word; quote-level details should be rechecked in the editor's built-in help.

## 23. Not read or uncertain
Source not read in full: house.js (hmat material), clothes/kit_* modules, hires.js, mane.js, twig.js, dye.js beyond exports, w1_field.js (header only), w1_hview.js, wreck.js beyond line 70 and `phys`, shards/core/ruin/ruinmat, w1_gun.js/w1_veh.js/w1_pln.js geometry bodies, nv_* (naval). Performance numbers marked [EST] were not measured: no engine, compiler or browser run was possible here.
Unverified engine points: pi factor on light energy; scale of IRRADIANCE/RADIANCE overrides; span overload of MultimeshSetBuffer; per-split shadow LOD trick; HeightMapShape3D diagonal; `mat3x4` in GDShader; debanding setting name; absence of convolution reverb; exact exported folder name; behaviour of indirect MultiMesh in shadow passes; quality of D3D12 vs Vulkan on the user's GPU.
