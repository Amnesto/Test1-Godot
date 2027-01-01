# Modern land warfare and retests

English version of [docs/handoff/modern20.md](../../handoff/modern20.md). If the two differ, the Chinese file is the current one.

In a skirmish, choose land warfare and switch to “Early 21st century · 2000s” or “2020s”. Click a scene, then choose “Use hypothetical sides” to restore the nations at war and the battlefield settings. Formations already on a team are kept, and unit types are always shown by their own nation and era. Each era is organised around representative equipment. All the battles are hypothetical, and the place names refer to the borrowed terrain. The year limits in the old scripts are used only to reproduce comparison tests.

| Era | United States | Britain | Russia | China | Ukraine | Iran | Total for sale | Hypothetical battles |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| 2001–2010 | 25 | 18 | 22 | 22 | — | — | 87 | 6 |
| 2020–2026 | 28 | 17 | 23 | 23 | 23 | 21 | 135 | 8 |

Different mission loads of the same aircraft type count as one card each. There are also ten command teams, attached automatically. Land warfare has 20 eras in all, and naval warfare already has [20 eras](naval-m2.md). A free-for-all across eras takes up to eight sides, and the default is one against one. Equipment differs in capability. No damage or win-rate factor is set by nation.

## FPV drone teams

In the 2020s each of the six nations has one more unit card, a three-man team, all at the same price of 480. Each team flies one drone at a time. Once it has halted, it can automatically attack ground units spotted by its own side. While holding fire, it can still be given one enemy unit with a right-click. The operator cannot fire a rifle at the same time, but the other two men can still defend themselves. Moving while a drone is being flown, heavy suppression or the loss of the operator causes loss of control. After the last drone is gone, the team can still fight with rifles.

| Game setting | United States | Ukraine | Britain | China | Russia | Iran |
|---|---:|---:|---:|---:|---:|---:|
| Drones carried | 8 | 7 | 6 | 5 | 4 | 3 |
| Seconds to change drones | 5 | 6 | 7 | 8 | 9 | 10 |

Next to trees or sandbags, the team first looks for launch space behind the cover. If needed it launches from the side or uses another member of the team. When garrisoning a house, it uses an available window in the same room on the same floor. If there is no safe space nearby, it reports that it is blocked and tries again, without using up stock. At launch a drone climbs first to avoid nearby tree trunks and eaves. If it loses control straight after leaving the hand and crashes beside the team, only the drone is lost.

When a rifle squad is the target, the drone follows one actual soldier of that squad. After that man falls, it changes to another only if the squad is still spotted. If observation is lost, it keeps the last aim point. Error, obstacles and enemy movement can still make the drone miss. Use `fpvtest` to check tracking, change of man, actual impact point, launch from windows and loss of control. Use `fpvcovertest` to check launch and crew survival behind tree trunks and sandbags on the North German Plain.

The values above reflect the order of sustained combat ability set for this game. The individual drone and its damage are the same for every nation. The model has four separate rotors and motor sound, and a small triangle marks it at a distance. The picture, collision and drones left read snapshots of the same battle. The time to change drones starts when the previous drone is gone, and is affected by pause and game speed.

## Trying the new content

- “Stand-off in the hills” (2010) lets you try the US Rangers, Marines, M1126 Stryker and two kinds of heavy bomber. The Rangers now have combat helmets, camouflage, vests and suppressed M4A1s. The US M113 unit key `ua_113` in old saves now means the Stryker. Old vehicles in other eras are kept.
- “Holding the wood edge” (2024) uses Ukraine and Russia. Ukraine can choose the T-64BV, BTR-4E, Bradley, MiG-29, F-16AM and others. “Sand corridor” uses Iran and Britain. Iran can choose G3A6 infantry, M60A1, T-72S, AH-1J, F-4E, F-14A and others.
- “Clash on the plain” (2026) lets you buy both loads of the B-2A at once. Each aircraft carries two GBU-57s, which are available only in the 2020s. The game works out impact on the ground and on buildings. There is no simulation yet of penetration through strata or of underground explosions.
- Select a flight with guided bombs, then press **B** or click “Area strike”. Click once to give a coordinate. Hold the left button, drag out a circle and release to assign several targets. A direct order to attack one unit still concentrates on it. When an area is circled, the flight shares one assignment record and first attacks ground enemies that are inside the circle, have been spotted and have no bomb assigned yet. If no target is visible, the bombs are spread over the area. After release a bomb flies to its original coordinate, so a moving target may escape. In areas with friendly troops, do not assume that every impact will be inside the circle.

