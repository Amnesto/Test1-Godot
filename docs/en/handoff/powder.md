# Seven land armies of the gunpowder eras

English version of [docs/handoff/powder.md](../../handoff/powder.md). If the two differ, the Chinese file is the current one.

The three unit lists are in [Thirty Years’ War](../../../tools/tyw/spec.json), [Seven Years’ War](../../../tools/syw/spec.json) and [Napoleonic Wars](../../../tools/nap/spec.json). They add 54 purchasable unit cards and 7 general unit types. Each nation has at least two generals, and a specific opponent or historical battle can name one of them. Nations of the same name in older eras keep their own unit lists. See also [six battlefields](powder-maps.md), [unit models](powder-art.md) and [naval battles](powder-sea.md).

| Era | Nation | Example generals | Purchasable unit cards | Infantry / cavalry / artillery budget, % | Infantry / cavalry / artillery units in the Balanced preset at 10,000 funds |
|---|---|---|---:|---|---|
| tyw | pl Poland–Lithuania | Koniecpolski, Chodkiewicz | 7 | 38 / 51 / 11 | 7 / 7 / 1 |
| tyw | tq Qing dynasty (including Later Jin) | Nurhaci, Hong Taiji | 6 | 42 / 48 / 10 | 7 / 6 / 1 |
| tyw | tm Ming dynasty (late Ming) | Yuan Chonghuan, Sun Chengzong | 7 | 57 / 22 / 21 | 9 / 3 / 3 |
| syw | sr Russia | Saltykov, Fermor | 8 | 57 / 20 / 23 | 7 / 3 / 3 |
| syw | ss Spain | Count of Aranda, Marquis of Sarria | 8 | 66 / 19 / 15 | 9 / 3 / 2 |
| nap | no Ottoman Empire | Jezzar Pasha, Abdullah Pasha | 9 | 55 / 26 / 19 | 9 / 4 / 2 |
| nap | ni India (Maratha) | Pohlmann, Mahadji Scindia | 9 | 49 / 29 / 22 | 8 / 5 / 2 |

Funds are spent on whole units. The last column is the mean over seeds 1 to 24 and does not count the general, who is issued automatically. Dismounted dragoons count as infantry. Men per card, designations, uniforms, costs, and accuracy and training parameters are game values. By default the whole unit list can be edited in every historical battle. The historical regression separately limits the units by the year of the battle and the part of it that is shown.

## Weapons and sources

