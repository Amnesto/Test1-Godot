# Six battlefields for the seven nations of the gunpowder eras

English version of [docs/handoff/powder-maps.md](../../handoff/powder-maps.md). If the two differ, the Chinese file is the current one.

The numbering continues from m000 to m146. [Thirty Years’ War](../../../tools/tyw/maps.json), [Seven Years’ War](../../../tools/syw/maps.json) and [Napoleonic Wars](../../../tools/nap/maps.json) each gain two parts of real battles. Each one takes a single clash. River banks, roads, villages and slopes are scaled down to the game’s view and marching distances, and south and north mean the starting positions. The named general stands for the command level of the force or theatre. In the historical army lists, `add` sets the minimum number of units and `no` leaves out unit types that were not present. Picking by hand can still use all regular unit cards of the nation.

| Number | Year and battlefield | South | North | Objective | Source map for buildings, and number |
|---|---|---|---|---|---|
| m147 | 1619 Sarhu | tm Ming western column | tq Later Jin Eight Banners | North attacks the camp on Sarhu hill | m133, 24 |
| m148 | 1629 Trzciana | pl Poland–Lithuania | sw Sweden | Encounter battle | m054, 12 |
| m149 | 1759 Kunersdorf | px Prussia | sr Russia | South attacks the main Russian height | m050, 31 |
| m150 | 1762 Vila Velha | ge Anglo-Portuguese raiders | ss Spain | South attacks the gun position on the river bank | m100, 17 |
| m151 | 1799 Mount Tabor | fr France | no Ottoman Empire | Encounter battle | m015, 14 |
| m152 | 1803 Assaye | gb East India Company army | ni Maratha allied army of India | Encounter battle | m135, 22 |

## Sources and battlefield choices

- **Sarhu** takes the part after Du Song had sent some of his men to the Jilin Cliff, when Nurhaci massed his force against the Ming camp on the hill. The height on the southern side is the defenders’ camp, and the deep river on the western side has a ford. The historical army lists leave out the hongyi cannon of the Ming and, for the Later Jin, its hongyi cannon and organised units of Han Banner matchlockmen. [Huang Pumin, The Battle of Sarhu](https://www.aisixiang.com/data/117035.html)
- **Trzciana** takes the pursuit after the Swedish rearguard had been broken, about 7 km from the village. Koniecpolski and Gustavus Adolphus both fought in person. The historical army lists take only the cavalry that clashed, and the Imperial reinforcing horse is merged into the Commonwealth side. The Swedish infantry and baggage withdrew separately towards Stuhm, and the muskets and guns of the first fighting in the village did not go with the force into this part. Low hills, wood edges and shallow streams divide the routes on which the cavalry can deploy. [Polish Army Museum](https://muzeumwp.pl/timeline/bitwa-pod-trzciana/) and [Histmag’s study of the phases of the battle](https://histmag.org/Lew-Polnocy-ucieka-przed-husaria-bitwa-pod-Trzciana-27-czerwca-1629-9646)
- **Kunersdorf** takes the Prussian advance from the Russian left wing towards the main position. A valley is left between the two ridges, and the area of the ponds is drawn as marsh at reduced scale. Saltykov commands the Russian army; the Austrian reinforcements are not listed as a separate side. [Battlefield material and plan of the Seven Years’ War](https://www.kronoskaf.com/syw/index.php?title=1759-08-12_-_Battle_of_Kunersdorf)
- **Vila Velha** starts after Charles Lee had led the Anglo-Portuguese force across the Tagus, with the gun position between two heights as the prize. The Anglo-Portuguese raiders use the British unit list, and fog stands for the limited view of a night attack. The Count of Aranda stands for the command level of the Spanish theatre; the officer commanding at the gun position is not listed separately. [History of the British Sixteenth Light Dragoons](https://upload.wikimedia.org/wikipedia/commons/7/7d/Historical_record_of_the_Sixteenth%2C_or%2C_The_Queen%27s_Regiment_of_Light_Dragoons%2C_Lancers_%28microform%29_-_containing_an_account_of_the_formation_of_the_regiment_in_1759_and_of_its_subsequent_services_to_%28IA_cihm_48350%29.pdf#page=35) and [material on the Portuguese frontier defences](https://www.altotejo.org/acafa/docsn6/linha_talhadas_moradal_113_203.pdf#page=13)
- **Mount Tabor** takes the part where Kléber’s division met the relief army from Damascus on the plain below the mountain; the peak is at the edge of the battlefield. Abdullah Pasha commands the Ottoman side. The reinforcements Napoleon brought up later are not part of the opening forces. [Detailed account of the Battle of Mount Tabor](https://www.napoleon-empire.org/batailles/mont-thabor.php)
- **Assaye** starts after Wellesley’s force had crossed the river and Pohlmann had turned the Maratha infantry to face it. The battlefield has been rotated: the Kaitna river is in the west and keeps its ford, and the Juah river is in the east and is treated as shallow water. The East India Company side uses the British unit list to stand for both British troops and local infantry. [Map at the University of South Florida](https://etc.usf.edu/maps/pages/10500/10542/10542.htm) and [Sarkar’s history of the war](https://indike.org/pramana/ins.general.sarkar-1932.v4.c58)

## Rebuilding and checking

Run from the repository root. If the finished packages are already there, skip the first loop and only recheck. Rebuilding rewrites the map registration and the game database, so run it one after the other with unit list updates, not at the same time.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
foreach ($era in 'tyw','syw','nap') {
    dotnet $bench rrmaps tools/$era/maps.json
    dotnet $bench newnat data tools/$era/spec.json data
}
dotnet $bench powdermapstest
dotnet $bench landtest data
foreach ($p in @{'tyw'='tm,tq,pl';'syw'='sr,ss';'nap'='no,ni'}.GetEnumerator()) {
    dotnet $bench pairtest "era=$($p.Key)" "nat=$($p.Value)" hist=1 n=2 seed=23 par=4
}
```

- The [map maker](../../../bench/RrMaps.cs) sets all river beds from the nearest bank, clears vegetation from them, and puts fords on the first river. When a village is moved, the lakes of the source map are removed, and a free-standing windmill stays where it was with its foundation. In an isolated rebuild of m138 to m152, the SHA-256 of each of the 30 `.land` and `.view` files was the same.
- The [dedicated test](../../../bench/PowderMapsTest.cs) checks river depth, fords, landmarks, the centres and wall corners of 120 buildings, building meshes at two detail levels, generals, attack and defence objectives, hand-picked unit cards and 720 historical army lists. Before the maps are registered, `powdermapstest terrain` can be run first. The six maps have no point-by-point web samples, and `landtest` runs the same set of terrain assertions on them.
- The [old-style tactics](../../../sim/Ai/Chief.Old.cs) used to make a cavalry-only force keep falling back behind its own front edge. Now, in a skirmish, regular cavalry-only forces advance on their own, and while no target has been chosen they approach the enemy line with their original spacing across the front. Mixed forces, attack and defence battles, mounted archers, war elephants and chariots keep the original tactics. At Trzciana with seed 23, the first cavalry casualty came at 77.7 seconds, after the two sides had advanced 185 m and 146 m on average. The dedicated test checks that both sides close in and really fight; who wins is left to the simulation.
