# Land battles of the Roman Empire and the Three Kingdoms

English version of [docs/handoff/re.md](../../handoff/re.md). If the two differ, the Chinese file is the current one.

Era key `re`, 133 BC to AD 280. From the late Republic to the Empire, Rome, Gaul, Parthia, Germania, the Han dynasty and the Xiongnu keep their original keys. New are Cao Wei `rw`, Shu Han `rl` and Eastern Wu `rd`. Warring States Wei `gv`, Spring and Autumn Wu `gw` and the Russian army of the Crimean War `rs` stay separate. The Three Kingdoms include their forerunners from the end of the Eastern Han. One unit list stands for each army at its different stages.

| Army | Infantry | Cavalry | Infantry and cavalry budget in a balanced army list |
| --- | --- | --- | --- |
| Cao Wei | Wei halberd-shield infantry, Wuwei sabre-and-shield men, Guanzhong spearmen, Wei heavy crossbowmen, Hebei archers | Tiger and Leopard Cavalry, Bingzhou horse archers | 65%, 35% |
| Shu Han | White Plume guards, Hanzhong halberd-shield infantry, Baxi light spearmen, Shu heavy crossbowmen, Yizhou archers, Nanzhong Flying Army | Shu spear cavalry | 88%, 12% |
| Eastern Wu | Jiefan troops, Jingzhou halberdiers, Danyang light spearmen, Jiangdong sword-and-shield men, Jiangxia archers, Wu crossbowmen | Wu light cavalry | 91%, 9% |