| Guided load | 2001–2010 | 2020s |
|---|---|---|
| B-52H · GBU-31 | 12 bombs | 20 bombs |
| B-2A · GBU-31 | 16 bombs | 16 bombs |
| B-2A · GBU-57 | none | 2 bombs |

## Maps and deployment

If any side comes from these two eras, the battle area grows from 1200 m square to 1920 m square, which is 2.56 times the original area. All other games keep their size. The ground surface, villages, bridges and field works in the centre are kept. The outer part uses the existing height data and continues the roads, water and vegetation, so repeated fields and tree belts may be noticeable. No separate set of villages and towns was made for each map. The daytime visibility limit outside fog rises from 900 m to 1600 m. Terrain, weather, line of sight and the abilities of each unit still apply.

`LandData.Load(file, wide)`, `Skirmish.Field.Of(file, wide)` and the grid of each game distinguish the two sizes. Deployment areas are assigned by passable ground, and coasts and islands can use the original beachhead further inland. With three or more teams, the depth is adjusted to the land in each sector. The camera, deployment preview, minimap, pathfinding, collision, craters, vision, and the entry and return of aircraft all use the size of the battle area in question.

## Infantry stance and movement

Modern infantry crouch with 2, go prone with 3 and stand with 4. Press 1, or press the stance again when the whole selection already has it, to return to automatic cover. With a mixed selection, the first press brings the whole group to the same stance. During deployment the chosen stance is shown, and it is carried out once the battle starts. For a squad, stance order 0 is automatic, and 1, 2 and 3 are stand, crouch and prone. The buttons and the highlight share `StanceMode`, and repeating an order does not cancel it.

Eleven of the original gaits with a weapon in hand had sudden jumps in the direction of the bent elbow or the facing of the sleeve. On loading, `ArmMotion` takes the elbow direction and arm-bone facing over the whole stride as a reference, fixes the shoulder and wrist, and recalculates the position of the elbow. With empty hands, or the free side when holding a pistol, the movement starts from the shoulder and the forearm changes direction slightly later. When starting, stopping or changing speed, frames are also interpolated for the previous clip. Negative Cut values of an instance store the next frame and the interpolation ratio of the previous clip, and the soldier shader, the weapon shader and the muzzle calculation share them. The original motion pack, pace, firing and ballistic parameters are unchanged.

- `squadtest stance` checks, man by man, the three stances of First World War British, Second World War US and 2020s US troops, both stationary and moving. All 18 groups pass.
- `dev=UiTest scene=stance real noback out=目录` (目录 = output directory) checks deployment, battle start, mixed selection, buttons, number keys and the return to automatic in the standalone build.
- `dev=GaitTest` reads back the actual bone texture and, including the joins at the start and end of each gait, checks 15 clips with a weapon in hand and 13 groups of free arms. For modern troops running with a rifle, the largest movement of the right elbow between neighbouring frames fell from 14.8 cm to 2.9 cm, and the largest rotation of the right arm between neighbouring frames fell from 48.9° to 3.9°. The hand holding the weapon and the weapon matrix are unchanged.
- `dev=TipTest "kinds=xu_rif+xu_par|xd_gre+xd_fjg" d=90 t=6 secs=12` retests the positions of muzzle and flash. All 2,715 flash samples were within 2 cm of the muzzle on screen.

## Flickering dots at a distance and aircraft return status

