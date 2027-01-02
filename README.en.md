# Warfront · Godot edition

English version of [README.md](README.md). If the two differ, the Chinese file is the current one.

Real-time 3D battles from the Bronze Age to the 2020s, with 20 eras on land and 20 at sea. This is a remake of the [web version](https://github.com/Amnesto/Test1) in the Godot 4 engine. The Chinese name is 千年战阵.

What is different from the web version:

- **One physics model**: every land era uses the same physics. Stones, arrows, lead balls and armour-piercing shot fly by mass, speed, calibre and drag, and penetration depends on material and thickness. Blades, horses, elephants and tanks also strike by mass and speed.
- **[Allied skirmishes](docs/en/handoff/teams.md)**: on the army or fleet page, for land or sea, click “＋ Ally” to set up 2 to 8 sides of one era in two teams. The same nation can be chosen more than once. Each side picks its own army or ships, and “My command” decides which one you command. When one side faces several allies, the preset gives it extra forces of its own nation; anything you remove by hand stays removed.
- **[Waterloo](docs/en/handoff/waterloo.md)** (a battle in Skirmish): choose Waterloo under the Napoleonic Wars and click “Use historical sides”. You can then set up two French armies, the British and the Prussians separately. Trafalgar works the same way, with two British fleets, the French and the Spanish.
- **[Historical battles](docs/en/handoff/history.md)**: a separate item in the main menu, with Waterloo (1815) and Trafalgar (1805). Either side can be commanded in both. Units and ships carry their historical names and stand in their historical places, and the Waterloo reinforcements arrive at the time of day they did then.
- **Free-for-all across all eras**: on land and at sea, the default is 1v1. It can be changed to 2 to 8 sides in free teams, and each side picks any nation from any era. Battles within one of the original eras follow the web version; battles across eras keep the difference in equipment.
- **[Modern land warfare](docs/en/handoff/modern20.md)**: 2001–2010 has the United States, Britain, Russia, China, France and Iraq; the 2020s have the United States, Britain, Russia, China, Ukraine and Iran. The two eras have 127 and 135 unit cards, on battlefields 1.92 km square. In the 2020s all six nations can field FPV drone teams. Hypothetical battles can also use every type their nation has in that era.
- **Assyria & Spring and Autumn** has [Wu, Qi and the Neo-Babylonian Empire](docs/en/handoff/ia-three.md) on top of the original four nations, with land battles at Nineveh, An, Boju and Ailing and a sea battle off Langya.
- **[City-States & Warring States](docs/en/handoff/gp.md)** has 12 armies and 10 fleets. Athens, Sparta and Thebes choose their units separately, and the Warring States of Chu, Wei and Qi and the Maurya Empire can also take part. In Plataea or Chaeronea, “Use historical sides” gives you an alliance of several city-states to command.
- **City walls can be manned**: right-click a wall and infantry climb the stairs and shoot from behind the parapet. Defenders man the walls on their own, attackers bring up ladders, and guns can bring a wall down. The rivers, roads, bridges, houses and city walls of all 159 land maps have been reworked to match the real places and times; see section 11 of [ARCHITECTURE](docs/en/ARCHITECTURE.md).
- **Naval warfare** has 757 ship types, from galleys to aircraft carriers, with boarding actions, carrier aircraft and submarines. Flooding and capsizing are worked out from the holes in the hull and its compartments. [The 2000s at sea](docs/en/handoff/naval-m0.md) has 34 ship types from the United States, Britain, Russia and China and six hypothetical charts; [France and Iraq](docs/en/handoff/naval-extra.md) were added later. [The 2020s at sea](docs/en/handoff/naval-m2.md) has 40 ship types from six nations and eight hypothetical charts, and lets you command the Ford class, the Shandong and the Queen Elizabeth class.
- **Runs on your own computer**: simulation and rendering use all processor cores and the graphics card, without the limits of a browser.

The main menu has Skirmish, Free-for-all and Historical battles. In the first two, choose land or sea next to the title; for a historical battle, click the side you want to command. On land, double-click a unit, its flag or its card to follow it, and pan the camera or press Y or Esc to let go. Hold Alt and click to select all units of the same kind.

## Language

The game is in Chinese and English. Switch with the “English” / “中文” button in the main menu, or with “语言 / Language” in the settings. The change takes effect at once and is remembered. On the first start the game picks Chinese on a Chinese or Japanese system and English elsewhere. `lang=en` or `lang=zh` on the command line sets it for one run.

The English texts are in `data/lang/en/`. [How to translate](docs/en/TRANSLATING.md) explains the format and the terms. The English documents are listed in [docs/en](docs/en/README.md).

## Folders

| Path | Contents |
| --- | --- |
| `sim/` | Simulation: physics, combat, computer commanders. Pure C#, independent of Godot |
| `bench/` | Command-line tools: run battles without graphics, check balance and speed |
| `src/` | Graphics, camera, controls, interface |
| `shaders/` | Shaders |
| `data/` | Unit, animation, map and language data |
| `tools/` | Export and translation tools |

## Running

You need Godot 4.8 (.NET edition) and the .NET 10 SDK.

```
dotnet build Game.csproj
godot --path .
```

## Offline export for Windows

Checked on this machine with Windows x64, the PowerShell 5.1 that comes with the system, the portable Godot 4.8 .NET edition and the .NET 10 SDK. First prepare the official Windows export templates and the NuGet cache the project needs. The export script builds in a separate copy of the project and does not change shared resources. Choose an output folder that does not exist yet.

```powershell
& ./tools/export-windows.ps1 -Editor $GODOT -OfflineSdk $env:DOTNET_ROOT -Destination 'D:\Games\Warfront'
```

`$GODOT` is the path of the Godot console executable, with the templates next to it in `editor_data/export_templates/4.8.stable.mono`. The game comes with its own runtime. Copy the whole output folder and double-click `Warfront.exe`.

For test results see [land delivery checks](docs/en/handoff/land_delivery.md), [land balance within each era](docs/en/handoff/land_balance.md) and [naval notes](docs/en/handoff/naval.md).

## Sources

The assets are those of the web version: animations from the Carnegie Mellon University motion capture database (mocap.cs.cmu.edu), human bodies from MakeHuman (CC0), textures and skies from Poly Haven and ambientCG (CC0), trees from ez-tree (MIT), and elevation from AWS Terrain Tiles.
