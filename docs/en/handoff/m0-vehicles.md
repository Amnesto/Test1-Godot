# Land vehicles of 2001–2010

English version of [docs/handoff/m0-vehicles.md](../../handoff/m0-vehicles.md). If the two differ, the Chinese file is the current one.

The four nations have 20 vehicle cards in all. The selection is a set of equipment from the later part of the era, with older vehicles next to new ones already delivered by then. The scenarios have separate lists of banned equipment, see `tools/modern/scenarios.ps1`. The list should not be taken as the organisation that any unit of the four nations had in every year of the decade.

| Side | Main battle tanks | Mechanised infantry and reconnaissance | Short-range air defence |
| --- | --- | --- | --- |
| United States | M1A2 SEP | M1126 Stryker, M2A3 | Avenger |
| Britain | Challenger 2 | FV432, Warrior, Scimitar | Stormer HVM |
| Russia | T-72B, T-80BV, T-90A | BTR-80, BMP-2 | Tunguska |
| China | Type 96, Type 99 | Type 63C, Type 86 | Type 95 |

## Sources and choices

- The former US troop carrier card is now the M1126 Stryker. It keeps the unit key `ua_113`, and the vehicle key is `m1126`. It has an eight-wheeled chassis, a crew of two and nine infantry. The remote weapon station carries an M2 heavy machine gun, and the infantry enter and leave at the rear. This vehicle is not available in “Clash in the valley” (2001). The change affects only this one card of the 2000s, and the Cold War original is still usable. [US equipment handbook](https://asc.army.mil/docs/wsh2/2007-wsh.pdf#page=244) · [Vehicle identification guide](https://www.benning.army.mil/infantry/ARTB/RSLC/content/pdf/20240321%20Vehicle%20Identification%20Study%20Guide_Updated.pdf#page=46) · [Record of US deployment in Iraq](https://www.armyupress.army.mil/Portals/7/combat-studies-institute/csi-books/OnPointII.pdf#page=352)

- The [September–October 2001 issue](https://www.benning.army.mil/Armor/eARMOR/content/issues/2001/SEP_OCT/ArmorSeptemberOctober2001web.pdf#page=44) of the US Army's ARMOR magazine records the early fielding of the M1A2 SEP. The [Bradley entry in the US Army's ODIN](https://odin.t2com.army.mil/WEG/Asset/2653512fc2f2d3c71f23d1b4f54cb26f) distinguishes the M2A3 from the ODS SA, which lacks an independent thermal viewer for the commander. The M2A3 is handled with its ordinary armour fit, without the full set of reactive armour. The [US Army history for fiscal year 1989](https://history.army.mil/portals/143/Images/Publications/catalog/101-21.pdf#page=229) can be used to check the Avenger's wheeled carrier and eight ready-to-fire Stingers.
- The British [Challenger 2 page](https://www.army.mod.uk/learn-and-explore/equipment/combat-vehicles/challenger-2) gives a crew of four and the 120 mm L30A1 rifled gun. The page on the [Starstreak system](https://www.army.mod.uk/learn-and-explore/equipment/artillery-and-air-defence/starstreak-high-velocity-missile) gives eight ready-to-fire missiles for the vehicle version, with continuous tracking. The simulation combines the three darts into one hit, and uses the continuous-tracking check of anti-aircraft command guidance. This differs from the real beam-riding guidance.
- The [June–August 2010 issue of ARMOR](https://www.benning.army.mil/armor/eARMOR/content/issues/2010/JUN_AUG/ArmorJuneAugust2010web.pdf#page=49) mentions the T-90A, the purchase of thermal imaging equipment, and that the Russian army was still using old ammunition in large numbers. The T-90A here is a later batch with a thermal sight for the gunner. The older T-72B and T-80BV keep their original night vision and guns. The T-72B3, T-90M, newer long-rod rounds and active interception are not included.
- The [Type 96 entry in the US Army's ODIN](https://odin.t2com.army.mil/WEG/Asset/b5fb02473e4ecb7afe98d40264f66a3f) gives fielding in 1997, a 125 mm gun and an autoloader. The [96A entry](https://odin.t2com.army.mil/WEG/Asset/a294bc93731957f4fbdc3453631fe072) lists thermal imaging and wedge-shaped add-on armour as improvements, and the basic Type 96 in the game does not get these upgrades. The [US report of 2010 on Chinese military power](https://dod.defense.gov/Portals/1/Documents/pubs/2010_CMPR_Final.pdf#page=13) mentions the Type 99. The early configuration was chosen, without features of the later 99A. Both tanks use the same grade of 125 mm ammunition. The Type 95 follows the [US Army ODIN material on the self-propelled anti-aircraft gun](https://odin.t2com.army.mil/WEG/Asset/PGZ-95_%28Type_95%29_Chinese_25mm_Self-Propelled_Anti-Aircraft_Vehicle). Its four 25 mm guns have their own ammunition types and do not borrow 30 mm rounds.

## Limits of the game model

The sources can confirm fielding, shape, calibre and some equipment. There are no public tests under equal conditions for the protection equivalent of each face of a vehicle, core details, fire-control error, cross-country speed and so on. These values in the scripts are all simulation parameters estimated from the existing ammunition types and equipment grades of the game. Each of the four nations has only one typical configuration, and no factor is added or taken away by nationality. Advertised data was not used directly as measured results, and no win rate was set for any side.

- Front, side and rear protection are entered separately, and kinetic and shaped-charge rounds go through the two existing protection checks. The game uses zones to simplify hull, turret, running gear and internal structure, and cannot reproduce every small piece of composite armour on a real hull. The add-on modules shown on the new vehicles are not worked out one by one. The nominal penetration of a main gun differs from the collision results of projectiles in the game.
- The Tunguska and Type 95 use only their guns for air defence. The Stormer and Avenger use vehicle-mounted anti-aircraft missiles and follow the common rules for ready-to-fire missiles and resupply when halted. Shared command systems, electronic suppression and automatic interception are not simulated separately.
- This era has 10 more baked vehicle models, including the M1126 with its own hull and remote weapon station. The M1A2 SEP, M2A3 and Challenger 2 gain sights, attachments and side skirts. The T-90A and the two Chinese tanks borrow an existing chassis with six pairs of road wheels, and differ in turret, sights, armour and paint. The Avenger has a redrawn body and launcher. The Stormer and Type 95 keep similar tracked chassis with new upper works. The shapes are meant for recognition on the battlefield. Hull proportions, running gear, internal layout and paint are simplified.

## Checks

`Add-ModernVehicles` is called by `tools/modern/build.ps1`, reads the baseline of the older version and generates vehicle and weapon data. Model packs already generated come with the project. To rebuild them, use PowerShell 7.5 or later and run the two lines below in the repository root. This rebuilds the variant vehicle models of this era and of the 2020s. `-Destination` can point to an existing empty directory for comparison.

```powershell
. ./tools/modern/vehicles.ps1
Write-ModernVehiclePacks
```

The original nine models were unpacked one by one to check index ranges and part references, and every file baked a second time was identical to the first. The new M1126 went through the same steps to inspect the mesh and mount points, and `vehtest cargo` was run. The nine-man motor rifle squad took 6.6 seconds to get in. After driving 150 m, all of them got out through the rear door in 3.4 seconds. The start parameters for a fixed camera on the original nine variant vehicles are below. In PowerShell, each parameter that contains commas must be wrapped in single quotes.

```text
dev=RigDrive map=m000 q=2 nomen=1 act=m1sep/us8:stop,ch2/gb8:stop,t90a/ru8:stop,ztz99/cn8:stop,m2a3/us8:stop,ztz96/cn8:stop,strmr/gb8:stop,aveng/us8:stop,pgz95/cn8:stop cols=3 h=.61 at=4 gap=10 cam=0,20,22 look=0,1,-8
```