- At a distance, the sandbags of the southern trench on the North German Plain cover only part of a pixel. With multisampling, when the centre of the pixel falls outside a very small triangle, the vertex colour and the occlusion value go beyond their original range. Squaring, when linear colour is restored, makes the bad values larger still. The colour and occlusion of field works and houses are now limited to the range of the vertex format, and each sandbag restores its light and shade from one uniform cloth base colour combined with occlusion. The existing bloom, lighting and detail distances are kept.
- The retest used 1440×900, `map=m093 side=ya:m2,yr:m2 q=3 qfar=4 pause`, a field of view of 40° and a viewpoint of (-11.6, 3.6, 193.4). The x coordinates of camera and viewpoint both increased by 0.24 m each time. The height and north–south coordinates of the camera were, in turn, (788, 223), (780, 305), (610, 408) and (490, 493), with 12 frames per angle at an interval of 2 frames.
- Measurements were taken on 48 JPEGs, in the trench area at x 565–859 and y 437–479 from the top left corner. With (R + 2G + B) / 4 from 8-bit channels, a pixel counted as a white dot when its brightness was at least 218, its blue channel was at least 190, and it was at least 36 brighter than the mean of the points 8 pixels away in eight directions. The full scene fell from a total of 170 to 0. With only the terrain and the layer of houses and field works, the count fell from 182 to 0. This result applies to that camera position and those rendering settings.
- Aircraft cards use the actual battle snapshot to distinguish returning, rearming and on call. The countdown is rounded up in simulation time and stops during pause. A fixed-wing flight can be called again only when the whole flight has rearmed. Helicopters show the time left for the first aircraft returning by itself. If the card is too narrow, the timer is shown in the place of the aircraft count. `airtest rearm` checks the states from leaving the field to being available again. `dev=UiTest real=1 noback=1 scene=recent rearm=1` tests an area strike, return, pause and pressing T to select an available flight in the real interface.

## Tests and maintenance

- `usinfantrytest` checks the men, actual equipment, models, man-by-man firing and anti-tank stock of the five US infantry squads and two two-man teams. `fpvtest` checks launch, explosion on impact, interrupted operation and empty stock for the six nations. `dev=UiTest scene=fpv real noback fly out=目录` retests choosing units, deployment, right-click attack and changing drones during pause.
- `dev=ModernShow k=ya_155 d=1100 out=炮.png` (炮 = gun) checks the barrel position during firing from the side. `dev=ModernShow k=ya_fpv out=飞行.png` (飞行 = flight) checks the quadcopter in flight.

- `moderntest maps` checks mixed armies, surface sampling in the centre, borders and cache on 127 maps, and checks pathfinding in the extended area and the separation of craters at El Alamein. `setuptest` contains 254 random one-against-one deployments and 889 with several sides. It checks positions, reachability, overlap and consistency when repeated.
- `moderntest [m2] full [swap]` runs the two eras in the original positions and with sides swapped. All 28 games with seed 142 ran to a result. This covers normal wins and losses and decisions on time. One seed cannot give an estimate of each nation's win rate.
- `airtest precision` places four visible enemy targets in areas with radii of 78 m and 180 m. For the B-52H of the two eras, 3 and 5 bombs fell near each target respectively, and for the GBU-31 version of the B-2A it was 4 in both. `airtest wide` checks bombing in the extended area, landing, patrol, attack helicopters and flying-wing collision.
- `dev=RigShow checkair=1` goes through the real model assembly path to check 157 aircraft cards, the meshes of 133 aircraft types at five levels of detail, and 98 sets of damaged models. When a variant uses the original airframe, the rotors, doors and landing gear inside the pack must all be looked up by `AirDef.Model`. Checking only file names misses problems where part names do not match, as with the UH-60M, CH-47F, AH-64E and Chinook HC.6.
- The interface check uses `dev=UiTest real=1 noback=1 scene=recent`, or `scene=modern` for the older era. It covers switching sides, the full army list, buying equipment that was limited before, buying after clearing, entering deployment, starting the battle and dragging a circle in the extended area. In the 2020s it buys and deploys the US UH-60M, CH-47F and AH-64E together.
- The baseline for generating the tables is `data/db/game.json`, `data/proc/arm.json` and `phys/*.json` from commit `7f23f83`, with the directory structure unchanged. In the project root, run `./tools/modern/build.ps1 -Base <基准目录>` (基准目录 = baseline directory) with PowerShell 7.5 or later, then run `physdbtest fit`, `physdbtest` and `datatest` in Bench. Nothing needs to be generated to run the game normally.

For the sources of models and data see [Infantry and artillery](modern-infantry.md), [Vehicles of the 2000s](m0-vehicles.md), [Vehicles of the 2020s](m2-vehicles.md), [Aircraft of the 2000s](m0-air.md) and [Aircraft of the 2020s](m2-air.md). Protection, sights and fire control with too few sources are handled with the game's zones and estimates. Some equipment of the same family shares a base model, and slings and fingers sometimes clip through other parts.