- **Poland–Lithuania**. Winged hussars meet the enemy with half-plate, unarmoured horses and long lances, and the pancerni in mail follow up with short spears. The [Polish Army Museum](https://muzeumwp.pl/mwpedia/kopia-husarska-z-xvii-wieku/) records that the lances were often 4.5 to 5 m long. The model takes 4.8 m, with 3.95 m ahead of the grip. `kopiaC` keeps the energy, force and point parameters of `lanceC`, with its own reach. `fullReach` in `phys/melee.json` is switched on for this lance only. Before the first strike of a charge, `Form.Move` strikes at the weapon’s `Reach`. Once `Form.Fight` has used up the first strike the sabre is used, and the contact threshold returns to the 2.7 m of ordinary cavalry. Older weapons, `kontosC` included, keep the 3.4 m threshold during a charge. Final hits, parries and wounds are still resolved by the original physics. This check follows the moment of striking; it does not count kills or the weapon pose on screen. The fix to the marching AI in cavalry-only skirmishes is described in the [battlefield notes](powder-maps.md).
- **Late Ming**. Matchlocks, three-eyed guns, folangji guns and hongyi cannon are kept separate. The three-eyed gun has three shots and is then used as an iron hammer. Rattan-shield swordsmen throw one javelin before contact. [The History of Ming, vol. 92](https://zh.wikisource.org/zh-hant/明史/卷92) records that the folangji was reloaded by changing chamber pieces. The game shows this with the shorter loading time of the existing `gfol` and does not simulate each change of chamber. The hongyi cannon uses a Western long gun of the same period.
- **Later Jin and early Qing**. [The Palace Museum’s entry on the Grand Review](https://www.dpm.org.cn/lemmas/239621.html) lists mounted archery, matchlocks and artillery among its parts. Banner foot archers, horse archers and armoured cavalry share the `bann` armour; the foot bow `bow_qing` and horse bow `bow_hq` are separate. Han Banner matchlockmen and gunners wear cloth. The [Veritable Records of the Qing, quoted in LIANG Yong’s dissertation](https://publikationen.uni-tuebingen.de/xmlui/bitstream/handle/10900/110639/The%20Wealth%20of%20a%20Rising%20Empire-LIANG%20Yong_HUV2.pdf?isAllowed=y&sequence=1#page=196), deal with the casting of guns in the fifth year of Tiancong. The regression army lists for Sarhu in 1619 remove the Western heavy guns of both sides and the Later Jin’s Han Banner matchlockmen.
- **Russia and Spain**. The Russian army can take line infantry, grenadiers, four kinds of cavalry and two kinds of gun. The [Great Russian Encyclopedia](https://old.bigenc.ru/military_science/text/1976385) records the development of the unicorn between 1757 and 1759. `sr_ein` keeps the half-pood unicorn `gein`. At normal range its ammunition mix is 65% shell and 35% round shot, and canister can be used at close range. The [Spanish Army’s history of the Lusitania Regiment](https://ejercito.defensa.gob.es/unidades/Madrid/bripacii/Historial/Historia_del_Lusitania_8.html?__locale=es) records dragoons taking part in the war in Portugal in 1762. The Royal Guards and the dragoons are formed as separate units.
- **Ottoman Empire**. There are two cards, for the Janissaries and for Selim III’s [New Army](https://islamansiklopedisi.org.tr/nizam-i-cedid). Both use flintlocks; the former draw swords, and the latter have bayonets and can form square. Provincial troops, Albanian skirmishers, Egyptian Mamluks and others stand for the forces that could be raised at different times and places.
- **India**. This takes the armies of the Maratha princes. The European-drilled infantry and grenadiers follow the [Maharashtra State Gazetteer’s account of the European training of Scindia’s army](https://www.gazetteers.maharashtra.gov.in/cultural.maharashtra.gov.in/english/gazetteer/History%20Part/History_III/chapter_5.pdf#page=13) and have flintlocks, bayonets and cloth uniforms. Deccan matchlockmen borrow the matchlock ballistics of `arq_c`. Riders with issued horses and riders with their own horses are told apart as in the [Satara gazetteer](https://gazetteers.maharashtra.gov.in/Satara/english/SDGrevised/2%20HISTORY.pdf#page=34); the exact weapons follow the game’s division of roles.

In `NewNat`, `as` gives the source model. For artillery, `battery` separately supplies the gun, ammunition types, range table and draught, and the physics table alias is handled together with `GUNOVER`, `TW` and `resolved`. The Ming and Qing Western heavy guns and the Polish field gun reuse `g17`, which approximates guns of the period with a calibre of 110 mm, a 4.4 kg iron shot, 393 m/s, and 90-ball canister at close range. They have no shells. The calibre, loading time and canister count of every army’s guns are game models and do not represent measurements of any particular gun.

Late Ming matchlockmen cost about 4.96 per man, close to the 4.82 of the Ming army of the Jiajing–Wanli period. Early Qing Han Banner matchlockmen cost about 4.66 per man, and the matchlockmen in the existing list for the Eight Banners and Green Standard about 4.54. The late Ming and early Qing batteries of Western guns cost 735 and 695, the Spanish field gun of the same type costs 710, and the folangji stays at 600. Prices and unit layouts were checked against others of the same kind, and the differences in firearms and cavalry between the armies were kept.

## Rebuilding and retesting

First prepare m147 to m152 as described in the [battlefield notes](powder-maps.md). Run the commands below from the repository root. `newnat data` adds physics entries for new unit types; existing entries in `phys/kinds.json` must be kept in step with the unit list. Generation and `physdbtest fit` were also rerun in an isolated copy, and the SHA-256 of the seven JSON files game, common, maps, fit, kinds, guns and melee was unchanged.

```powershell
dotnet build bench/Bench.csproj -c Release
$bench = 'bench/bin/Release/net10.0/Bench.dll'
foreach ($era in 'tyw','syw','nap') { dotnet $bench newnat data tools/$era/spec.json data }
dotnet $bench physdbtest
dotnet $bench powdertest
dotnet $bench powdertest mixed
dotnet $bench powdermapstest
dotnet $bench pairtest era=tyw 'nat=pl,tq,tm' n=1 seed=23 par=6
dotnet $bench pairtest era=syw 'nat=sr,ss' n=1 seed=23 par=6
dotnet $bench pairtest era=nap 'nat=no,ni' n=1 seed=23 par=6
```

- 109707 checks of the physics database passed. 5 presets for each of the seven nations over 24 seeds, 840 army lists in all, passed; every unit type can be selected, and a mixed battle of all seven armies works.
- Trzciana with seed 23, two units of main cavalry on each side, was followed until at least 10 winged hussars had used first the lance and then the sword. With cavalry only, at 124.8 seconds 45 men had struck with the lance and 10 of them had gone on to the sword; the longest strikes of the two kinds were 3.926 m and 2.664 m. With one unit of musketeers added to each side, at 162.7 seconds 47 men had struck with the lance and 11 had gone on to the sword; the longest were 3.917 m and 2.676 m.
- Open battles between nations of the same era, with equal funds and sides swapped, gave 42, 18 and 30 games, and all of them finished. Poland–Lithuania won 1/16, the Qing 8/16, the Ming 15/16, Russia 6/10, Spain 5/10, and the Ottoman Empire and India 8/16 each. Results from a single seed depend heavily on the map, the preset and the way the battle develops. For example, the same Polish unit list won both historical regression games of the pursuit at Trzciana. The win rates are only observations, and no prices were changed because of them.
