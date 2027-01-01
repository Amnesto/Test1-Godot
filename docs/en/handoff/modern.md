# 2001–2010 land warfare (archive of the first version)

English version of [docs/handoff/modern.md](../../handoff/modern.md). If the two differ, the Chinese file is the current one.

For the current army lists, maps and bombing rules see [Modern land warfare](modern20.md). The text below keeps the test results of the first version.

In a skirmish, choose “Early 21st century · 2000s” under land warfare. To try the US guided bombs, pick “Stand-off in the hills” (2010), click “Use hypothetical sides”, and buy a flight with GBU-38 or GBU-31 in its name from the US aircraft section. Click the ground to give a coordinate, or circle an area to spread the impact points inside it. Once released, a bomb still flies to its original coordinate, so a vehicle that drives away may escape the strike. The ordinary loads are still available.

The new era is open for land warfare only. The six hypothetical battles use the existing maps. “Use hypothetical sides” applies the two sides and the equipment limits of that battle. In 2001 neither side can send fixed-wing aircraft, and in 2008 neither side can send heavy bombers. Choose “恢复自由选兵” (return to free choice of units) to use all the forces of the decade. In a free-for-all, teams can be formed freely across eras. Land warfare now has 19 eras, naval warfare still has 18.

## Forces and values

| Code | Side | Unit cards for sale |
| --- | --- | ---: |
| ua | United States | 23 |
| ub | Britain | 18 |
| ur | Russia | 22 |
| uc | China | 22 |

The 85 unit cards are 39 infantry and artillery cards, 20 vehicle cards and 26 aircraft cards. Different loads of the same aircraft type count as separate cards. There are also four command units. Free mode uses representative formations from the later part of the decade. Models were chosen from public service records, and the four sides share the same physics and damage rules. Where armour, ammunition, sights and internal layout lack sources that can be checked, the estimates are conservative. In particular, early in-service versions, improved versions and exhibition figures of Chinese and Russian equipment are kept apart. No nation gets a factor on hit probability or damage, and no fifty per cent win rate was set as a target.

- The US M4 and Javelin are models already in service in this era. The Javelin can guide itself after launch. [Army procurement record](https://www.asafm.army.mil/Portals/72/Documents/BudgetMaterial/20082009/gta/ga-wtcv.pdf#page=70) · [Javelin service and test record](https://www.army.mil/article-amp/269600/u_s_army_yuma_proving_ground_hosts_javelin_missile_operational_test)
- Britain uses improved models of the SA80 family, based on [material from the House of Commons Defence Committee](https://publications.parliament.uk/pa/cm200304/cmselect/cmdfence/572/572we05.htm) and the [Ministry of Defence record of magazine use](https://www.gov.uk/government/news/troops-in-afghanistan-get-new-lightweight-rifle-magazines).
- The Russian Kornet follows the early version in the [2001 equipment guide](https://man.fas.org/dod-101/sys/land/row/weg2001.pdf#page=186). China keeps the mix of Type 81 and Type 95 rifles in service side by side, based on a [2009 report](https://news.cctv.cn/china/20090915/107452.shtml) and the [development record of the Type 95](https://jf2.hep.com.cn/e630f22f2c5149838355b4134f143501.pdf#page=3).
- See [vehicle models and protection assumptions](m0-vehicles.md) and [air support and guided bomb accuracy](m0-air.md). There is no simulation of independent radar search, beyond-visual-range air combat, laser-guided bombs or satellite jamming. Night vision is handled by each unit's equipment.

There are 9 new vehicle model files and 13 new aircraft model files, including variants of the same family. Six hand-held weapons have three levels of detail. Soldiers' uniforms, some airframes and some vehicles reuse late Cold War models, and the hands are slightly off position on a few weapons. Detail on a model does not mean that every matching piece of equipment is simulated.

## Retest within the same era

Each battle used the six seeds 142, 45, 279, 1318, 71 and 219. Each side had a budget of 10000 points and an automatic balanced army. Each seed was run once in the original positions and once with positions swapped, keeping both armies. The table below counts wins by side, including decisions on time. All 72 games produced a result. Slot 0 won 33 games and slot 1 won 39. Terrain, attack and defence tasks, weather and banned equipment can all affect the result of each battle, so this cannot be used to rank the overall strength of the four nations.

| Year | Hypothetical battle | Map | Result of 12 games |
| --- | --- | --- | --- |
| 2001 | Clash in the valley | Panjshir Valley | United States 2, Russia 10 |
| 2004 | Frozen river | Zhenbao Island | China 5, Russia 7 |
| 2006 | Canal line | Hanover Plain | Britain 7, Russia 5 |
| 2008 | Storm on the Bashang | Zhangbei | China 3, United States 9 |
| 2009 | Edge of the pinewoods | North German Plain | Britain 2, China 10 |
| 2010 | Stand-off in the hills | Fulda Gap | United States 6, Russia 6 |

Other tests covered mixed armies with eight sides, anti-tank missiles, command-guided anti-aircraft missiles losing guidance, bombing by aircraft and the mount points on models. The six US loads had 96 fixed-point trials in total, and 64 impact points were recorded for each guided load. The standalone build was used to check the unit limits of the six battles and the return to free choice, buying and deploying the three guided loads, land missile markers, cover hints and wrecks staying on the battlefield. The simulation tests and the interface checks in the standalone build were run separately.

## Reproducing the results

Normal building and running read the committed data directly. Run the checks below from the repository root with .NET 10.

```powershell
dotnet build bench/Bench.csproj -c Release
$b = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $b datatest
dotnet $b physdbtest
dotnet $b moderntest full series
dotnet $b moderntest full series swap
dotnet $b airtest precision
dotnet $b samtracktest
dotnet $b vehtest armor wreck msl pen same
```

If the tables need to change, run `./tools/modern/build.ps1 -Base <基准数据目录>` (基准数据目录 = baseline data directory) with PowerShell 7.5 or later in a separate working copy. The baseline directory keeps the original `data/db/game.json`, `data/proc/arm.json` and `phys/*.json` from commit `7f23f83`. The script writes into the current copy. Then run `dotnet $b physdbtest fit` to rebuild `phys/fit.json`, and run the checks again. Keep the baseline directory, so that entries are not added twice to a table that already has m0. The build code for vehicles, airframes and hand-held models is in `tools/modern/vehicles.ps1`, `AirBake.cs` and `ArmBake.cs` respectively. The command to rebuild the hand-held models on their own is below.

```powershell
Add-Type -Path sim/Io/Pak.cs,sim/Io/MeshCodec.cs,tools/modern/ArmBake.cs
[ModernArmBake]::Run("$PWD/data/proc")
```
