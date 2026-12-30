# Reports of the seven view modules (final)

## sky

Module "sky" is finished against its assignment: sky, sun, fog, hours, weather, post, terrain, water. Commit d730098 on w1/sky, tree clean, build 0 errors and 0 warnings. One problem is open: intermittent hangs at exit (first gap).

State taken over: the only uncommitted edit (GroundTest again=) was complete; I ran it and committed it first.

Defects found and fixed in this session:
1. Mid-distance ground was smeared into blobs. The large texture layer is now only blurred close to the eye.
2. Crater and trench walls had vertical streaks: texture unwrapping had the wrong sign and used sea-level height. Now unwrapped by slope length.
3. Automatic quality stayed at lowest resolution when the slowdown was not the GPU. It now returns to full quality and retries after 2 minutes. The first second is ignored, and 3D scale is reset for each battle.
4. Fallen snow showed its repeat in rows. Fixed with rotated noise layers.
5. In mist, rain, snow and dull weather, distant hills stood out as flat silhouettes. They now fade into the sky behind them.
6. Alpine mountains were a repeating grey tile with saw-tooth ridges. They now have forest, rock and snow line, and a finer ridge mesh.
7. Dusk sun was so red that fields looked like Mars. I toned it down, a deliberate departure from the web value.

How it works: SkyPart sets global shader parameters, sun with 4 stable shadow splits, panorama sky, rain/snow mesh, AO/bloom/grading and the quality ladder. TerrainPart draws 80x80 tiles of 15 m at 4 mesh steps (0.25, 0.5, 1, 3 m), with colour maps baked on the GPU at load; marks go into a run-time wear texture and craters update only their region. WaterPart draws rivers, lakes and sea with flow, foam, screen reflections and ripples.

### files
- D:\Claude\wt\sky\src\View\SkyPart.cs
- D:\Claude\wt\sky\src\View\SkyMood.cs
- D:\Claude\wt\sky\src\View\SkyPost.cs
- D:\Claude\wt\sky\src\View\Globals.cs
- D:\Claude\wt\sky\src\View\TerrainPart.cs
- D:\Claude\wt\sky\src\View\WaterPart.cs
- D:\Claude\wt\sky\src\View\Land\FineLand.cs
- D:\Claude\wt\sky\src\View\Land\Hills.cs
- D:\Claude\wt\sky\src\View\Land\Traces.cs
- D:\Claude\wt\sky\src\Dev\GroundTest.cs
- D:\Claude\wt\sky\shaders\globals.gdshaderinc
- D:\Claude\wt\sky\shaders\ground.gdshaderinc
- D:\Claude\wt\sky\shaders\ground_bake.gdshaderinc
- D:\Claude\wt\sky\shaders\ground_hills.gdshader
- D:\Claude\wt\sky\shaders\ground_mip.gdshaderinc
- D:\Claude\wt\sky\shaders\ground_paint.gdshaderinc
- D:\Claude\wt\sky\shaders\sky.gdshader
- D:\Claude\wt\sky\shaders\sky.gdshaderinc
- D:\Claude\wt\sky\shaders\sky_post.gdshaderinc
- D:\Claude\wt\sky\shaders\water.gdshader
- D:\Claude\wt\sky\shaders\weather_fall.gdshader

### api
- enum Era.View.Mark { Trample, Churn, Blood, Scorch } - kinds of ground mark
- TerrainPart.Stain(Vector3 pos, float radius, Mark kind, float strength) - leave a mark; strength 0..1, repeated calls add up
- TerrainPart.Wear(Vector3 pos, float radius, float strength) - trampling, same as Stain with Mark.Trample
- TerrainPart.Track(Vector3 a, Vector3 b, float w, float strength) - pressed track from a to b, w metres wide
- TerrainPart.Refresh(Stage s, float x, float z, float r) - recompute detail height, normals and tile bounds within r metres after Stage.Ground.Det changed; Crater events already call it
- TerrainPart.Height, Tint, Macro, Kind, Worn, Fine (Rid) - RenderingServer textures for other shaders: Height 401x401 (height, normal xz); Tint/Macro/Kind/Worn cover +-700 m; Fine 2400x2400 metres of detail height, valid only while HasDet is true
- TerrainPart.HasDet (bool), TerrainPart.Soil (Vector3) - whether detail height exists; local soil colour
- WaterPart.Ripple(Vector3 pos, float size) - ring on the water, 1 is about a small shell; Splash events already call it
- SkyPart.Mood (Mood), SkyPart.Pal (JsonElement), static SkyPart.Palette(LandData) - current light values and the map palette
- SkyPart.FeedSky(Rid material) - fill the uniforms of shaders/sky.gdshaderinc for a material that mirrors or fades into the sky
- shaders/globals.gdshaderinc: vec3 g_amb(vec3 n) sky light; float g_cloud(vec2 xz) cloud shadow factor for sunlight; void g_fog(vec3 w, vec3 cam, out vec3 col, out vec3 ex); vec4 g_haze(vec3 w, vec3 cam, inout vec3 alb), whose result goes into FOG
- Global shader parameters: g_noise g_time g_wind g_sun g_suncol g_night g_wet g_snow g_zen g_hor g_gnd g_fgc g_glo g_fg g_soil g_dust
- Set by SkyPart on Stage: Sun, SunCol, Night, Rain, Snow, Haze
- Dev scene: dev=GroundTest at=x,z n=craters [every=frames] [objs] [again=reopen count] [fps=cap secs=seconds]; quote any argument that contains a comma

### tests
- Build: dotnet build Game.csproj -c Debug = 0 errors, 0 warnings
- All 127 maps of maps.json loaded once each at 640x360, quality 2, one fixed view: 127 of 127 exit 0, no Godot errors. This ran before the mountain change; afterwards m000, m003, m007, m038, m059, m071, m095, m097 and m122 were run again without errors
- Quality 0-3 x Clear/Rain/Snow with dev=GroundTest again=1 (close and reopen a battle): 12 of 12 exit 0, no shader errors. The only leak line is 30 textures at exit; a run without any part of this module prints the same line
- GPU at 2560x1440, quality 2, bench=3, -Solo, parts Sky,Terrain,Water (target < 3.5 ms): Somme from 60 m 3.39, Somme eye level 3.00, Somme wide 3.17, river 3.10, sea 2.36, snow map 2.96, desert 2.28, town 3.12, Alps 2.60, river in rain 3.24, Somme in snowfall 3.50 (exactly at the limit). C# 0.09-0.44 ms, video memory 1066-1143 MB. The first eight values predate the mountain change
- Quality ladder: capped at 30 fps it stepped down to 0.58 resolution, then returned to 1.00 at 14.1 s; at 60 fps the version before the fix rose to detail distance 2.10 by 9.1 s, and that direction was not rerun after the fix
- Side by side with the web version (web left, this right): D:\Claude\wt\sky\shots\s13.png, s6.png (mid distance). Older code, before the ground sharpening: s1.png, s2.png, s3.png, s4.png, s5.png in the same folder
- Weather and dusk: D:\Claude\wt\sky\shots\s8.png; mountains: s12.png; ice, river, marsh and quality tiers: s9.png; crater wall close-up: crc.png; run-time craters and ripples: s11.png; all maps: all1.png and all2.png (older mountains)

