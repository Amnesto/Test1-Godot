# Four medieval fleets and six land flags

English version of [docs/handoff/medieval-sea.md](../../handoff/medieval-sea.md). If the two differ, the Chinese file is the current one.

This round adds four fleets, for Byzantium, Jurchen Jin, Kamakura Japan and Venice, with 14 ship types in all. The Göktürks `et` and the Timurid Empire `lt` take part in land battles only. Naval battles follow the existing practice for nations without a navy. They are greyed out in the nation list, clicking one explains that only its land army is included, no fleet is picked for it automatically, and there are no placeholder ships or naval ensigns.

| Era | Fleets, ship types and charts after the addition | New ships and boarding troops |
|---|---|---|
| Early Middle Ages `em` | 7 fleets, 25 types, 5 charts | Heavy dromon, light galley, horse transport and patrol boat of Byzantium `eb`. Spearmen, axemen, archers |
| Crusades & Mongols `hm` | 6 fleets, 22 types, 4 charts | Escort ship, troop barge and picket boat of Jurchen Jin `hj`. Sabres, spears, crossbows. Assault boat, archer boat and Hakata Bay small boat of Kamakura Japan `hk`. Naginata, spears, bows |
| Hundred Years’ War `lm` | 5 fleets, 20 types, 5 charts | War galley, light galley, fast galley and armed great ship of Venice `lv`. Polearm men, armoured men, crossbowmen |

The whole game now has 721 ship types, 124 fleets counted by era, and 128 charts (including five general-purpose charts). The new ships are repainted from wooden ships already in the project and keep the source ship’s hull, compartments, weapons, speed, displacement, crew and cost. Rowers use `rw_med` and `rw_chn`, and boarding troops come from the nation’s own land army. `tools/medieval/sea.json` lists the source ships, ship paint, rosters, number of ships per group and crew parameters. The exact organisation, ship names and performance are game values and should not be used to work out the size of historical fleets.

## Charts and sources

