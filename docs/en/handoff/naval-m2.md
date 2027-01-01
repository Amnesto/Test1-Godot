# 2020s naval battles

English version of [docs/handoff/naval-m2.md](../../handoff/naval-m2.md). If the two differ, the Chinese file is the current one.

In Skirmish, choose naval and “2020s”, then click “Philippine Sea” and “Use hypothetical sides”. With the default budget, the US and China are built around the Ford class and the Type 002 Shandong respectively. The free-for-all supports 2 to 8 sides, and modern fleets can be put together with other eras.

This era has 40 ship types: US 8, Britain 6, Russia 8, China 9, Ukraine 4, Iran 5. With the existing types there are 652 types or variants in total, including 6 story ships. The ships each nation can buy and the numbers available differ. Hit rates and damage are not adjusted to the opponent. For the basis of the models and the simplifications, see [US and British fleets](naval-m2-west.md), [Chinese and Russian fleets](naval-m2-east.md) and [Ukraine and Iran](naval-m2-coast.md).

## Carriers and air groups

| Era | Class | Air superiority | Bombing | Anti-ship missiles | Helicopters |
|---|---|---|---|---|---|
| 2000s | Nimitz class, early 2010 fit | F/A-18E × 12 | F/A-18C × 22 | F/A-18F × 12 | SH-60F × 7 |
| 2020s | Ford class | F-35C × 20 | F-35C × 24 | F-35C × 8 | MH-60R × 6 |
| 2020s | Shandong | J-15 × 16 | J-15 × 8 | J-15 × 8 | Z-9C × 8 |
| 2020s | Queen Elizabeth class | F-35B × 12 | F-35B × 12 | no separate flight | Merlin × 8 |

- The aircraft types of Nimitz follow [the 2009–2010 deployment record](https://www.navysite.de/cvn/cvn68deploy.htm) and [the history of Strike Fighter Squadron 14](https://www.airpac.navy.mil/Organization/Strike-Fighter-Squadron-VFA-14/About-Us/History/). Roles and numbers follow the game setup; transport, early warning and electronic warfare support aircraft are not listed separately. The F-14 stays on the 1980s Nimitz. The C shares the early Hornet shape. The E/F use their own fuselage and folding wings, the two-seat F has a longer canopy, and both the E and F share [the NH tail code of Carrier Air Wing 11](https://uswarships.jounin.jp/cvn_nimitz.htm). [F/A-18 series fact file](https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2383479/fa-18a-d-hornet-and-fa-18ef-super-hornet-strike-fighter/)
- The Ford class’s all-F-35C fighter wing is a hypothetical organisation that was specified for the game, and it includes the anti-ship role. In reality Gerald R. Ford has deployed with [Super Hornets](https://www.navy.mil/Resources/Photo-Gallery/igphoto/2003276111/). The game keeps 4 catapult tracks and 3 lifts. The [F-35C shape](https://www.f35.com/f35/news-and-features/everything-you-need-to-know-about-the-f-35c.html) and the [British F-35B](https://www.royalnavy.mod.uk/equipment/aircraft/f-35) are modelled separately. The B does not fold its wings, and its lift fan door is static.
- [Shandong’s J-15s](https://www.mod.gov.cn/gfbw/sy/rt/16397561.html) launch using two lifts and the ski-jump deck. The three fighter groups share one shape and carry different weapons by task. Aircraft length and parked wingspan are given by the model dimensions, which both the deck queue and taxiing avoidance read.
- Some entries among the guns, radars, missiles and torpedoes reuse the shapes and estimated parameters of similar equipment. All unpublished performance is game values. Multi-hull ships use one damage and buoyancy envelope. The overall beam of the Independence class includes the water channels between the hulls, and the hull test checks it as a trimaran. The crew of the 885M uses [the estimate of 64](https://www.armyrecognition.com/military-products/navy/submarines/cruise-missile-submarines/yasen-m-project-885m).

## Eight hypothetical charts

| Sea chart | Year | Default sides |
|---|---|---|
| Philippine Sea | 2025 | US, China |
| North Sea | 2024 | Britain, Russia |
| Western Black Sea | 2021 | Ukraine, Russia |
| Strait of Hormuz | 2023 | US, Iran |
| Arabian Sea | 2022 | Britain, Iran |
| Edge of the Sea of Japan | 2020 | Russia, China |
| Luzon Strait | 2026 | Britain, China |
| Indian Ocean | 2024 | US, Britain |

Automatic ship selection filters by the year of the ship type; choosing by hand gives access to the equipment of the whole era. The opening distance is based on 60 km, and the battle area radius is at least 70 km. Terrain, formation and sea chart parameters change the actual distance.

## Regenerating and retesting

Use Node 24 and .NET 10 in the project root. Generate the 2000s tables first, then this era. Use separate, empty temporary directories for hulls and for aircraft. The table export script does not bake geometry when only the script path is passed.

```powershell
dotnet build bench/Bench.csproj -c Release
$bench = 'bench/bin/Release/net10.0/Bench.dll'
node tools/sea/m0/build.mjs shots/inspect/naval20/raw ua_nim
node tools/sea/m2/build.mjs shots/inspect/naval20/raw
node tools/sea/bake/air.mjs shots/inspect/naval20/planes f18e f18f f35c f35b j15
dotnet $bench SeaHullBake shots/inspect/naval20/raw q=9 par=6
dotnet $bench SeaHullBake shots/inspect/naval20/planes air q=9
dotnet $bench seam0test
dotnet $bench seam0test m2
dotnet $bench seaairtest wing carrier surface heli sam ciws cmd
dotnet $bench seatest
dotnet $bench seadatatest
dotnet $bench seahulltest
dotnet $bench seauitexttest
```

The Godot arguments `dev=SeaUiTest scene=m2 noback out=截图目录` (`截图目录` is the screenshot directory) go from the menu into the free-for-all and the skirmish, check the sides, thumbnail and automatic ship selection of each chart, and then start the battle. Change the scene to `scene=m0` to retest the previous era.