The Tiger and Leopard Cavalry are recorded in the [biography of Cao Chun, attached to the “Biography of Cao Ren” in *Records of the Three Kingdoms*](https://zh.wikisource.org/zh-hans/三國志/卷09). Chen Dao and the White Plume guards appear in [a letter by Zhuge Liang quoted in chapter 341 of the *Taiping Imperial Reader*](https://www.shidianguji.com/zh/book/SK1958/chapter/1kfmltlkm4z03). The Nanzhong Flying Army is based on the [*Chronicles of Huayang*, “Records of Nanzhong”](https://zh.wikisource.org/zh-hans/華陽國志/卷四), which records troops moved into Shu after Zhuge Liang’s southern campaign. The left and right Jiefan divisions are in the [*Records of the Three Kingdoms*, “Biography of Hu Zong”](https://zh.wikisource.org/zh-hans/三國志/卷62). The number of men in each unit, the exact equipment and the division of battle roles are all designed to fit the scale of the game. For example, the Nanzhong Flying Army has light gear and crossbows, which shows its use in seizing hilly ground first.

## The Roman army

- **Legionary cavalry** `ri_eq` is mainly for scouting, guarding and pursuit. At standard scale, each card is 30 riders and costs 375. The original **auxiliary cavalry** `ri_cav` has 54 riders per card and costs 660, and suits a massed charge. The size of the legionary cavalry follows the account of a first-century legion in [The Roman Legion, University of Chicago](https://penelope.uchicago.edu/~grout/encyclopaedia_Romana/britannia/wales/legio.html): about 120 horsemen, used for scouting and carrying orders. The game divides them into small detachments. The equipment of both kinds of cavalry is simplified to the same mail, small shield and spear, and they use the existing cavalry rules.
- **Late Republic legionaries** `ri_mar` have their own model. Mail, long shield, heavy javelin and short sword use the original physics tables. The Principes `ro_pri` of Rise of Rome stay separate. The Praetorian Guard and the Syrian archers still use `hamatF`, and the archers still use composite bows.
- The five original historical battles keep their numbers and match-ups. In the four older battles that involve Rome, `no` leaves out the new legionary cavalry, but only to reproduce the old army lists. In skirmish, all seven Roman unit cards can be chosen by hand on these maps. In free-for-all, both kinds of cavalry can be bought at once.

## Checking the unit models

| Unit type | Equipment used in the game |
|---|---|
| Late Republic legionaries | Mail, bronze helmets and long shields set them apart from the later infantry in segmented armour. The long feathers on the helmets of the old Principes were removed and the long shields now have a feather pattern. [Notes on equipment in the late Republic](https://the-past.com/military-history/106/feature/great-commanders-julius-caesar/) |
| Imperial legionaries | Keep segmented armour, iron helmets, curved rectangular shields, heavy javelins and short swords. In reality mail was used too. [English Heritage material on soldiers’ equipment](https://www.english-heritage.org.uk/siteassets/home/learn/teaching-resources/resources-library/hadrians_wall_teachers-kit-2022.pdf#page=13) |
| Praetorian Guard | The old scale armour texture did not match the mail protection group. Now uses the colour and normals of mail, and an iron helmet. The original blue shields, white clothes and bronze-coloured ornament are kept. This is one combination the game uses to make the unit recognisable. |
| Auxiliary infantry and auxiliary cavalry | Keep mail and oval shields. Auxiliary infantry now has iron-coloured helmets. Mail-clad auxiliaries can be seen in the [classification of figures on Trajan’s Column](https://arts.st-andrews.ac.uk/trajans-column/the-project/the-human-figure-types/). |
| Syrian archers | Keep the long tunic, mail, conical helmet and composite bow. The helmet is now iron-coloured, and the left forearm has a leather bracer with several straps. Compare with the [Roman Army Museum’s notes](https://romanarmymuseum.com/about/the-syrian-archers-on-hadrians-wall/) and the archer reliefs on Trajan’s Column. |
| Legionary cavalry | Separate card and model, with a red shield bearing a pale double-wing pattern. Reuses the skeleton and riding movements of the auxiliary cavalry. |

The game gives each unit type one fixed design, covering typical equipment from different years. The same unit type is not re-dressed for each historical battle, and the cloth colours or legion shield designs of armies in different regions are not claimed as historical fact. Centurions and standard bearers are not sold separately. Artillery teams and the baggage train are not listed separately either. Wei uses blue, Shu crimson and Wu green, with the existing skeletons and weapons of infantry and cavalry. The iron helmets of the Tiger and Leopard Cavalry, the pale plumes of the White Plume guards, the dark red plumes of the Jiefan troops, and the shield designs of each state are all there to help you tell them apart on the battlefield.

From the root folder, run `& ./tools/gp/models.ps1 -GodotPath $GODOT -Only re` to generate these 29 unit models. `rome` generates only the five Roman models, and `kingdoms` only the 24 of the Three Kingdoms. The tool uses .NET 10 and the WebP codec of the local Godot 4.8. Original base models and the modified game files are stored separately.

## Two ordinary land maps

**Yiling, 222, m140.** Liu Bei holds the forward camps of the Shu army, and Lu Xun leads the Wu army in a counter-attack. The great river lies to the west, with ridges and woods to the east. You can approach the Shu camps along the bank or through the valleys. Based on [*Records of the Three Kingdoms*, “Biography of Lu Xun”](https://zh.wikisource.org/zh-hans/三國志/卷58). The attacker’s budget is 12% higher. The regression line-up leaves out the Nanzhong Flying Army, which appeared only after the southern campaign.

**Jieting, 228, m141.** Ma Su holds the position on the southern hill, and Zhang He leads the Wei army in an attack from north to south. The stream at the bottom of the valley can be forded, and the western slope is gentler. Based on [*Records of the Three Kingdoms*, “Biography of Zhang He”](https://zh.wikisource.org/zh-hans/三國志/卷17) and [“Biography of Wang Ping”](https://zh.wikisource.org/zh-hans/三國志/卷43). The attacker’s budget is 10% higher.

Both maps use the usual north and south deployment and fighting over an objective. The course of the battle is told in the description. Automatic fire attacks, cutting off of water and withdrawals are not scripted. The terrain is taken from a local stretch of battlefield. The exact roads, houses, camps, river courses, trees and directions are game settings. In skirmish, each side can set its army lists freely.

## Rebuilding and retesting

Run from the repository root. The map packs are distributed with the data, so they usually need no rebuilding. When the terrain changes, first make the maps with [RrMaps](../../../bench/RrMaps.cs) from the [map definitions](../../../tools/re/maps.json), then register them with [NewNat](../../../bench/NewNat.cs). NewNat also handles the new equipment of old nations and their separate models, as set in the [unit list definitions](../../../tools/re/spec.json). Extra units for old nations go through `patchNat`. Writing `"model":null` in `tweak` removes the original alias, and the parsed table then uses the unit type’s own model.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench rrmaps tools/re/maps.json
dotnet $bench newnat data tools/re/spec.json data
dotnet $bench remapsTest
dotnet $bench rrmapsTest
dotnet $bench datatest
dotnet $bench physdbtest
dotnet $bench setuptest gold open maps mixed
dotnet $bench pairtest era=re 'nat=rw,rl,rd,ri' n=1 seed=23 par=6
dotnet $bench pairtest era=re hist=1 'nat=rl,rd,rw' n=2 seed=23 par=4
```

- The [Three Kingdoms and Rome dedicated test](../../../bench/ReMapsTest.cs) and the Chu–Han one each check 480 army lists. The new maps were checked for preview, foundations, buildings, river bed, attack and defence, and generals. With a hand-picked mix of the seven Roman cards, all four old historical battles can be deployed. Across the library, 1,426 unit types, 142 maps and 156 historical battles have no broken references. 106,840 physics-table checks passed. After running the Warring States, Chu–Han and Roman Empire definitions again, the data was the same. Rebuilding the rules packs and picture packs of four land maps separately also gave the same files as the originals.
- On this machine, `landtest data` on the 138 original web maps matches on all 82,800 points. Of 55,200 lines of sight, 201 differ, all within the old maps where the project allows a difference. The four original maps have no web samples, so their terrain objects were checked separately.
- With fixed seed 23, all 52 battles within the era, swapping sides, among Wei, Shu, Wu and Rome, reached a result. Wei won 13/16, Shu 3/16, Wu 12/16 and Rome 11/16. Seeds 23 and 24 were also run with the historical line-ups: at Yiling each side won one, and at Jieting Wei won both. The sample is small, and the results are only for rechecking.