* `em_1` Battle of the Masts (655), Arabs against Byzantium. The empty slot on the western side of the original chart is now filled by Byzantium. [Medieval Maritime Warfare](https://api.pageplace.de/preview/DT0400.9781473856431_A24495573/preview-9781473856431_A24495573.pdf#page=31) describes Constans II meeting the enemy off the coast of Lycia and the two sides fighting at close quarters. Both presets use light galleys and fast boats, and leave out the two large ship types that carry fire pots as well as the Byzantine horse transport. In free fleet building the dromon shows its fire attack by throwing fire pots; a siphon is not simulated. For both fire techniques see [Hoffmeyer’s study of Byzantine arms](https://gladius.revistas.csic.es/index.php/gladius/article/download/171/172#page=19).
* `hm_0` Caishi (1161), Song against Jin. The northern bank of the original chart is now filled by the Jin army. [Sanchao Beimeng Huibian, vol. 238](https://zh.wikisource.org/zh-hans/%E4%B8%89%E6%9C%9D%E5%8C%97%E7%9B%9F%E6%9C%83%E7%B7%A8/%E5%8D%B7238) collects several accounts that differ on how many boats went out on the river. The description therefore says only that boats set out from Yanglin ferry and the Song sea-eel ships met them. The game’s wide barge stands for the Jin ferry boats, and the Song preset brings no large sea-going ships or fire ships.
* Kamakura Japan is for free fleet building. Following the [boarding fight painted in the second scroll of the Moko Shurai Ekotoba (the picture scroll of the Mongol invasions)](https://www.mlit.go.jp/tagengo-db/R5-00740.html), it uses small oared boats of 13 to 16 m, divided into assault, covering and inshore roles. The atakebune, matchlocks and large hand cannon of the Sengoku period are not used. The existing Baekgang of 663 does not change to the Kamakura shogunate.
* New chart `lm_4` Gallipoli (1416), Venice against the Ottoman Empire. According to [Gullino in the Storia di Venezia, chapter on the naval frontiers](https://www.treccani.it/enciclopedia/le-frontiere-navali_%28Storia-di-Venezia%29/), Loredan took his ships into the strait, fought outside the harbour and captured many galleys. Ship classification also follows the [history of the Venetian Arsenal and naval shipyards](https://www.treccani.it/enciclopedia/l-arsenale-di-venezia-e-i-cantieri-navali-della-marina_%28Il-Contributo-italiano-alla-storia-del-Pensiero%3A-Tecnica%29/). On the chart two shores enclose the channel, with Venice in the south-west and the Ottomans in the north-east. The Venetian preset brings galleys only, and the Ottomans use the galley fleet this era already has. Terrain, wind and waves, time of day and armament are all game approximations. The 1453 Constantinople chart is unchanged.

The three historical charts above limit automatic fleet selection; a player who picks by hand can still use the nation’s full ship list. Skirmish victory conditions apply, and no rules for landings or convoy escort were added.

## Flags

The flag designs are game designs meant for easy recognition. The Byzantine cross on steps on a purple ground follows a [gold coin of Constans II](https://www.metmuseum.org/art/collection/search/462768). The Göktürk wolf’s head on blue takes its idea from the [golden wolf’s head on standards quoted in the Taiping Yulan](https://ctext.org/text.pl?if=gb&node=407477). Jin has a golden-ochre ground with the dark character “金” (Jin, “gold”). Kamakura Japan has three triangular scales on indigo, after the [ship banner of Hojo Tokimune held by Kyoto University](https://kunishitei.bunka.go.jp/heritage/detail/201/10153). The Timurid Empire has three rings on blue, after the [tamga of Timur](https://www.iias.asia/the-newsletter/article/commemorating-tamerlane-ideological-iconographical-approaches-timurid-museum). Venice has a red naval ensign with six tails and the [lion of St Mark facing front with spread wings](https://live.comune.venezia.it/it/2025/04/il-leone-di-san-marco).

## Building and regression

Run from the project root. The graphics script needs Windows, System.Drawing and the KaiTi typeface. Ship packages are in `data/sea/ship` and naval ensigns in `data/sea/tex`; new files in both places are hidden by this machine’s Git exclude list. Land flags are written to `shaders/flags.prc`; no higher-priority `data/tex/flags.prc` was found on this machine.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore -o shots/inspect/medsea/bin
$bench = 'shots/inspect/medsea/bin/Bench.dll'
dotnet $bench seamed build
& .\tools\medieval\sea-flags.ps1 -Bench $bench
dotnet $bench seamed
dotnet $bench seare
dotnet $bench searr
dotnet $bench seagp
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench seahulltest
```

`seamed` checks the land and naval flags, the flag position of every ship type, the no-navy message, side swapping, the three fleet presets and the barred ships. With seed 31 and a 20-minute limit, all four battles came to contact and reached a result. The table gives the totals of both sides for hull hits and boardings begun. A single seed does not represent win rates.

| Naval battle | Hull hits | Boardings begun |
|---|---:|---:|
| Battle of the Masts | 1,020 | 175 |
| Caishi | 1,318 | 186 |
| Gallipoli | 704 | 220 |
| Kamakura Japan against the Yuan dynasty, free naval battle | 1,207 | 102 |

All 14 new ship types were also put into one mixed battle with four sides and 20 ships, which was settled at 900 seconds. The dedicated regressions for Ancient Greece and the Warring States, Chu–Han and the Three Kingdoms passed. 112,760 checks in `seadatatest`, 35,777 in `seatest` and 155,483 in `seauitexttest` passed. For hulls, 369,946 checks in `seahulltest` and 56 checks for overlapping faces at the four detail levels of the new ships were run separately, and all passed. The new ship packages total 1,305,860 bytes, and the finest level has 151,048 raw triangles.

Land flags went from 96 to 102. The original images and back-face flipping parameters were compared one by one and none had changed. The textures and back-face flipping ranges of the six land flags and four naval ensigns were checked, and the main design is inside the range in every case. This work did not start the graphical interface.
