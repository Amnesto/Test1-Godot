# Six medieval land armies and five battlefields

English version of [docs/handoff/medieval.md](../../handoff/medieval.md). If the two differ, the Chinese file is the current one.

Each of the three eras gains two armies, for a total of 34 purchasable unit cards, plus 6 general unit types. Army lists can be built freely, and the six nations can also fight across eras in mixed battles. Each nation has two generals for the system to choose from; against a set opponent or in a historical battle, the matching name is preferred. Unit type ids, weapons, equipment, unit designations, costs and tips are in [Early Middle Ages](../../../tools/em/spec.json), [Crusades & Mongols](../../../tools/hm/spec.json) and [Hundred Years’ War](../../../tools/lm/spec.json).

| Era | Land army | Example generals | Regular unit cards | Balanced preset, infantry / cavalry budget | Use on the battlefield |
|---|---|---|---:|---:|---|
| em | eb Byzantium | Basil II, Belisarius | 6 | 59% / 41% | Spearmen hold the front, horse archers feign retreat, armoured cavalry counter-attacks |
| em | et Göktürks | Illig Qaghan, Muqan Qaghan | 5 | 21% / 79% | Horse archers harass on several routes, the Böri guard and armoured lancers engage |
| hm | hj Jurchen Jin | Wanyan Zongbi, Wanyan Aguda | 6 | 47% / 53% | Foot bows work with crossbows, Jurchen horse archers stretch the enemy line, Iron Pagoda cavalry strikes |
| hm | hk Kamakura Japan | Shoni Kagesuke, Kikuchi Takefusa | 5 | 65% / 35% | Samurai horse archers and foot archers draw the yumi, covered by spearmen and naginata warriors |
| lm | lt Timurid Empire | Timur, Shah Rukh | 6 | 23% / 77% | Transoxanian light horse draws the enemy on, guard horse archers follow up, heavy cavalry charges |
| lm | lv Venice | Carmagnola, Gattamelata | 6 | 67% / 33% | Windlass crossbowmen shoot in groups, supported by condottieri heavy cavalry and dismounted men-at-arms |

The percentages are used by the Balanced preset to divide the funds. Each unit card is bought as a whole unit, so leftover funds and the limit on the number of units affect the actual composition. The other presets use the same recipes as the rest of the game. The Göktürks and the Timurid Empire are registered for land battles only. The older Japanese Sengoku daimyo, and the mounted archers in the older Arab army, are all kept.

## Sources and choices

