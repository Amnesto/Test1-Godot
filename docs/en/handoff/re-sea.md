# Naval battles of the Roman Empire and the Three Kingdoms

English version of [docs/handoff/re-sea.md](../../handoff/re-sea.md). If the two differ, the Chinese file is the current one.

This round adds three separate fleets, Wei, Shu and Wu, and two sea maps to the Roman Empire era (`re`). The era now has seven fleets, 30 ship types and six sea maps. The whole game has 707 ship types and 127 sea maps, including five general-purpose ones.

| Fleet | Ships and tactics | Soldiers on deck | Identification flag |
|---|---|---|---|
| Wei `rw` | Trebuchet tower ships and Huainan combat junks cover the troop barges, and mengchong scout ahead | Halberd and shield, sabre and shield, heavy crossbow | Indigo with the character 魏 (Wei), naval flag with two tails |
| Shu `rl` | Crossbow tower ships and combat junks hold the front, twin-hull barges carry troops, and skiffs come in groups of three | White Plume sabre and shield, halberd and shield, heavy crossbow | Crimson with the character 蜀 (Shu), naval flag with three tails |
| Wu `rd` | The Wuchang tower ship anchors the line, combat junks and mengchong board, skiffs slip through, and fire ships go in with the wind behind them | Jiefan sabre and shield, halberdiers, archers | Pine green with the character 吳 (Wu), naval flag with four tails |

The rowers all use `rw_chn`. The soldiers on deck are looked up in the land unit types of each nation. Shu uses `rl`; the 19th-century Russian `rs` and its fleet are kept. The Three Kingdoms ship packs come from Han dynasty and Warring States wooden ships in the project, repainted for each nation. They keep the original hulls, compartments, weapons, displacement, numbers of deck soldiers and rowers, speed and cost. Shu skiffs are bought in groups of three. Ship names, organisation, flags, tactical preferences and map terrain are all game settings.

## Sea maps and sources