### gaps
- OPEN, cause unknown: three game runs hung and were killed by the time limit between about 16:08 and 16:20, all at quality 1 or 3; in the first two the screenshot was already saved, so they hung at or after exit. Not seen again in 72 runs at quality 1 and 3, but those ran a build with extra log lines in Unload. Other agents were using the GPU at the time; a link is only a guess
- OPEN, from the handover: one native crash (c0000005 inside Godot at 14:49), not reproduced in the previous engineer's 10 repeat runs
- The snowfall view sits exactly at 3.50 ms, so there is no headroom there
- Footprints, blood under the dead and vehicle tracks from snapshot data are untested in a real battle, because nobody moves yet. Only direct calls to Stain/Wear/Track and scripted Crater, Boom and Splash events were seen working
- Not measured or viewed with the real plants, houses, soldiers and effects. Ground without the plant part looks smoother than the web version, whose fine grain partly comes from grass and crops
- Other parts using standard materials get only Godot's approximate fog and no cloud shadows; for an exact match they should call g_haze and g_cloud
- m122 (Isandlwana): a flat piece of water lies on top of the embankment where two streams cross. The web version shows the same, so I left it
- Distant hills stand in different directions than in the web version (seen on m095 and m122). Decoration only, not investigated
- Contact shadows would need a project.godot change, which this module does not own

## plant

Module "plant" builds with 0 errors and 0 warnings. Everything is committed on w1/plant (last commit a397b56) and the worktree is clean.

FIXED THIS SESSION. I judged the look with the sky branch's files copied in temporarily; they were removed again and never committed.
1. Crowns were too bright and flat, and trees with impostor shadows had no dark side. Leaf colours now follow the web version. A self-shade term covers mesh and impostor trees, far crowns are slightly darker, and impostor trunks are darker.
2. White glowing pixels with bloom on stump edges came from a zero-length normal in the bark bump code. Fixed and seen gone.
3. The stump of a felled tree was a thin stick. It now has the radius of the trunk mesh and is about half a metre high.
4. Firs, pines and sugi looked broad-leaved at 15-60 m because their needle textures are solid blobs. Gaps are now cut along the twigs at load.
5. Leaf textures are now released when a battle closes.

WHAT IT DOES
- Trees and bushes: 3 mesh levels, then an impostor baked at load from 144 view angles. Dithered cross-fade, wind, shadows, translucent leaves, snow, burnt or blown-off leaves, falling trees that stay, stumps and torn woods.
- Grass and crops: a compute shader sows them in view each frame in 4 distance rings. Row meshes cover maize, kaoliang, potato, bean, vine, maguey and reeds. Colour and height come from the module's own ground bake.
- Trampling, wheel tracks, craters and burning are kept in a half-metre GPU map.
- Rocks: 4 shapes, 3 detail levels, moss, lichen, snow and small chips.

LOOK: compared side by side with 10 web reference pictures (wheat, meadow, bushes, snow firs, dry grass, Somme, Crecy and Spurs from above). I judge it on par.

### files
- D:\Claude\wt\plant\src\View\PlantPart.cs
- D:\Claude\wt\plant\src\View\Plant\Crops.cs
- D:\Claude\wt\plant\src\View\Plant\Flora.cs
- D:\Claude\wt\plant\src\View\Plant\Gpu.cs
- D:\Claude\wt\plant\src\View\Plant\Grass.cs
- D:\Claude\wt\plant\src\View\Plant\Rocks.cs
- D:\Claude\wt\plant\src\View\Plant\Snags.cs
- D:\Claude\wt\plant\src\View\Plant\Soil.cs
- D:\Claude\wt\plant\src\View\Plant\Trees.cs
- D:\Claude\wt\plant\src\View\Plant\Wear.cs
- D:\Claude\wt\plant\src\Dev\PlantTest.cs
- D:\Claude\wt\plant\shaders\crop.gdshaderinc
- D:\Claude\wt\plant\shaders\grass.gdshaderinc
- D:\Claude\wt\plant\shaders\grass_soil.gdshaderinc
- D:\Claude\wt\plant\shaders\grass_sow.gdshaderinc
- D:\Claude\wt\plant\shaders\rock.gdshaderinc
- D:\Claude\wt\plant\shaders\tree.gdshaderinc
- D:\Claude\wt\plant\shaders\tree_bake.gdshaderinc
- D:\Claude\wt\plant\shaders\tree_env.gdshaderinc
- D:\Claude\wt\plant\shaders\tree_mip.gdshaderinc

### api
- PlantPart : IPart - reacts by itself to the events TreeFall (A = trunk number, V = direction), Crater, Boom and Ignite (only when A < 0); other modules need no call during a battle
- PlantPart.Restore(Stage s, IEnumerable<(int trunk, float t, float dx, float dz)> felled, IEnumerable<(float x, float z, float r)> craters) - call after Load when a battle starts from a saved or pre-run state, so trees already down and craters already made are shown. The tuple is meant to match LandState.Felled of the ruin branch
- PlantPart.Stat() : string - development: counts of trees, grass clumps and rocks drawn (reads back from the GPU, so not for every frame)
- PlantPart.ForceLod (set) - development: force one tree detail level 0..3, -1 = automatic
- Dev scene: dev=PlantTest map=.. cam=.. look=.. [above] [q=0..3] [walk=1] [fell=1 near=x,y,z] [fire=1] [spin=m/s] [crop=number] [sp=tree species] [rock=n] [torn=0..1] [lod=n] [stat] [real=1: with the Sky, Terrain and Water parts]
- Dev scene: dev=PlantTest bench=900 tour=file - one scene per line (same arguments plus out=picture, wait=frames, sec=battle seconds). Takes all pictures in one start, prints GPU time and slowest frame, and closes and reopens the battle between scenes

