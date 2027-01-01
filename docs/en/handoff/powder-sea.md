# Seven fleets for the Thirty Years’ War, Seven Years’ War and Napoleonic Wars

English version of [docs/handoff/powder-sea.md](../../handoff/powder-sea.md). If the two differ, the Chinese file is the current one.

This round adds seven fleets, 27 ship types and three charts, and fills in the Ottoman side of the existing naval battle of Athos. Counted by era, the whole game has 131 fleets, 748 ship types and 131 charts (including five general-purpose charts).

| Era | Sides in this round | Ship types and tactics | Fighting men on deck |
|---|---|---|---|
| Thirty Years’ War | Poland–Lithuania `pl` | Galleons close with the enemy, armed merchantmen add fire, pinnaces pursue | Muskets, pikes |
| | Qing dynasty including Later Jin `tq` | Former Denglai warships escort; sand junks and oared boats cross the sea | Muskets, bows |
| | Late Ming `tm` | Guang junks and Fu junks are the main force, with sea patrol junks, centipede ships and fire ships in support | Muskets, pikes |
| Seven Years’ War | Russia `sr` | Baltic ships of the line, frigates, gun galleys, rowing gunboats | Line infantry, grenadiers |
| | Spain `ss` | Two sizes of ship of the line, escorted by frigates and brigs | Line infantry, grenadiers |
| Napoleonic Wars | Ottoman Empire `no` | 80-, 74- and 64-gun ships form the line, supported by frigates and xebecs | Janissaries, New Army |
| | India (Maratha) `ni` | Grabs, gallivats and gunboats work along the coast | Line infantry, musketeers |

The Thirty Years’ War now has 9 fleets, 30 types and 4 charts; the Seven Years’ War 6 fleets, 22 types and 4 charts; the Napoleonic Wars 9 fleets, 55 types and 9 charts. Sailors and officers of the Seven Years’ War use `sm_jack` and `sm_off`; the other five nations use their own gunners. All fighting men who can board come from the nation’s own land unit types. `sr` and `ss` of the Seven Years’ War are separate from `ru` and `ep` of the Napoleonic Wars, and the Trafalgar preset is still Britain against France and Spain.

## Charts and sources