* `re_3` Red Cliffs is still in 208. Both sides keep `ha`, shown as the Sun–Liu alliance and Cao Cao’s army, with the flags `suE` and `caoE`.
* `re_4` Ruxukou, 223, Wei against Wu. [*Records of the Three Kingdoms*, “Biography of the Ruler of Wu”](https://ctext.org/text.pl?if=gb&node=603932&show=parallel) dates Chang Diao’s dawn crossing by boat to the third month of the second year of Huangwu. The [“Biography of Zhu Huan”](https://ctext.org/text.pl?if=gb&node=604355) records the Wei army raiding and taking the middle island, and the Wu army dividing its troops to seize ships. The map supposes that both sides send warships as reinforcements. Troop barges stand in for the task of ferrying troops. The actual structure of the oiled boats is not reconstructed.
* `re_5` Yiling reach, 222, Shu against Wu. [*Records of the Three Kingdoms*, “Biography of the First Ruler”](https://ctext.org/text.pl?if=gb&node=603400) records Wu Ban and Chen Shi leading the river fleet to camp on both banks at Yiling. This map imagines the Wu army coming upriver to intercept it.

Both new maps set `drill=1`, and the screen marks them “Hypothetical”. Players can swap sides and choose ship types themselves, and the result follows the skirmish rules.

## Generation and self-checks

Run from the project root. Fleets, ship types and sea maps are in `tools/re/sea.json`, and ships are built with the shared `bench/SeaGp.cs`. The script draws the flags with Windows, System.Drawing and the KaiTi font. Naval flags go to `data/sea/tex`, and land flags are written into `shaders/flags.prc` by `seare flags`. This machine’s Git exclude list hides the 13 new ship packs and 3 naval flags, so they must be included separately.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore -o shots/inspect/resea/bin
$bench = 'shots/inspect/resea/bin/Bench.dll'
dotnet $bench seare build
& .\tools\re\sea-flags.ps1 -Bench $bench
dotnet $bench seare
dotnet $bench searr
dotnet $bench seagp
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench seahulltest
dotnet $bench searun side=rw:re,rd:re map=re_4 serial seed=22 min=120 limit=120
dotnet $bench searun side=rl:re,rd:re map=re_5 serial seed=22 min=120 limit=120
```

## Results of this round

* `seare` checks swapping sides, the three fleet presets, national flags, flag positions on ships and weapons, and checks Red Cliffs and the Russian fleet. Each map was run for 1,200 seconds. Ruxukou recorded 2,184 hits and 34 boardings; Yiling reach recorded 2,369 hits and 151 boardings. A four-sided battle of the Han dynasty, Wei, Shu and Wu with hand-picked fleets, 17 ships, ran the full 900 seconds and reached a result.
* Also run with seed 22 and a limit of 120 minutes. At Ruxukou the two sides broke off after 5,652 seconds, a draw. At Yiling reach Wu won after 6,078 seconds. Each map was tested with only one seed, so no win rate can be worked out from this.
* The `searr` and `seagp` regressions passed. `seadatatest` passed 110,189 checks, `seatest` 35,593, `seauitexttest` 152,452, and the regular checks of `seahulltest` 366,430. The 13 new ship packs total 1,036,650 bytes, and their fine level has 152,362 original triangles in all. All 52 overlap checks on the four levels of the new ships passed.
* The land battle flag pack grew from 93 to 96 flags. The original designs and lettering-area parameters were compared item by item and have not changed. The six new flags were spot-checked against the back-flip area of the land and naval shaders, and the lettering is inside the flipped area on all of them. This check is based on the textures; the graphical interface was not started.

## Fixing overlapping faces on the Burke Flight I at long range

The new Three Kingdoms ships changed the sampling order and exposed a problem with `ya_bur` of the 2020s. `ua_bur` of the 2000s has the same problem. Baked again from their own original models with the original baker, the files matched the original packs byte for byte. On both ships, the overlapping areas of different colours at levels 0 to 3 were 0, 0, 125.909 and 48.919 square metres. Level 2 was over the original standard of about 107.9 square metres.

The base plates of the fore and aft vertical launch units had been pushed up by the deck, and hatch covers that had been further away did not move with them. When the far-view coordinates were rounded, cover plates and base plates ended up at the same height. At level 3, the gap between the bridge side windows was also exactly 3 centimetres, and floating-point rounding made the check miss it. `SeaHullBake.Fight.cs` now widens the range of candidates when the quantisation step reaches 3 centimetres, and uses the gap after the base plate has moved to decide whether the hatch cover must also move outwards. The way finished packs are measured is unchanged.

Once the original models have been generated by the steps in the [2000s](naval-m0.md) and [2020s](naval-m2.md) handoffs, only these two packs need baking again.

```powershell
dotnet build bench/Bench.csproj -c Release
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench SeaHullBake shots/inspect/naval00/raw ua_bur q=9
dotnet $bench SeaHullBake shots/inspect/naval20/raw ya_bur q=9
dotnet $bench seahulltest layers ua_bur ya_bur
dotnet $bench seahulltest skin
```

After baking again, the measured value is 0 square metres at all four levels of both ships. The triangle counts at each level are still 43,268, 17,917, 8,523 and 6,371. Comparing vertex by vertex, levels 0 and 1 are completely unchanged. At level 2 only 1,152 hatch-cover vertices moved. At level 3, 20 bridge-window vertices moved as well. Indices, texture coordinates, normals, colours, other parts and hull data are unchanged.

`seahulltest skin` keeps the sample of 125 types from before the Three Kingdoms were added. It also always checks the Burke Flight I of both eras, and checks all 13 Three Kingdoms types and all 14 types added for the Middle Ages. The limit for each level of the two Burkes has been tightened to 0.5 square metres, less than the area of one vertical-launch hatch cover.