### tests
- dotnet build Game.csproj -c Debug --no-incremental: 0 warnings, 0 errors. The module has no unit tests; the checks are dev-scene runs, with errors filtered from the Godot log and the pictures looked at.
- Final runs without the sky files (tour scenes on 马刺之战, m060, m021 fell / q=0 / q=3, m035 crop=11, m082 sp=fir, m042 rock=3, m095): exit 0, no error lines in the filtered Godot output. The very last build got a two-scene run only (m095, m042 rock=3), also clean.
- GPU cost of plants at 2560x1440, quality 2, frame with minus frame without PlantPart (Sky, Terrain, Water loaded), -Solo: m021 wood edge 3.76-2.18 = 1.58 ms; m021 from above 3.64-2.49 = 1.15 ms; m086 dense woods 4.86-2.53 = 2.33 ms; 洛伊滕 fir forest 4.30-2.72 = 1.58 ms. Target was under 3 ms. Other games were running because the slot limiter was leaking, so treat these as approximate. Measured before the conifer texture change.
- Whole frame at 1600x900 on m021 by quality level: q0 0.81 ms, q1 1.91 ms, q3 5.48 ms GPU with the sky files (shared GPU); in the final run without them q0 0.91 ms, q3 3.25 ms
- Camera at 120 m/s for 8 s, slowest frame: m021 4.5 ms with plants and 6.7 ms without; m086 9.6 ms with plants and 46.8 ms without. The spikes come from machine load, not from plants. An earlier run on the busier machine showed 26-30 ms.
- Reopening battles: 8 maps in one process, video memory 1142-1348 MB with no upward trend (first 1225, last 1142)
- Seen working in pictures: trampled wheat, burnt patch, falling and lying tree with stump, torn woods on m060 and m063, maize, bean rows, palms, acacia, cactus, snow firs, quality levels 0, 1 and 3
- Screenshots: D:\Claude\wt\plant\shots\final_set.png (6 final scenes with the module's own simple light); D:\Claude\wt\plant\shots\cmp.png (web left, new right, 4 views with real sky and ground, taken before the last darkening of far crowns and the conifer change)

### gaps
- Integration, contract bug: the SimHost constructor in sim/Core/Snap.cs clears the events of the pre-run (A.Take empties b.Events, then A.Events.Clear()). Main.Begin then applies an empty list to Stage.Ground. With t=... or a loaded battle, earlier craters and felled trees are therefore missing in every view part. After fixing it, call PlantPart.Restore with LandState.Felled and Craters. Restore compiles but has not been run.
- LandState.Felled exists only in the ruin branch, so nothing in this branch reads it yet.
- Not tested with real moving units, vehicles or guns: trampling was shown only with scripted men. Wheel tracks, gun tracks and corpses flattening grass are written but were not seen.
- Grass and crops stop at the edge of the battlefield (600 m from the centre), so a field that continues outside shows a straight line there.
- For the sky/terrain engineer: with their files, m042 shows a row of small white gaps along that same edge (view: dev=PlantTest real=1 map=m042 rock=0). It looks like cracks between the inner and outer terrain mesh. They do not appear with my test ground.
- The ground under a burnt patch keeps its normal colour; only the plants turn dark. The scorch mark must come from the terrain or effects part on Ignite.
- Under dense crowns in full shade the picture is very dark, for example on m086. The ambient light there was raised only slightly.
- Autumn colour was seen only on m032 (olive-brown trees); of the other two autumn maps, m076 showed bare ground with far dark trees and m098 looked green with light snow. Plants at night and in rain were not looked at. Frame time together with houses, troops and effects was not measured.
- Shared tool: g.ps1's slot counter loses slots when a run is killed, and runs then wait 5 minutes each. I saw 0 free slots with 0 games running for several minutes. I did not change the tool.

## house

STATE: finished and committed on w1/house (head df23b86), clean tree, build 0 warnings / 0 errors.
DEFECTS FOUND AND FIXED in this takeover:
1. Town.Join: vertex offsets went wrong when a cell mixed whole and split parts, which pulled long roof spikes between houses (m046).
2. Wreck.Panel: code sat behind a // comment on the same line, so walls of 6.5 m and higher never fell.
3. Shell houses (m084): the inner wall skin and window reveals belonged to no wall and stayed standing as a brick lattice when a panel fell. They now belong to the nearest wall.
4. Razing a big block: pieces above the body limit snapped to rubble while the roof hung in the air. They now fall freely and the block goes down from the bottom up.
5. Hitches: wreck mesh and rubble heap are now built in background tasks, and showing the wreck and releasing it are one frame apart. Worst frame when m094 house 3 is razed: 53.7 -> 29.0 ms.
6. Windmills: the source mesh has its own fixed sails, so 8 were visible. The fixed set is removed at load. Mediterranean sails were black from the front (winding). Damaged mills no longer get a square house floor.
7. Fort coping left 5.6 m pieces hovering; unused public list Fires removed; 3 stackalloc warnings removed.
HOW IT WORKS: Town joins near/far meshes into 64 m chunks. A damaged house is hidden through a state texture and replaced by a Wreck: pieces cut by Shatter in a task, own rigid-body solver in Wrecks, rubble heap, crumbs, shader-cut holes, rooms behind the wall. Interior shows rooms near the camera; Mills turns the sails; Field does trench timber, sandbags, hedgehogs, pillboxes and wire. The part reads state from Ground; events only give direction and trigger. Debris limit 180/420/800/1300 bodies for quality 0..3.
DEV SCENE: dev=HouseTest gained more= (several maps in one process, prints VRAM), off=1 (empty scene for baseline cost) and a full-map view when the house number does not exist.
CORRECTION: the message of commit ae1abda says "59 to 16 ms". Do not use it: 16 ms is only the longest single house-part frame on the CPU, and I have no measurement behind the 59. The whole-frame numbers are 53.7 -> 29.0 ms.

### files
- D:\Claude\wt\house\src\View\HousePart.cs
- D:\Claude\wt\house\src\View\House\Town.cs
- D:\Claude\wt\house\src\View\House\Wreck.cs
- D:\Claude\wt\house\src\View\House\Wrecks.cs
- D:\Claude\wt\house\src\View\House\Shatter.cs
- D:\Claude\wt\house\src\View\House\Interior.cs
- D:\Claude\wt\house\src\View\House\Field.cs
- D:\Claude\wt\house\src\View\House\Geo.cs
- D:\Claude\wt\house\src\View\House\Skin.cs
- D:\Claude\wt\house\src\View\House\Mills.cs
- D:\Claude\wt\house\shaders\house.gdshaderinc
- D:\Claude\wt\house\shaders\wire.gdshaderinc
- D:\Claude\wt\house\shaders\debris.gdshaderinc
- D:\Claude\wt\house\src\Dev\HouseTest.cs

### api
- HousePart.Prepare(Stage s), Load(Stage s), Frame(Stage s), Unload(Stage s): the normal view-part life cycle
- HousePart.Smokes : Smoke[] {Vector3 P; float Q; bool Camp, On}: chimney mouths (Camp false) and camp fires (Camp true); Q is smoke density 0.7-1.3; emit nothing when On is false
- HousePart.Puffs : List<Puff> {Vector3 P, V; float Life, S0, S1, A; byte K}: dust and smoke puffs born this frame (position m, velocity m/s, life s, size from S0 to S1 m, opacity). K: 0 grey smoke, 3 dust, 4 dark smoke, 7 flame. Cleared at the start of HousePart.Frame, so the fx part must run after it and read in the same frame
- HousePart.Idle : bool: no house is being cut or heaped in the background; wait for it before taking pictures
- HousePart.Kinds : string: count of static part kinds on the map, for debugging
- HousePart.Info : string: triangles, wrecks, flying pieces and ms per frame, for debugging

### tests
- Build (g.ps1 -Dir D:\Claude\wt\house -Build): 0 warnings, 0 errors
- Bench g.ps1 -Solo -Res 2560x1440 dev=HouseTest, quality 2, whole dev scene. m084 house=30 dist=60 el=10: 2.13 ms/frame, GPU 1.77 ms, 913 MB; same view with off=1: 1.87 ms, GPU 1.52 ms. m094 house=3 dist=60 el=12: 2.24 ms, GPU 1.84 ms, 744 MB; off=1: 2.06 ms, GPU 1.67 ms. By difference the house part costs about 0.25 ms (m084) and 0.17 ms (m094) GPU; target was under 2 ms
- Bench noise: an earlier run of the same m084 view gave GPU 2.05 ms, so single readings vary by about 0.3 ms, more than the house part's own share
- Bench m094 with act=1.0:raze:3 (11292 pieces): average 2.45 ms, GPU 2.06 ms, C# 0.36 ms, worst frame 29.0 ms (before the fix 53.7 ms)
- Load in those runs: m084 616 ms + 29 ms upload, m094 311-317 ms + 17-21 ms upload
- The benches ran before the last code commit fcd5c03 (mill sail winding, no floor for mills and similar objects); they were not repeated
- Load/unload of 27 map set-ups in one process, two of them razing the m094 block and unloading at once or 0.9 s later: no error from the module, VRAM 364-568 MB with no steady growth. The one exception came from my wrong arguments to the dev action fort
- Last destruction run: fire m030, city wall m125, fort breach and fort ruin m031, pillbox m059, houses razed m079, whole facade torn off m084 and m094, mills m044 and m058. No error from the module; one exception came from the dev action smash without a side number, reproduced, help text corrected, rerun without error
- Pictures (1600x900), collapse: D:\Claude\wt\house\shots\r2a.png, D:\Claude\wt\house\shots\r3a.png; facade off: D:\Claude\wt\house\shots\v91a.png; shell house: D:\Claude\wt\house\shots\j20a.png
- Pictures, cottage step by step: D:\Claude\wt\house\shots\w0a.png, D:\Claude\wt\house\shots\w1a.png; burnt out: D:\Claude\wt\house\shots\v11a.png; city wall: D:\Claude\wt\house\shots\v20a.png; pillbox: D:\Claude\wt\house\shots\v51a.png
- Pictures, mills: D:\Claude\wt\house\shots\q10a.png, D:\Claude\wt\house\shots\q30a.png; castle breach: D:\Claude\wt\house\shots\k0a.png

### gaps
- Razing the largest block still gives one 29 ms frame. The remaining CPU cost is showing the wreck (about 13 ms) and releasing all pieces (about 16 ms); spreading the release over several frames would be the next step
- Fence gaps, fallen stakes and removed sandbags follow the WallCut event only, because LandState on this branch has no such state. After loading a running battle they would be whole again until the ruin module stores this state
- Not tested together with the ruin and fx modules. Fx must read Smokes and Puffs; until then collapses show no dust and fires show no flames or smoke
- Not seen together with the real terrain and sky parts; all pictures use the dev scene's simple ground
- Tall blocks: with the facade gone (v91a.png) the top storeys appear as one high room. The web source limits rooms to 4 floors, which is probably the cause; not changed
- Not re-run after moving the heap to background tasks: palisade fall (stake) and wire cut. The fence gap action ran without error on m030 but was not in the picture. All three were checked earlier
- Sail motion was judged from still pictures at different times, not from video
- Maps not viewed by me include m089, m091 and m093; m088 was viewed only at one hall. Map styles were otherwise checked by samples, not on every map
- Benches were taken on a shared computer with g.ps1 -Solo; quality levels 0, 1 and 3 were not benched in this takeover

## rig

Defects found and fixed since the takeover (all committed on w1/rig, HEAD 19265ae, tree clean):
1. Any WW1 aircraft in flight threw IndexOutOfRangeException in RigPart.Fly every frame (propeller blade count missing in the data). Blades are now counted from the propeller mesh.
2. Number plates were swallowed by tapered or round hulls (UH-1 etc.; the web version has the same fault). RigMesh.Stick now lays them 6 mm above the skin.
3. Horse-team traces ended in mid-air in front of the limber. They now end at the limber bar; the close-up k2.png still shows a gap of a few cm at the outer two.
4. F-4 engine nacelles were belly white; now camouflaged except on downward faces.
5. Wheels of cars and half-tracks collapsed to splinters in the farthest mesh (LOD4). They now stay round; the thin wheels of Lancia/Austin and the half-track road wheels are still rough.
The previous engineer's uncommitted edits were complete and were committed first (e8a9f5f): bullet marks clipped at plate edges, crews drawn in the same frame as the machine, LOD distances 17/42/125/420 m, pilot seat height.
Added: RigPart.Men(kind), so the troop part can preload crews, riders and horses; dev scene scene=all (every machine in the data, states rotate with skip=), dev args snow= and rain=.
What the module does: draws all vehicles, guns, limbers with horse teams, aircraft, bombs and shells from the snapshot. One MultiMesh instance per machine, bone matrices in a float texture, 5 LODs (2-4 decimated at load), paint per nation, mud/snow/burn, damage states (broken track, blown turret, lost wing/tail/rotor), bullet marks, ropes, propeller discs. It draws no people itself: it fills RigPart.Seats each frame for the troop part.
Performance: about 0.9 ms GPU for the 200-vehicle bench including shadows (target 1.5 ms).
Not proven: a real battle. No code in sim/ creates vehicles, guns or aircraft on this branch yet, so real battles start without errors but show no machines. Everything visual was checked in the dev scenes.
No throw-away files of this module were found in the worktree; shots\ is git-ignored.

### files
- D:\Claude\wt\rig\src\View\RigPart.cs
- D:\Claude\wt\rig\src\View\Rigid.cs
- D:\Claude\wt\rig\src\View\Rig\Air.cs
- D:\Claude\wt\rig\src\View\Rig\Bits.cs
- D:\Claude\wt\rig\src\View\Rig\Guns.cs
- D:\Claude\wt\rig\src\View\Rig\RigBatch.cs
- D:\Claude\wt\rig\src\View\Rig\RigLib.cs
- D:\Claude\wt\rig\src\View\Rig\Vehicles.cs
- D:\Claude\wt\rig\src\Dev\RigShow.cs
- D:\Claude\wt\rig\src\Dev\RigDrive.cs
- D:\Claude\wt\rig\shaders\rig.gdshaderinc
- D:\Claude\wt\rig\shaders\rig_disc.gdshader
- D:\Claude\wt\rig\shaders\rig_mark.gdshader
- D:\Claude\wt\rig\shaders\rig_rope.gdshader

### api
- RigPart.Seats : List<Seat> - people and horses on machines, refilled every frame; the troop part must draw it after RigPart in the same frame
- struct Seat { M34 M; string Kind, Set, Clip; float T, Look, Scale; byte Cut; bool Horse, Dead; int Un; } - Kind with suffix @drv = rider using animation set 'drv' on the normal foot pack; Cut 0 whole, 1 sitting upper body, 2 standing upper body
- static IEnumerable<string> RigPart.Men(Kind k) - people and horse kinds that this unit will put into Seats, for preloading; infantry riding in helicopters are not included (they use their own unit's pack)
- RigPart.Muzzle(un, gun, out p, out d) - muzzle position and direction for effects
- static RigPart.Nat(Kind) - paint key of a unit; static RigPart.Needs(Kind) - model keys to load; static RigPart.TowOf(Kind) -> Tow - horse team or tractor of a gun
- RigPart.Stat() - text with LOD counts, bones, triangles, seats
- RigLib.Get(key) - loaded model; keys v/<veh>/<nat>, g/<gun>, a/<air>, x/<air> (cut model), s/<shell>, h/<door mg>, o/<old gun or limber>, p/<hch|hcq|rng>/<nat>; also RigLib.Has/Info/IsShell/Ready/Free
- Dev scenes dev=RigShow (still models, lod=, kinds=1) and dev=RigDrive (scene=tanks|cold|ww1|guns|teams|air|heli|bench|all, act=, snow=, rain=); arguments are documented in the file headers

### tests
- dotnet build Game.csproj --no-incremental: 0 warnings, 0 errors
- dev=RigShow kinds=1: lists 381 unit kinds with model keys, exit 0. This only prints the keys; loading is covered by scene=all
- dev=RigDrive scene=all with skip=0,1,2,3: 387 machines and shells each, 4.7-5.9 s load, no errors in the g.ps1-filtered log. The skip=3 run, made after the final code change, also reported no seat missing from RigPart.Men; skip=0-2 ran before the LOD4 and Men changes
- dev=RigDrive scene=tanks, cold, ww1, guns, teams, air, heli on the final commit: all exit 0, no errors in the log (8-20 machines, 229-1333 ms load). I looked at the tanks, cold and teams frames of this last run
- Benchmark on the final commit, -Solo, 2560x1440, no crews, one run each: n=200 GPU 2.44 ms, n=1 GPU 1.51 ms, difference 0.93 ms; C# 1.07 vs 0.06 ms (0.77-0.91 in earlier runs); 3.5 M triangles, 109 draw calls, load 664 ms, video memory 663 vs 606 MB. About 120 of the 200 were in view when counted earlier with this kind of camera
- Real battles (map=m095, parts=Rig) for ww, w2, c6, c8, nap: exit 0, no errors, but 0 draw calls because the simulation creates no machines yet
- Unfiltered Godot log, checked before the last two commits: no rig meshes, materials or multimeshes left at exit
- Close visual check across the session: all 75 aircraft, 96 modern guns, 42 old guns and limbers, 40 shells and several dozen vehicle paints
- Screenshots in D:\Claude\wt\rig\shots\ : k1.png (damage states), k2.png (limber and traces), k7.png (UH-1 number, CH-47), k11.png and k12.png (aircraft), m2.png (WW1 aircraft), m3.png (lost tail and wing), m4.png (helicopters), n1.png (aircraft overview), v4.png and v8.png (vehicle paints), q2.png (snow), t_teams.png (horse teams), l4.png (farthest LOD), all1.png (all machines)

### gaps
- Never run in a real battle: on this branch nothing in sim/ creates VehRec, AirRec or GunPiece. After merging the unit brains, run ww, w2, c6, c8 and nap battles and watch the log
- Assumptions the simulation must meet: PSnap.R is bank, positive in a left turn; PSnap.Rotor is rpm fraction 0..1; a limbered gun's GSnap.Dir is the barrel direction (travel direction + 180 degrees) and Odo falls when it moves trail first
- The troop part must draw RigPart.Seats after RigPart and preload RigPart.Men; until then crews, riders and team horses are only visible in RigDrive
- Farthest LOD: M16 quad mount is still ragged, half-track road wheels and thin armoured-car wheels are rough; per the handover the B-17 lacks its fin there (not rechecked). Only used beyond about 420 m
- GPU cost of keeping the wheels in LOD3/4 was only measured with the one bench camera
- Not looked at closely: rain look, relimbering between about 34 and 37 s in RigDrive, helicopters losing a rotor (cut8/cut16; they ran without errors in scene=all)
- Small cosmetic points left: trace ends a few cm short of the limber bar; B-52D fin number slightly overhangs the leading edge; F-4 drop tanks are white as in the source data
- With soldiers drawn by the dev scene, 42 meshes and 21 materials of the shared soldier assets (Assets.Kind) are still alive at process exit; that belongs to the troop part, not to this module
- Loading every machine at once takes about 5-6 s and about 2.1 GB video memory in scene=all; a normal battle's dozen models took 0.2-1.3 s

## troop

The troop module is finished and committed on w1/troop (HEAD 0121b53): soldiers, horses, elephants, chariot animals, held weapons, flags and corpses. It builds with 0 warnings and 0 errors, and the worktree is clean. Contract files are untouched.

Defects found and fixed since the takeover:
- 10,000 corpses cost 11.89 ms GPU and 35.3 M triangles. Corpse piles now count in the triangle budget, use tighter LOD, and cast shadows from the coarsest mesh: 6.04-6.82 ms and 8.3 M triangles.
- Far men looked whitish and showed a visible LOD line. The two farthest tiers now match in colour, and switching distance varies per man.
- Dead elephants floated or sank; they now lie on the ground.
- Muzzle() was wrong for bows; it now returns the bow hand and the arrow direction.
- Flags showed a dashed line at mirrored text, and a stunned bearer was not replaced.
- TroopTest logged 'Parameter "mesh" is null' on exit and hung on an unknown kind. It now exits cleanly, or with code 2.

How it works: TroopPart picks clip and frame per man (Act.cs for older eras, WAct.cs for modern squads) and fills MultiMesh batches in parallel. The GPU does the skinning from an animation texture. There are six mesh tiers and four shadow rings, and a budget scaler shortens LOD distances above 5 M triangles on q=2. Men lying still move into static piles.

Performance at 10,080 men, 2560x1440, q=2: the target (3 ms C#, 7 ms GPU) is met when the game has the graphics card to itself, but the GPU margin is thin (6.80 ms). With other engineers' games running, the same scene read 8.3-9.1 ms.

Checked in pictures: line battles of many eras, chariots, elephants, squads, gun crews, trench, archers' stakes, corpses, rain and snow. All 18 eras load and run through the normal battle start without errors.

### files
- D:\Claude\wt\troop\src\View\TroopPart.cs
- D:\Claude\wt\troop\src\View\Troops.cs
- D:\Claude\wt\troop\src\View\Assets.cs
- D:\Claude\wt\troop\src\View\Troop\Act.cs
- D:\Claude\wt\troop\src\View\Troop\WAct.cs
- D:\Claude\wt\troop\src\View\Troop\Crew.cs
- D:\Claude\wt\troop\src\View\Troop\Gang.cs
- D:\Claude\wt\troop\src\View\Troop\Held.cs
- D:\Claude\wt\troop\src\View\Troop\Flags.cs
- D:\Claude\wt\troop\src\View\Troop\Still.cs
- D:\Claude\wt\troop\shaders\soldier.gdshaderinc
- D:\Claude\wt\troop\shaders\held.gdshaderinc
- D:\Claude\wt\troop\shaders\flag.gdshader
- D:\Claude\wt\troop\shaders\flag.gdshaderinc
- D:\Claude\wt\troop\shaders\flag_pole.gdshader
- D:\Claude\wt\troop\shaders\flag_stake.gdshader
- D:\Claude\wt\troop\shaders\flags.prc
- D:\Claude\wt\troop\src\Dev\TroopScene.cs
- D:\Claude\wt\troop\src\Dev\TroopTest.cs

### api
- TroopPart.Extras : readonly List<Extra> - extra figures for one frame (drivers, crews, draught horses, seated men); fill before TroopPart.Frame, it is cleared after drawing
- TroopPart.Extra(Transform3D m, string kind, string clip, float phase) - fields M, Kind ("name" or "name@set"), Clip, Phase, Look, Scale, Secs (phase given in seconds), Dead, Cut (0/1/2 = body part cut away), Un
- TroopPart.Muzzle(int man) : (Vector3 P, Vector3 D) - muzzle or bow hand and firing direction in world space; for elephants and chariots an estimate
- TroopPart.Spot(int man) : Vector3 - position where the man is drawn
- TroopPart.Doing(int man) : (string Clip, float T) - clip and time currently shown, e.g. for sounds
- TroopPart.Stat : (int Men, int Still, long Tris, float Scale) - men drawn, men lying still, visible triangles, LOD distance scale
- Assets.Kind(string k) - Task that loads the soldier asset of a kind
- Assets.Has(string k) : bool - whether a soldier file exists (201 vehicle/aircraft kinds have none)
- Assets.WantFine / Assets.Sweep(bool all = false) - request the finest close-up mesh / free kinds nobody uses
- Troops(Rid scenario): Add(KindAsset) : KindView, Begin(), Flush(), Free() - low-level drawing, also usable for UI figures; call Free before the scene root leaves the tree
- Batch.Add() : ref Inst, Batch.Reserve(int), Batch.Free() - one MultiMesh batch filled from parallel loops; Inst is 80 bytes
- Dev scene: dev=TroopScene a=kind*units:men,... b=... play=line|march|still|dead|squad|gun|seat|trench seq=sec@cam@look@unit;... out=path t= bench= mark=1
- Dev scene: dev=TroopTest kinds=a,b n= clip= bench= - soldier meshes only

### tests
- dotnet build Game.csproj -c Debug --no-incremental: 0 warnings, 0 errors (final code)
- All benches: RTX 5070 Ti, 2560x1440, q=2, dev=TroopScene a=fr_line*42:120 b=br_line*42:120 gap=60 rows=12 per=7 (10,080 men)
- Final code, exclusive (g.ps1 -Solo), play=still cam=0,70,190: 9,742 men drawn, GPU 6.80 ms, C# 0.90 ms, frame 7.34 ms, slowest 16.8 ms, 8.1 M triangles, 15 draws, 674 MB video memory
- Final code, 4-6 other Godot processes running: play=still cam=0,70,190 GPU 9.11, C# 1.22; play=march same camera GPU 8.30, C# 1.18, slowest frame 38.5 ms; play=march cam=0,120,260 (all 10,080 in view) GPU 6.39, C# 1.15
- Earlier in this session, exclusive, before the corpse change: play=march cam=0,70,190 GPU 6.80, C# 1.01; play=march cam=0,8,75 (3,739 in view) GPU 6.94, C# 0.86
- Corpses, play=dead t=60 cam=0,38,95 (9,996 lying), other games running: GPU 6.04, C# 0.34; repeated in the final pass GPU 6.82, C# 0.36, slowest frame 40.6 ms. Before the fix (exclusive): GPU 11.89, 35.3 M triangles
- Normal game path, map=m095 parts=Troop: all 18 eras in 18 runs, 151 to 13,114 men, 18 of 18 exit 0, 0 errors; asset load 131-478 ms plus 29-86 ms upload
- Animation and kind smoke test, play=line: 250 men in 16 units and 201 men in 14 units, exit 0, no missing clips
- Raw Godot log with --verbose (infantry, cavalry, archers, elephants, play=dead t=60): no leak, RID or ERROR lines
- dev=TroopTest kinds=fr_line,br_line n=2000 bench=3: exit 0, no errors, GPU 8.02 ms at 15.3 M triangles (this test has no LOD budget); unknown kind: message and exit 2
- Handover figures, not re-measured by me: q=1 GPU 4.96 ms; old code baseline GPU 11.19 ms
- Screenshots: D:\Claude\wt\troop\shots\sheet_s1.png and sheet_s2.png (many eras, chariots, elephants, corpses)
- Screenshots: D:\Claude\wt\troop\shots\sheet_t3.png (trench), k2_0.png (archers' stakes), sheet_w4.png (gun crews), sheet_x3.png (seats and muzzles)
- Screenshots: D:\Claude\wt\troop\shots\p2_0.png (10,000 marching), p5_0.png and p5_1.png (10,000 corpses), sheet_r.png (snow, armbands)

### gaps
- GPU margin is thin: 6.80 of 7 ms with the card to itself, including the dev scene's sky, ground and SSAO. With other games running it goes over 7 ms. Marching and corpses were not re-measured exclusively on the final code.
- Single slow frames of up to about 40 ms occur in the benches; the cause was not investigated.
- To do at merge: feed RigPart.Seats into TroopPart.Extras at the start of TroopPart.Frame, before DrawExtras, converting M34 to Transform3D with Secs = true and copying Look, Scale, Cut, Dead and Un. Until then vehicle and gun seats from the rig module stay empty. RigPart must run before TroopPart.
- To do for export: shaders/flags.prc (2.5 MB, 91 flags) needs the export filter *.prc, or move it to data/tex/flags.prc, which takes priority.
- The sun must keep LightAngularDistance 0, otherwise shadows speckle on feet. The light node must be named "Sun", because the shadow splits are read from it.
- The normal game path was run with parts=Troop only, so without light or terrain; the troops were not seen together with the real sky, terrain, houses or effects.
- Unit brains of the other modules were not available, so movements were only judged in scripted scenes. Men at windows and inside houses were not seen. In the trench the men stand on the floor and aim into the wall; the raised firing position depends on the simulation setting Fl.
- Held weapons and pose parity with the old act.js were coded from the source and not compared frame by frame.
- Muzzle() for elephants and chariots is only an estimate.
- Guns, limbers and vehicles are not drawn here (rig module). As in the web version, there are no drummers, and officers appear only as generals.
- Several g.ps1 -Solo runs at once can block each other for 5-15 minutes.
- One of my scripts tried to write a file to the path D:\Claude\Test1-Godot, outside the worktree, because env.ps1 overwrites the variable $p. The path is a folder, Windows refused the write, and nothing was changed there.

## fx

Module fx is finished on branch w1/fx (last commit c96ec08). The worktree is clean, the build has 0 warnings and 0 errors, and nothing was pushed.

Defects found and fixed in this session:
1. The mixer failed its own limit (1 ms per frame at 112 voices) on the busy machine: 1.00-1.32 ms in 6 of 6 Debug runs. Voices are now filtered 8 at a time with SIMD: 0.59-0.82 ms in 5 of 5 Debug runs under similar load. Mix levels per second are identical; the waveform residual is 49.8 dB (muskets) and 86.8 dB (barrage) below the signal.
2. Projectile looks did not match the real ammo table. All 514 rows now resolve to the right mesh. Shot pellets are not drawn. Only machine guns, automatic weapons and real tracer rounds show tracers.
3. Napalm and small autocannon shells used the wrong explosion. Flak bursts were too thin, the flamethrower jet had gaps, and cavalry dust was clumpy. All corrected and looked at.
4. The machine-gun demo scene had only bolt-action riflemen, so it could never show a tracer. It now fields real machine-gun teams.

How it works:
- FxPart: all particles are MultiMesh instances whose motion runs in fx_puff.gdshader. It also draws projectiles with trails, muzzle and explosion lights, tracers, house/vehicle/plane/ground fires, flares, chimney smoke, tread dust, water splashes, leaves, sand, birds and fallback rain/snow.
- AudioPart: 317 clips (454 s, 24.2 MB) are synthesised once and cached under user://. The mixer runs on its own thread with distance delay, low-pass, panning, convolution reverb, compressor and limiter.

Targets:
- FX share of GPU time at 2560x1440: 0.42-0.51 ms in the final run, 0.33-0.65 ms in the run before (target 2.5 ms).
- Audio: at most 0.82 ms per frame on the mixer thread at full load, plus 0.004-0.021 ms on the main thread (target 1 ms).

### files
- D:\Claude\wt\fx\src\View\FxPart.cs
- D:\Claude\wt\fx\src\View\AudioPart.cs
- D:\Claude\wt\fx\src\View\Fx\Ambient.cs
- D:\Claude\wt\fx\src\View\Fx\Fires.cs
- D:\Claude\wt\fx\src\View\Fx\FxEnv.cs
- D:\Claude\wt\fx\src\View\Fx\Lamps.cs
- D:\Claude\wt\fx\src\View\Fx\Missiles.cs
- D:\Claude\wt\fx\src\View\Fx\Puffs.cs
- D:\Claude\wt\fx\src\View\Fx\Recipes.cs
- D:\Claude\wt\fx\src\View\Audio\Bank.cs
- D:\Claude\wt\fx\src\View\Audio\Field.cs
- D:\Claude\wt\fx\src\View\Audio\Guns.cs
- D:\Claude\wt\fx\src\View\Audio\Mixer.cs
- D:\Claude\wt\fx\src\View\Audio\Music.cs
- D:\Claude\wt\fx\src\View\Audio\Synth.cs
- D:\Claude\wt\fx\src\View\Audio\SynthWar.cs
- D:\Claude\wt\fx\shaders\fx_bird.gdshader
- D:\Claude\wt\fx\shaders\fx_chunk.gdshader
- D:\Claude\wt\fx\shaders\fx_env.gdshaderinc
- D:\Claude\wt\fx\shaders\fx_fall.gdshader
- D:\Claude\wt\fx\shaders\fx_glow.gdshader
- D:\Claude\wt\fx\shaders\fx_proj.gdshader
- D:\Claude\wt\fx\shaders\fx_puff.gdshader
- D:\Claude\wt\fx\src\Dev\FxTest.cs
- D:\Claude\wt\fx\src\Dev\SndTest.cs

### api
- FxPart.Puff(p, v, life, s0, s1, kind, a, delay=0, tint=0): one particle; kind is a Puffs.* constant, sizes in metres, life in seconds
- FxPart.Dust(p, size, a, v): a cloud of dust, e.g. for collapsing walls
- FxPart.Burn(int key, p, r, k): keep a fire burning this frame (k 0..1); key = house index, 100000+unit for vehicles, 200000+plane index for planes, 300000 or more for your own; replaces the built-in fire for that key
- FxPart.Flash(p, dir, s, I, delay): muzzle flash with light
- FxPart.Light(key, p, I, r, c): a light held for this frame
- FxPart.Debris(p, v, spread, n, size, mat): flying chunks of a material
- FxPart.Hearth(p, fire, house): register a chimney (or camp fire when fire is true); call during Load
- FxPart.Shake: camera shake for the camera code to read
- FxPart.Ms: main-thread milliseconds of the last frame
- static FxPart.Blood: blood on or off
- AudioPart.Play(k, p, g, refd=18, rate=1, var=.14, t=0, wet=1, f=16000, bus, pri, nd, un=-1, loud=40): play clip k once at world position p
- AudioPart.Loop(long key, k, p, g, rate=1, refd=16, bus, un, loud): looping sound, call every frame while it should sound; keys 1..9e8 are free for other parts
- AudioPart.Ui(k, g, rate, bus): sound without a position, for the interface
- AudioPart.Mix: the Mixer, with statistics Live, Dropped, Clipped, Started, Skips, Ms (per 11.6 ms block), Peak; null when Stage.Shot is set
- AudioPart.Ms: main-thread milliseconds of the last frame
- static AudioPart.Offline: no playback thread, for tests
- Bank.Start / Get / Id / Ready / File / Wav: clip library access by name
- Volume: set the volumes of the AudioServer buses "Sfx" and "Music"; Master is applied by the engine

### tests
- dotnet build Game.csproj -c Debug: 0 warnings, 0 errors.
- Final commit, 'g.ps1 dev=SndTest clips=1 law=1 events=1': all checks pass, exit 0. Delay 250.02 ms (expected 250), levels exact, low-pass +0.30 dB at cutoff for every distance, pan 20.5 dB, reverb T60 2.21 s, 60 full-scale tones peak 0.900 with 0 clipped, 112 voices 0.556 ms per block = 0.80 ms per frame. 22 stand-in ammo types tried.
- Mixer before the fix, Debug, machine 32-90 % busy: 1.20 (failed in the full-list run too), 1.21, 1.09, 1.08, 1.32, 1.00 ms per frame, all failed. After: 0.59, 0.77, 0.78, 0.82, 0.80 ms, all passed. Old code built with -p:Optimize=true: 0.36, 0.47, 0.51 ms.
- Final commit, 'dev=SndTest live=6 scene=muskets noland=1': 645 frames, 101 voices, 0 dropouts, peak 0.90, main thread 0.016 ms per frame, exit 0.
- 'dev=SndTest mix=15' before and after the mixer change: muskets -17.5 dB and barrage -12.6 dB both times, 0 clipped, per-second levels identical.
- With the real physics tables (temporary overlay, before the last mixer and dust edits): 514 ammo types sound without error and all 514 looks resolve to the right mesh, exit 0.
- 'dev=FxMany -Solo -Res 2560x1440', GPU ms with FX / without: scene=all 3.62/3.20 and 4.03/3.52, barrage 1.72/1.28. FX main thread 0.18-0.27 ms, exit 0. This ran just before the mixer commit; the FX code has not changed since.
- Final commit, FxMany jet and night machine guns at 1600x900: exit 0, no log errors, both looked at.
- Screenshots: D:\Claude\wt\fx\shots\final.png (battle and barrage with and without FX, night tracers; its last picture shows the stand-in table's wrong round for k=flame), final2.png (flame jet, night machine guns), u2.png and u3.png (muskets, arrows, javelins, rocket, rain, snow, flak, napalm), u4.png (tanks, other maps). shots/ is git-ignored.

### gaps
- Game.csproj has no Optimize setting, so every Debug build, which g.ps1 uses, runs unoptimised C#. The old mixer code was about 2-3 times faster with -p:Optimize=true. CPU times measured by any module in Debug are therefore pessimistic. The file is shared, so I did not change it; the integrator should decide.
- Sound was checked only by numbers and never listened to. Character and balance need a human ear.
- In dense musket scenes many cues are dropped by the voice limit (live run: 1169 dropped, 830 played). This is the intended quietest-first rule, but the effect was not judged by ear.
- The muskets waveform differs from the old mixer by up to 567 of 32768 in single samples. Likely causes are a slightly different choice of which quiet voice is dropped and filters ringing out at clip ends; I did not trace it.
- My branch has no physics loader, so its dev scenes use a small stand-in ammo table in FxTest (dev only, ignored once PhysDb is filled). It has no 'flame' entry: 'scene=one k=flame' shows the wrong round there, use k=jet. Rerun SndTest events=1 and FxTest looks=1 after merging w1/physdb.
- Dev scenes use stand-in terrain and houses. The look on the real terrain, sky and buildings is unverified, and so are desert sand, falling leaves, snow regions and birds: no close-up was judged.
- The GPU figures come from scripted scenes with up to about 2200 drawn particles, not from a full battle with the real brains. VRAM was not measured.
- Door, Kick, Charge, Horn, Shot and Gun events were not emitted by any module at handover. Their sounds and effects were tested only with scripted events.
- The flamethrower jet depends on Shot/Throw events with flame ammo or on EvT.Fire with a direction. Flame projectiles in flight are not drawn.
- House fires show only once the ruin module applies Ignite to the house state. Chimney positions are estimated unless the house part calls FxPart.Hearth().
- Rain and snow are drawn here only while Stage.Rain and Stage.Snow are 0; otherwise the sky part draws them.
- Not in this module: flags, windmill sails, and impact marks on armour, which need the vehicle meshes.
- One crash at process exit (0xC000001D in the Godot C# finalizer) was seen once earlier and never again in all later runs. Cause unknown.
- 'dev=SndTest live=...' together with shot= gives a NullReference because the mixer is off in screenshot mode. Do not combine them.

## ui

Module ui is finished on branch w1/ui: last commit 5251eb0, working tree clean, build 0 warnings / 0 errors. It has only run against stand-in ground and stand-in unit brains, never with the other modules merged.
DEFECTS FOUND AND FIXED since the takeover:
1. Mouse position was polled from the OS mouse, not taken from the input event. Hover over units/houses and dragging a card to another group failed on and off in the tests. Hover now uses Shell.Mouse, card drags use the event's own position; no polling is left in src/Ui, CameraRig or MarkPart.
2. Opening a side's army in the brawl setup leaked one VBoxContainer each time (ArmyPane without nation buttons). Every test scene now fails if an orphan node is left.
3. After a change of UI scale the HUD was laid out with the old size (strength bar over the speed buttons at 150 %).
4. Brawl page: the victory text ignored the chosen time limit and showed brawl rules for 2 sides, which play as a normal battle.
5. The result screen was drawn over the HUD; chart lines of eliminated factions ran on to the end; the "100%" label was cut off.
6. Waiting aircraft were counted as 0; thin marker lines vanished at distance; the button state for a mixed selection was wrong.
7. Weapon texts were odd with the real physics data (muzzle energy for bows and grenades, bayonet data for tank crews); they are now in plain words.
WHAT IT DOES:
- Shell runs menu, skirmish setup, brawl (2-8 sides), loading, deployment, battle, pause/speed, result with ranking and chart, settings (frame counter top left) and key help.
- CameraRig: zoom 5 m to 620 m, orbit, pan, follow, never below ground.
- Play turns input into selection, orders and formation previews. MarkPart draws all ground markers through one MultiMesh. Flags draws the banners.
- Hud, CardBar and MiniMap: strength bar, messages, tooltips, info panel, up to 27 cards in one or two rows.
- Prefs keeps settings and the last setups under user://. Only system fonts are used.
Cost at 2560x1440 with 8 factions: HUD 0.068 ms, input and camera 0.053 ms C# per frame (target < 0.7 ms).

### files
- D:\Claude\wt\ui\src\Ui\Shell.cs
- D:\Claude\wt\ui\src\Ui\Loader.cs
- D:\Claude\wt\ui\src\Ui\Look.cs
- D:\Claude\wt\ui\src\Ui\Ico.cs
- D:\Claude\wt\ui\src\Ui\Prefs.cs
- D:\Claude\wt\ui\src\Ui\Match.cs
- D:\Claude\wt\ui\src\Ui\Txt.cs
- D:\Claude\wt\ui\src\Ui\Zones.cs
- D:\Claude\wt\ui\src\Ui\Pick.cs
- D:\Claude\wt\ui\src\Ui\Pages.cs
- D:\Claude\wt\ui\src\Ui\Setup.cs
- D:\Claude\wt\ui\src\Ui\Brawl.cs
- D:\Claude\wt\ui\src\Ui\Play.cs
- D:\Claude\wt\ui\src\Ui\Play.Plan.cs
- D:\Claude\wt\ui\src\Ui\Play.Order.cs
- D:\Claude\wt\ui\src\Ui\Play.Input.cs
- D:\Claude\wt\ui\src\Ui\Play.Probe.cs
- D:\Claude\wt\ui\src\Ui\Play.Marks.cs
- D:\Claude\wt\ui\src\Ui\Play.Tips.cs
- D:\Claude\wt\ui\src\Ui\Flags.cs
- D:\Claude\wt\ui\src\Ui\Cards.cs
- D:\Claude\wt\ui\src\Ui\Hud.cs
- D:\Claude\wt\ui\src\View\CameraRig.cs
- D:\Claude\wt\ui\src\View\MarkPart.cs
- D:\Claude\wt\ui\shaders\mark.gdshader
- D:\Claude\wt\ui\src\Dev\UiTest.cs
- D:\Claude\wt\ui\src\Dev\UiDemo.cs
- D:\Claude\wt\ui\sim\Core\Unit.cs
- D:\Claude\wt\ui\sim\Core\Battle.cs

### api
- Shell.Start(Main) - starts the shell with the menu
- Shell.Begin(Match) - loads and starts a battle
- Shell.Leave(bool menu) - leaves the battle, to the menu if true
- Shell.Finish(Report) - shows the result screen
- Shell.Rebuild() - rebuilds the current page, for example after a UI scale change
- Shell.Say(text, sec) - short message on screen
- Shell.Pop(...) / Shell.ClosePop() - open and close a popup window
- Shell.Mouse : Vector2 - last mouse position taken from input events; use this, not GetMousePosition()
- Shell.Only : int - if >= 0, only mouse events of this device id count (for tests)
- Loader.Extra : static Action<Stage> - hook to load further things during the loading screen
- Loader(Main, Match[, Stage old]) with Step / P / What / Ready / Err - stepwise loading, progress, text, done, error
- Play.Slots : static Func<Battle, Unit, Goal, HashSet<int>, List<int>> - picks cover positions for the preview; the squad brain should replace the default
- MarkPart.Paint and the drawing calls Dec, Disc, Arrow, Ring, Box, Dash, Seg, Zone, Pad - ground markers
- CameraRig: Jump, Go, Focus, Track, Unfollow, Wheel, Orbit, Turn, Pan, Step - moves the camera
- CameraRig: Pick, Proj, Ray, Edge, PxPerM - conversion between screen and world
- Prefs fields, Save, ApplyWindow, ApplyScale, ApplyVolume, ApplyView - settings under user://
- Audio buses 'Master', 'Sfx', 'Music' - volumes are set by Prefs.ApplyVolume
- Txt.* - Chinese names, status texts, weapon descriptions (Txt.Real(Kind)) and goal texts
- Match - battle options, colours, names and title handed to Shell.Begin
- Battle.Commanders - filled or cleared by the UI for 副官代管 (SetAuto)

### tests
- dotnet build D:\Claude\wt\ui\Game.csproj -c Debug on 5251eb0: 0 warnings, 0 errors.
- Whole list on 5251eb0, g.ps1 -Dir D:\Claude\wt\ui -Res 1600x900 dev=UiTest scene=menu | setup | brawl | pages | input | old | ww funds=24000 | cw funds=24000 | flow | words noback | brawl8: all 11 scenes exit 0, 99 checks passed, 0 failed, no error lines printed. g.ps1 hides lines containing 'leaked'; the orphan-node check covers nodes only.
- scene=input (new): about 35 checks with injected mouse and keyboard events. The card-drag check failed in one of the earlier full runs; after the fix it passed in 5 of 5 runs (4 single runs and the final list).
- scene=brawl8: 8 factions played to the result in the final list.
- Bench on 5251eb0, g.ps1 -Solo -Res 2560x1440 dev=UiTest scene=bench: 21 banners, 8 selected, HUD 0.068 ms, input and camera 0.053 ms, worst frame 4.07 ms, 1.2 KB/frame allocated including the simulation, 0 GCs, GPU 0.97 ms, VRAM 523 MB, 6.97 ms/frame with vsync.
- Same with obs=1: 23 banners, HUD 0.049 ms, input and camera 0.016 ms, worst frame 3.85 ms, 1.0 KB/frame, 0 GCs, GPU 1.45 ms, VRAM 521 MB.
- scene=bench with bench=3 (engine statistics, vsync off): 1.34 ms/frame (745 fps), C# 0.28 ms, but slowest frame 77.2 ms; see gaps.
- scene=words with the physdb worktree's data copied in temporarily: 1086 kinds, no malformed text, 11 kinds without any weapon text. scene=ww passed with that data too. Without the data, as on this branch, 906 of 1086 kinds have no weapon text.
- Screenshots: D:\Claude\wt\ui\shots\u_brawl8.png, u_8_result.png, u_cw_fight.png, u_in_group.png, u_flow_150.png, u_old_judge.png, u_old_line.png, u_help.png, u_setup.png; 2560x1440: D:\Claude\wt\ui\shots\big\u_ww_fight.png, u_ww_cover.png, u_setup_w2.png (taken before the last edits).

### gaps
- Everything ran on stand-in ground and brains (FakeLand, DemoBrain). Not verified: play with the real terrain, troops, houses, sky and brains, and marker and banner colours under the real sky and tone mapping (mark.gdshader has a 'bright' uniform for this).
- All input tests use injected events; no person has played it with a real mouse and keyboard.
- The 77.2 ms slowest frame with bench=3 was not traced. That window starts early, so it probably includes loading; my own bench, which starts after loading, saw at most 4.07 ms.
- The weapon data in the info panel stays mostly empty until the physdb branch is merged. With that data some texts look wrong at the source: the 2-inch mortar shows 8.5 mm calibre and 7.8 g (pistol values); the physdb module should check it.
- Key H (看屋里, house cutaway) is not in the UI; the house module offered no hook for it.
- Play.Slots uses a simple default for the cover preview; the squad brain should replace it so that preview and behaviour agree.
- The sim exposes no victory-point state. The UI computes presence itself and expects EvT.Capture with Fac = holder (255 = none) and F = seconds to hold.
- The snapshots carry no data on grenades, individual crew members or rooms, so those parts of the web version's info panel are missing.
- The UI builds messages from the events Break, Rally, General, HullDead, AirDead and Capture, and expects Chip events with A = unit and S = text or C = (int)Why.
- Before the first tick the sim queue is not drained, so deployment edits the Battle directly and rebuilds it at the start. Warm-up events are cleared before the first frame.
- The ammunition number for squads comes from q.Ammo, whose final meaning is set by the later brains.
- Possible risk: a quality change during battle builds a new Loader right after pausing while a sim job may still be running. The flow test passes, but no stress test was done.
