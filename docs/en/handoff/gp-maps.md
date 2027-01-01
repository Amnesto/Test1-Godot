# Six new land maps for City-States & Warring States

English version of [docs/handoff/gp-maps.md](../../handoff/gp-maps.md). If the two differ, the Chinese file is the current one.

The numbers of the original six battles are unchanged. The new maps start at `m131` and use the same ancient battlefield, 1.2 km square. The attacker, the defender and the required unit types in the table below apply when you fight with the historical sides. Free army lists still follow the player’s choice. The terrain is designed from the background of each battle. Cottages, roads, positions, river widths and tree positions are all game settings.

| Number | Battle | Sides and play | Historical source |
| --- | --- | --- | --- |
| m131 | Sphacteria, 425 BC | An Athenian landing force attacks the Spartan garrison. The sea lies west of the island, and a stone ridge to the east blocks the view. Four stretches of low wall enclose the old fort on the northern peak. Neither side has cavalry; Athens brings javelinmen and archers. | [Thucydides, *History of the Peloponnesian War*, Book 4](https://classics.mit.edu/Thucydides/pelopwar.4.fourth.html) |
| m132 | Leuctra, 371 BC | There is room to spread out a battle line between two gentle ridges. The Theban alliance has two Sacred Band units and cavalry; the Spartan alliance has two Spartiate hoplite units. Whether to mass troops on the left wing is left to the player. | [Deployment of both armies and course of the battle at Leuctra](https://www.historyofwar.org/articles/battles_leuctra.html) |
| m133 | Guiling, 353 BC | The Qi army intercepts the Wei army on its way back south. War chariots can deploy in the fields to the west. The shallow ditches and mulberry woods by the river are good for covering the flanks. | [*China National Defence News* on the Battle of Guiling](https://www.mod.gov.cn/gfbw/gfjy_index/js_214151/4925037.html) |
| m134 | Maling, 341 BC | The Wei vanguard follows the mountain road and attacks the northern entrance. The Qi ambush force has two crossbow units. Ridges and woods break up the view, and there is a small path on the eastern slope. Neither side has chariots. | [*Records of the Grand Historian*, “Biographies of Sun Tzu and Wu Qi”](https://ctext.org/shiji/sun-zi-wu-qi-lie-zhuan/zhs) |
| m135 | Indus Crossing, 305 BC, hypothetical | The Mauryan army has war elephants and archers. The Macedonian army stands in for the eastern expedition of Seleucus I. The great river to the west cannot be forded, and the side channel has three fords. The battle itself, the crossing and the strengths are assumptions. | [*Encyclopaedia Iranica* on relations between India and the Seleucids](https://www.iranicaonline.org/articles/india-iv-relations/) |
| m136 | Qinan, 224 BC | This takes the moment when Wang Jian leaves camp to pursue Xiang Yan. Qin and Chu fight along the river, with a bridge in the middle and fords on both sides. | [*Records of the Grand Historian*, “Biographies of Bai Qi and Wang Jian”](https://zh.wikisource.org/zh-hans/史記/卷073) |

This work adds only maps, generals, army presets and battle notes. The background of the campaigns, such as besieging Wei to rescue Zhao, or reducing the cooking fires to lure the enemy, is told in the notes. The player commands troops from the start. Historical years follow the chronology used in the game. Where the site of an ancient battlefield is uncertain, no exact coordinates are given.

## Generation and checks

The map packs are already stored with the game. To change only army lists or battle notes, update `fame` in [maps.json](../../../tools/gp/maps.json) and run `newnat data`. To change terrain, bake again in the order below. You need the original map project, read-only on this machine, with `_land.js`, plus Node.js 24 and a compiled Bench. The script calls the map logic in memory and writes a 496×496 RGBA preview straight into `.view`. No browser is needed.

```powershell
$bench = 'bench/bin/Release/net10.0/Bench.dll'
$work = 'shots/inspect/gp/map-work'
node tools/gp/maps.mjs ../Test1-main/game/js ../tools/web-helpers/js/_land.js $work
if ($LASTEXITCODE) { throw '地图生成失败' }
foreach ($id in 131..136) {
    dotnet $bench land $work data 9 $id
    if ($LASTEXITCODE) { throw "地图 $id 打包失败" }
}
dotnet $bench newnat data tools/gp/spec.json data
dotnet $bench gpmapsTest
```

(The two error messages mean “map generation failed” and “packing map $id failed”.)

Each map has a rules pack, `data/land/mNNN.land`, and a picture pack, `data/land/mNNN.view`. The last argument of `land` limits which map number is written. The registry is updated by `newnat data`. If you also need to run `landtest data` on this machine, put the comparison data for the six new maps from the temporary folder `probe` into the local `data/local/probe`. The comparison files are not distributed with the source or the finished game.

The six new maps were tested at 3,600 terrain sample points. Height, terrain code, water surface and fording results all matched. Of 2,400 lines of sight, 9 differ from the web reference; ancient maps follow the project’s existing rule for tolerated line-of-sight differences. After baking again, the hashes of all six maps, pictures and local sample files were the same. `gpmapsTest` checks the registration, attack and defence objectives, ground objects, previews and five army presets of the six maps. Each side and preset uses 12 seeds, 720 runs in all. Each map was also previewed in Godot with free groups on both sides for 84 seconds and checked from screenshots.
