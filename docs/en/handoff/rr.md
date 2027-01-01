# The Chu and Han armies in Rise of Rome

English version of [docs/handoff/rr.md](../../handoff/rr.md). If the two differ, the Chinese file is the current one.

Rise of Rome keeps the era key `rr` and covers 300 to 146 BC. Western Chu `rc` and Han `rh` each have seven purchasable units and one mounted general’s unit. Warring States Chu `gc`, Spring and Autumn Chu `cu`, and the Han dynasty `ha` of the Roman Empire era keep their own unit lists. The Roman Empire era keeps its key `re` and its original years.

| Faction | Infantry | Cavalry | Preset |
| --- | --- | --- | --- |
| Western Chu | Sons of Jiangdong, Chu halberdiers, Huaisi spearmen, Chu archers, Western Chu crossbowmen | Chu shock cavalry, Huaibei light horse | 68% infantry, 32% cavalry. The Sons of Jiangdong and the shock cavalry charge while the halberdiers guard the flanks |
| Han | Guanzhong halberd-shield infantry, Pei sword-and-shield men, Guanzhong pi pikemen, Han heavy crossbowmen, Ba-Shu archers | Langzhong cavalry, Guanzhong horse archers | 82% infantry, 18% cavalry. Halberd-shield infantry and pi pikemen hold the line, and heavy crossbows shoot from the sides |

The percentages are spending weights for a balanced army list. The Sons of Jiangdong cost 750, close to comparable sword-and-shield infantry. Weapons, armour, shields and mounts of both nations all refer to existing physics tables. The names of the unit cards, the organisation, the exact weapon combinations and the attack and defence budgets are game design. The measured values of weapons and armour were not changed. Both armies follow the command and morale rules of formed-unit battles.

## Maps and historical battles

- **Pengcheng, 205 BC, m138.** Xiang Yu marches back and makes a sudden attack on Liu Bang’s allied army. Cavalry can deploy on the open ground, and there is a ford in the river bend. Based on [*Records of the Grand Historian*, “Annals of Xiang Yu”](https://zh.wikisource.org/zh-hans/史記/卷007). In the [*Records of the Grand Historian*, “Biographies of Fan, Li, Teng and Guan”](https://zh.wikisource.org/zh-hans/史記/卷095), Guan Ying takes command of the Langzhong cavalry only after the defeat at Pengcheng. The historical line-up in the regression test therefore leaves these cavalry out.
- **Gaixia, 202 BC, m139.** The Han army, with Han Xin commanding in front, attacks the Chu camp held by Xiang Yu. The battle gives the attacker twenty per cent more budget, and both sides are still limited to 16 units per nation. Based on [*Records of the Grand Historian*, “Annals of Gaozu”](https://zh.wikisource.org/zh-hans/史記/卷008) and the [notes to a sketch map of the Chu–Han war](https://lswh.nwnu.edu.cn/_upload/article/files/e1/cf/8a68957a4b0780ad4ffaf79bfcdf/2e8385fb-47c5-4e70-80d5-3a74ad18dedc.pdf#page=40).

These are two ordinary skirmishes. After choosing the historical sides you can set the army lists freely. Deployment is north and south as usual. At Pengcheng, the east–west advance in the historical sources is turned into a north–south one. The terrain is designed as a local battlefield 1.2 km square. The positions of cottages, woods, road network, river bend, camps and fords are all settings. Both sides decide their own tactics and the outcome. There is no forced break-out or rout.

## Making the maps and retesting

Run from the repository root. Normally the generated map packs are read directly. If you adjust the terrain, run `rrmaps` first, then update the registry and the historical battles with `newnat data`. If you only change army lists or text, you can skip the map-making.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench rrmaps tools/rr/maps.json
dotnet $bench newnat data tools/rr/spec.json data
& ./tools/gp/models.ps1 -GodotPath $GODOT -Only rr
dotnet $bench rrmapsTest
dotnet $bench datatest
dotnet $bench physdbtest
dotnet $bench pairtest era=rr 'nat=rc,rh' seed=23 n=1 par=5
dotnet $bench pairtest era=rr nat=rc hist=1 seed=23 n=2 par=4
```

- The infantry, cavalry and generals of both armies use the skeletons, movements and weapons of this project’s Spring and Autumn, Warring States and Han models. Western Chu uses vermilion lacquer with gold edging and feather patterns. Han uses black with vermilion edging and lozenge patterns. Colours and patterns are designed for recognising the faction. To generate the six-level models with `-Only rr`, `$GODOT` must point to the Godot 4.8 console version.
- The [map program](../../../bench/RrMaps.cs) reads cottages, camps and distant trees from Guiling and Qinan. Houses, collision boxes, foundations and near and far models are moved together. Rivers, slopes and vegetation are generated from the [new map definitions](../../../tools/rr/maps.json). The preview for map selection uses the map’s own tree positions and lit terrain. The map packs need no web project.
- The [dedicated test](../../../bench/RrMapsTest.cs) checks that both maps are registered, and checks camps, passability, houses and two levels of models, formations, separate unit numbers, generals, and a three-sided battle across periods. Through both ways of entering army lists, five presets gave 480 army lists in all, and every check passed. The whole-library reference check and 106,374 physics-table checks passed.
- On this machine, `landtest data` reads `data/local/probe` for the old maps. All 82,800 points of the 138 old maps match. Of 55,200 lines of sight, 201 differ, all within the tolerance already allowed for ancient maps. The two new maps have no web reference, so their objects and river-bed geometry were checked separately.
- With fixed seed 23, all 22 battles involving the two new armies, swapping sides within the same era, reached a result. Western Chu won 3/12 and Han won 6/12. With seeds 23 and 24 on the two historical line-ups, Han won all four battles. The sample is small, so these results only show that the battles start and reach a result.
