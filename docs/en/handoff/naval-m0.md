# 2000s naval battles

English version of [docs/handoff/naval-m0.md](../../handoff/naval-m0.md). If the two differ, the Chinese file is the current one.

In “Skirmish” or “Free-for-all”, switch to naval and choose “Early 21st century · 2000s”. The first scenario is the Western Pacific. Ships can be mixed freely by hand; choosing ships by the preset checks the scenario year. Battles across eras still support 2 to 8 sides. See also [2020s naval battles](naval-m2.md).

## Fleets and sea charts

The US and Britain have 8 types each, Russia and China 9 types each. When this era was added the running total was 612 ship types, including the existing story ships. Ship histories, modelling choices and references for the four fleets are in [US and British fleets](naval-m0-west.md) and [Russian and Chinese fleets](naval-m0-east.md).

| Sea chart | Year | Preset sides |
|---|---|---|
| Western Pacific | 2010 | US, China |
| North Norwegian coast | 2001 | Britain, Russia |
| Caribbean Sea | 2003 | US, Britain |
| East China Sea shoals | 2005 | China, Russia |
| Edge of the Bering Sea | 2007 | US, Russia |
| South China Sea atolls | 2009 | Britain, China |

All six are hypothetical. The opening distance is based on 48 km and scales with the sea chart, the formation and the “Starting distance” setting. The battle area radius is at least 56 km; groups and islands change the actual spacing. Ships are filtered by the years in which the type and the air wing were in use. The month each ship entered service and its transfers are not broken down. The same year table also applies when another navy is chosen.

## Models and combat

- Surface ships, submarines and carrier aircraft share the existing naval simulation of detection, guidance, jamming, compartments and flooding. Firepower, air defence and the number of carrier aircraft are set per ship type. Damage is not adjusted to reach a win ratio. Performance that is unpublished or cannot be verified is estimated from the parameters of similar items in the game. Ranges, reloading, detection distances and hit probabilities are only for use in this game.
- The Nimitz class uses the aircraft mix of early 2010. The F/A-18E patrols and holds air superiority, the F/A-18C bombs, and the two-seat F/A-18F launches anti-ship missiles. The F-14 appears only with the Cold War version of the Nimitz class. The British light carriers have air wings from two periods. On the ski-jump deck of Admiral Kuznetsov, height, aircraft attitude and climb speed during the take-off run and on leaving the ship are calculated from the local curve. The Su-33 has its own folded-wing model. Some British aircraft and helicopters, and some missiles, share approximate shapes; their weapons and flight parameters are read separately. The twin-hull shape of the Type 022 missile boat shares one buoyancy and collision envelope.
- References for aircraft and equipment: [US Naval Air Systems Command](https://www.navair.navy.mil/node/6086), [Royal Navy Type 45](https://www.royalnavy.mod.uk/equipment/ships/daring-class), [Merlin helicopter](https://www.royalnavy.mod.uk/equipment/aircraft/merlin) and [Su-33 data](https://www.militaryfactory.com/aircraft/detail.php?aircraft_id=196). Values marked “估” (estimate) in the tables are all game settings.

## Regenerating and testing

Use Node 24 and .NET 10 in the repository root. The original naval exporter covers only the eras already in the web version. Rebuild the old data first, then run the commands below. Use separate, empty temporary directories for ships and for aircraft, so that unrelated models are not mixed in.

```powershell
dotnet build bench/Bench.csproj -c Release
node tools/sea/m0/build.mjs shots/inspect/naval00/raw
node tools/sea/bake/air.mjs shots/inspect/naval00/air su33
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench SeaHullBake shots/inspect/naval00/raw q=9 par=6
dotnet $bench SeaHullBake shots/inspect/naval00/air air su33 q=9
dotnet $bench seam0test
dotnet $bench seaairtest carrier wing surface sam ciws heli cmd
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seahulltest
dotnet $bench seauitexttest
```

`seam0test` checks the opening of the six sea charts, the year filter, all 34 types together, anti-ship and anti-aircraft missiles, underwater combat, settlement at the time limit, and an eight-sided battle across eras. `seaairtest wing` starts from an empty deck and checks the last aircraft taking off, joining up, transit in formation, bombing and pulling up. The Godot arguments `dev=SeaUiTest scene=m0 noback out=截图目录` (`截图目录` is the screenshot directory) retest the menus, the four nations, the sea chart thumbnails, the free-for-all and entering battle.