- **Raid on the Yin Mountains, 630, m142.** [Zizhi Tongjian, vol. 193](https://zh.wikisource.org/zh-hans/資治通鑑/卷193) records that Li Jing led picked cavalry out to attack, with Su Dingfang as the vanguard. The game starts when the two armies meet. The Tang army goes north to take Illig’s headquarters camp, and the attacker has 10% more funds. The valley, shallow stream and felt tents are placed to suit the line of attack and drawn at reduced scale. [The Book of Zhou, vol. 50](https://zh.wikisource.org/zh-hans/周書/卷50) records that the Turkic bodyguards were called fuli (Böri). Forming them as armoured horse archers is a game decision.
- **Yarmouk, 636, m143.** Theodore and Khalid, as listed in the [battle entry of the Turkish Encyclopaedia of Islam](https://islamansiklopedisi.org.tr/yermuk-savasi), stand for the command level of the two sides. There is a deep river valley on the western side of the plain, and the battlefield shows only the field engagement between the two sides. [The Varangian Guard was formed around 988](https://www.worldhistory.org/Varangian_Guard/) and counts as a late unit type of the 500–1066 period, so it is removed from the historical regression army lists for 636. The Byzantine cataphracts and lancers are approximated with the existing lamellar armour, mail and cavalry spears.
- **Yancheng, 1140, m144.** [The History of Song, vol. 29](https://zh.wikisource.org/zh-hans/宋史/卷029) records that Yue Fei and Wuzhu (Wanyan Zongbi) fought at Yancheng. [Yue Fei’s memorial](https://zh.wikisource.org/wiki/Page:文淵閣四庫全書_0446冊.djvu/448) mentions the clash north of the county town and the Beiwei and Youyi cavalry, so a wide centre is left open among the villages and fields. [The History of Song, vol. 366](https://zh.wikisource.org/zh-hans/宋史/卷366) mentions the "iron pagoda" (tiefutu) in the Battle of Shunchang. Here the Iron Pagoda cavalry stands for the heavily armoured elite horse of the Jin army of the same period. Horses linked by chains are not simulated, and no claim is made about the exact designations of the units at Yancheng.
- **Hakata Bay, 1274, m145.** [Fukuoka City cultural heritage material](https://bunkazai.city.fukuoka.lg.jp/tour-courses/detail/119) lists the fighting around Sohara and names Shoni Kagesuke, Kikuchi Takefusa and others. [The History of Yuan, vol. 208](https://zh.wikisource.org/zh-hans/元史/卷208) records Xindu and Hong Chaqiu as commanders of the expedition to Japan. The part chosen is after the allied army has landed: the shogunate’s army contests Sohara hill from the south, and the attacker has 8% more funds. The stone wall along the shore, built from 1276, is not placed in the 1274 scene. Existing Mongol infantry and crossbowmen represent the allied foot; no separate Korean unit list was made.
- **Ankara, 1402, m146.** [The Turkish Encyclopaedia of Islam](https://islamansiklopedisi.org.tr/ankara-savasi) records the decisive battle between Timur and Bayezid I on the Çubuk plain. The map takes the part where the centre rests on hills and the two wings manoeuvre. Both armies use the existing cavalry and infantry model system; no war elephants and no change of sides during the battle were made.
- **The Venetian land army.** Based on the [Cambridge University Press study of the Venetian land army](https://www.cambridge.org/core/books/abs/military-organisation-of-a-renaissance-state/military-development-and-fighting-potential/37B54E923A8A342D841AAE865F4E3E7D) and the Treccani encyclopaedia entries on [Carmagnola](https://www.treccani.it/enciclopedia/francesco-bussone_%28Enciclopedia-machiavelliana%29/) and [Gattamelata](https://www.treccani.it/enciclopedia/erasmo-da-narni-detto-il-gattamelata_%28Dizionario-di-Storia%29/). The unit list uses the mercenaries and territorial infantry of the first half of the fifteenth century. Later light cavalry regiments and the field guns of other countries were not brought in. Place names and unit designations are arranged to suit the game.

### The Kamakura yumi

[The Metropolitan Museum of Art’s catalogue of Japanese arms and armour](https://resources.metmuseum.org/resources/metpublications/pdf/Art_of_the_Samurai_Japanese_Arms_and_Armor_1156_1868.pdf#page=63) describes the mounted archery practice of warriors in the Heian and Kamakura periods. Samurai horse archers use the mounted archery action hbw. Their weapon bow_hy takes the mounted parameters of the existing horse bow and a 2 m arrow release height. Yumi foot archers keep the bow action, the bow_yumi weapon and a 1.4 m release height. Both use bow_yumi ammunition, and the trajectory is that of the yumi. The fit follows the existing process, and fit.json only gains the two lines for the new weapon. The samurai armour borrows the existing Chinese lamellar armour values, the tachi borrows kata, and the melee shock unit has its own card. These values and the number of cards are game approximations.

### Maps and retesting

The [map-making program](../../../bench/RrMaps.cs) reads the battlefield definitions for the [early](../../../tools/em/maps.json), [high](../../../tools/hm/maps.json) and [late](../../../tools/lm/maps.json) Middle Ages. Each new map sets its own hills, roads, rivers, coast, woods, fields and objectives. Village houses use building components of similar styles from the library, with their foundations. Landforms, orientation, side strengths, objectives and funds are all scaled down for a local fight. Maps and historical battles are added after the existing numbers. The add and no entries in a historical battle are used only for the historical regression of HistoricArmy; skirmishes and editable army lists still offer every unit card of the nation.

The commands below rebuild and check everything from the repository root. The map packages ship with the game. Maps only need to be built first when a map definition changes, and weapons only need refitting when a weapon changes.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
foreach ($era in 'em','hm','lm') {
    dotnet $bench rrmaps tools/$era/maps.json
    dotnet $bench newnat data tools/$era/spec.json data
}
dotnet $bench physdbtest fit
dotnet $bench medievaltest
dotnet $bench physdbtest
dotnet $bench datatest
dotnet $bench landtest data
dotnet $bench setuptest gold open maps mixed
foreach ($p in @{'em'='eb,et';'hm'='hj,hk';'lm'='lt,lv'}.GetEnumerator()) {
    dotnet $bench pairtest "era=$($p.Key)" "nat=$($p.Value)" n=1 seed=23 par=5
    dotnet $bench pairtest "era=$($p.Key)" "nat=$($p.Value)" hist=1 n=2 seed=23 par=4
}
```

- The [dedicated land test](../../../bench/MedievalTest.cs) checks 720 open army lists, 600 historical army lists, a mixed battle of all six nations, building meshes at two detail levels with their foundations, river beds and coasts, attack and defence objectives, and hand-picking from the whole unit list. All 1,320 army lists passed.
- The database has 20 eras, 133 nations, 1,466 unit types, 147 land maps and 161 land battles, with 0 broken references. 107,651 physics checks passed. 294 rearranged free-for-alls gave matching results.
- The nine maps added locally have no web samples, so their terrain is checked separately. All 82,800 sample points of the 138 original web maps match, and 201 of 55,200 lines of sight show old-version rule differences already known to the project. The nine maps were also rebuilt in a separate directory, and the five unit lists registered and the weapons refitted again. The SHA-256 of 23 files in all (rules packages, view packages, catalogue, unit lists and physics files) was the same.
- 66 same-era battles with sides swapped, at fixed seed 23, all reached a result. Byzantium and the Göktürks each won 10/14, Jurchen Jin 5/10, Kamakura Japan 7/10, the Timurid Empire 3/12 and Venice 10/12. The five historical battles were each run twice, with seeds 23 and 24. In both runs of Raid on the Yin Mountains the Göktürks held out to the 1,200-second limit and won; Byzantium won Yarmouk twice; the Jin army won Yancheng twice; Kamakura Japan won Hakata Bay twice; at Ankara each side won once. The sample is small and serves only as a check that the battles run.