* `tyw_2` Oliwa (1627), Poland–Lithuania against Sweden. The [National Maritime Museum in Gdansk](https://nmm.pl/2007/11/21/380-rocznica-bitwy-pod-oliwa/) describes the capture of the Swedish flagship and the sinking of Solen. The preset leaves out Sweden’s large royal warships. The King David hull already in the project represents the main Polish ships.
* `tyw_3` Liaoluo Bay (1633), late Ming against the Netherlands. [Lin Yifan’s paper on Sino-Dutch relations, based on the negotiations over the Dutch incursions of the late Ming](https://www.his.ntnu.edu.tw/publish03/downloadfile.php?issue_id=32&paper_id=196#page=17), tells how the Ming fleet closed on the Dutch ships, boarded and set fires on an October morning. The preset uses Dutch armed merchantmen and fast boats to stand for the Company’s fleet, and leaves out the large home warships. Fire attacks use the fire ships already in the game; the exact ship types and numbers in the sources were not reconstructed.
* `syw_3` Off Havana (1762), Spain against Britain. [The Spanish Navy’s Revista de Historia Naval, no. 94](https://armada.defensa.gob.es/archivo/mardigitalrevistas/rhn/2006/200694.pdf#page=55), records that the garrison scuttled warships in the harbour and detached men to defend positions on land. Here the Spanish fleet is assumed to sail out before the harbour is blocked. `drill=1` is set, and the interface marks the battle as “Hypothetical”.
* `nap_3` Athos (1807). The existing Russian side is kept, and the Ottoman Empire is added as the other side. Following the [Russian culture portal’s account of the battle of Athos](https://www.culture.ru/objects/2443/afonskoe-morskoe-srazhenie), ships of the line do most of the fighting. Automatic fleet selection leaves out Russian brigs and rowing gunboats and the Ottoman xebec. The coastline, wind, waves and direction of the original chart are unchanged.

These limits affect automatic ship selection only; a player can pick from the nation’s full ship list by hand. The Danish side of Kolberger Heide and the Swedish side of the Stettin Lagoon are not part of this round and keep their original settings.

The Qing fleet is based on the [Draft History of Qing, vol. 234](https://zh.wikisource.org/zh-hans/%E6%B8%85%E5%8F%B2%E7%A8%BF/%E5%8D%B7234), which records Kong Youde and others coming over with ships and firearms, and on [Korean records of the Qing army gathering ships in 1637 and calling up the Korean navy to attack Pi Island](https://db.history.go.kr/common/compareViewer.do?levelId=jo_024_0010_0020_0200&type=diachronic). It shows former Han Banner troops and a sea-crossing fleet with small Ming-style coastal boats; no steamers or guns of the nineteenth-century Qing army were brought in. The Russian ship of the line of the Seven Years’ War uses the game’s 64-gun hull to approximate the 66-gun ships common at the time, after the [St Petersburg collection of studies on northern European history](https://www.aroundspb.ru/uploads/history/sbornik_north_europe/sbornik_north_europe_2017.pdf#page=88). The Maratha fleet is based on the [Maharashtra gazetteer’s History of the Konkan](https://gazetteers.maharashtra.gov.in/cultural.maharashtra.gov.in/english/gazetteer/Gazetteer%20of%20Bombay%20Presidency/history_of_the_konkan/section_9.pdf#page=11), which records the fleet at Vijaydurg and the activities of the Dhulap family up to 1812. Two-masted sailing ships and shallow-draught oared boats approximate the two local types. The Marathas have no ocean-going ships of the line.

## Ship models and flags

`tools/powder/sea.json` lists each type’s source ship, nation name, roster, paint, number of ships per group and crew parameters. Ship names are a mix of historical ship names, place names and invented names. Hulls, compartments, weapons, speed, crew, tonnage and cost all keep the values of existing models. Fleet organisation, the match between ship names and exact types, wind, waves and coastlines are game values. 18 types use vertex colours. The other 9, large sailing warships, use the mesh of a ship of the same type and load the side paint and stern image at run time. For the stern, `sternBase` points to the shared blank stern, `livery` chooses the matching paint, and the flag position is on the mizzen mast.

The flag designs are simplified so that they are easy to recognise in the game. Poland–Lithuania takes [the white eagle and the horseman, two coats of arms](https://www.gov.pl/web/diplomacy/polands-day-of-the-flag). The Ming and Qing use flags with Chinese characters in vermilion and golden yellow. Russia has a double-headed eagle on the land flag and [St Andrew’s saltire](https://www.prlib.ru/news/1980657) on the naval ensign. Spain takes [the white ground of the eighteenth-century Bourbon naval ensign](https://armada.defensa.gob.es/ArmadaPortal/page/Portal/ArmadaEspannola/conocenosespeciales/prefLang-es/02dia-de-las-fuerzas-armadas--07dia-de-las-fuerzas-armadas-2012--01conoce-a-la-armada--00historiade-la-armada--05origen-bandera-espanola-es), with a wine-red saltire and a castle added. The Ottoman land flag is dark green, and the naval ensign is [the crescent and eight-pointed star on red, in use from 1793](https://makale.isam.org.tr/server/api/core/bitstreams/4447cb7a-e6e6-49fc-8e8c-be83392f3b73/content#page=4). India has a sun on a saffron ground, and its naval ensign is swallow-tailed. Three rectangular naval ensigns flip as a whole with the cloth; the Chinese characters and the other main designs are turned the right way round by the shader’s character area.

## Reproducing this

Run from the project root. The flag script needs Windows, System.Drawing and the KaiTi typeface. The 27 new `data/sea/ship/*.prc` files and 7 `data/sea/tex/*E.png` files may be hidden by this machine’s exclude list. Land flags are written to `shaders/flags.prc`.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore -o shots/inspect/powdersea/check
$bench = 'shots/inspect/powdersea/check/Bench.dll'
dotnet $bench seapowder build
& .\tools\powder\sea-flags.ps1 -Bench $bench
dotnet $bench seapowder
dotnet $bench seamed
dotnet $bench seare
dotnet $bench searr
dotnet $bench seagp
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench seahulltest
dotnet $bench searun side=tm:tyw,nd:tyw map=tyw_3 seed=31 serial min=120 limit=120
```

## Measured results

* With seed 31, the checks of side swapping, the three fleet presets, mizzen flag positions and stern paint passed. In 20 minutes of fighting, the two sides together scored 42 hull hits at Oliwa, 31 at Liaoluo Bay, 257 off Havana and 73 at Athos. In free naval battles, Qing against Ming, Russia against Prussia and the light ships of India against Britain scored 27, 37 and 29. All 27 types were also picked by hand for a mixed battle of seven sides with 30 ships, which was settled at 900 seconds.
* Liaoluo Bay was also run for 120 minutes. When time ran out the Ming had 12 ships left and the Dutch 11, and the Netherlands won on remaining strength. Only one seed was tested, and the historical outcome was not used to force the result.
* The four older regressions for Ancient Greece and the Warring States, Chu–Han, the Three Kingdoms and the Middle Ages passed. 117,658 checks in `seadatatest`, 37,520 in `seatest`, 160,230 in `seauitexttest` and 385,429 in `seahulltest` passed. The hull test keeps its old sample and the mandatory check of the Arleigh Burke class, and then checks all 27 types of this round. 108 checks for overlapping faces at the four detail levels of the new ships were run separately, and all passed. The new packages total 5,327,421 bytes, and the finest level has 1,166,288 raw triangles.
* The 102 existing land flags and their character-flipping parameters were compared one by one and had not changed; there are now 109. The textures of the seven nations’ land flags and naval ensigns were checked. In the exported Windows version, choosing nations, changing charts, previewing fleets and starting battles all passed the interface test for the three eras. Trafalgar was also replayed separately in the development version, which confirmed that the four fleets (British, British, French and Spanish) can still each choose ships on their own.
