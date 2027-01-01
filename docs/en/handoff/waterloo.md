# Waterloo

English version of [docs/handoff/waterloo.md](../../handoff/waterloo.md). If the two differ, the Chinese file is the current one.

The 14th historical battle of the Napoleonic Wars, 1815, map number `m137`. The battle has France against Britain and Prussia, with units filled in by the [alliance rules](teams.md). The registered battle lists only the keys of the nations that really took part, and still allows hand-made army lists, swapping sides and changing who attacks. By default the French attack from the south, and the British and Prussians deploy separately in the north. The crossroads follows the ordinary attack and defence rules. There are no timed reinforcements, fixed unit cards, fixed positions or scripted victory. The battle with the unit numbers, positions and clock of the day is in [Historical battles](history.md) in the main menu. Both use this map.

## Terrain

The [map generation script](../../../tools/waterloo/map.mjs) reads `world.json` and `height.b64.json` from the original project. The height grid is 515 × 515, with 3-metre cells in the central 1.2 kilometres of the battlefield. `wat.js` of the original project was used only to check place names, farm boundaries and the coordinates of the crossroads. The Brussels road and the Ohain road across the ridge follow the original polylines. The centre of La Haye Sainte farm is at (−22, −6), and the northern crossroads at (17, −250). Walls, farmhouses, hedges, crops, orchards and woods were rebuilt by the object rules of ordinary maps, and the ground under the farm was levelled in places. To keep the fighting positions on both wings inside the playable area, Hougoumont and Papelotte were moved towards the inside of the map, and the layout of their buildings is a game design.

## Regenerating

The finished files come with the repository. To change the map, have Node.js 24, .NET 10, the original project and the local map exporter ready, and work from the repository root. Bake the terrain first, then register the historical battle. The numbers of the old maps keep their original order.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
$work = 'shots/inspect/waterloo/map-work'
node tools/waterloo/map.mjs ../Test1-main/game/js ../tools/web-helpers/js/_land.js $work
if ($LASTEXITCODE) { throw '滑铁卢地形生成失败' }
dotnet $bench land $work data 9 137
if ($LASTEXITCODE) { throw '滑铁卢地图打包失败' }
dotnet $bench newnat data "$work/waterloo.json" data
if ($LASTEXITCODE) { throw '滑铁卢战例登记失败' }
dotnet $bench datatest
```

(The error messages mean “generating the Waterloo terrain failed”, “packing the Waterloo map failed” and “registering the Waterloo battle failed”.)

`newnat` registers `FAME.nap` in `data/db/game.json` together with `data/land/common.json` and `data/land/maps.json`. The newly generated map packs are `data/land/m137.land` and `data/land/m137.view`. For a terrain comparison on this machine, put the temporary `probe/m137.json` in the local folder `data/local/probe` and run `dotnet $bench landtest data`. The comparison data is not distributed with releases.

In this round the map, comparison and registry files had the same hashes after two bakes. Across 138 maps, all 82,800 points match in ground height, standing height, terrain code, water level and fording. Of the new map’s 400 lines of sight, 2 differ from the web terrain generator, within this project’s line-of-sight tolerance for ordinary old-style maps. The [offline exporter](../../../tools/land/bake.mjs) is also used for City-States & Warring States; after baking again, the original terrain files of the six old maps were identical byte for byte.
