# Land vehicles, aircraft and gun teams of France and Iraq

English version of [docs/handoff/modern-extra-vehicles.md](../../handoff/modern-extra-vehicles.md). If the two differ, the Chinese file is the current one.

The [modelling tools](../../../tools/modern/extra) generate 34 separate `.prc` packs from existing parts and new geometry. For the sizes of the French vehicles see the [shape parameters](../../../tools/modern/extra/vehicle-spec.json). Length is that of the hull, and the gun barrel is counted separately. Aircraft length and main wingspan are used for fixed-wing aircraft. For helicopters, fuselage length and main rotor diameter are recorded. Weapons, armour, crew and ammunition of each vehicle are still managed by the land army lists.

## Choices of shape

| Army list | Vehicle packs | What to recognise on screen |
|---|---|---|
| vf France | amx13, amxvci, aml90, amx30 | The AMX-13's oscillating turret at the rear and two loading drums, the VCI's rear door and machine-gun mount, the AML's four-wheeled chassis, the AMX-30's cast turret and large searchlight |
| zf France | vab, amx10p, amx10rc, amx30b2, amxdca | The VAB's double windscreen and side windows, the 10P's infantry compartment, the 10RC's three-axle chassis, the B2's sight box and coaxial gun, the DCA's twin barrels and radar antenna |
| uf France | leclerc, and also vab, amx10p, amx10rc carried over | Six pairs of road wheels, side modules on the turret, rear ammunition compartment, thermal sleeve and independent sight |
| zi, uq Iraq | t55iq, t62iq, t69iq, t72m1, b60iq, bmp1iq, bmp2iq, z4iq | Running gear and broken tracks kept from the older models, now with sand-coloured hulls, earth-coloured patches and strapped bundles on the rear deck. The star emblem of the Type 69-II source model is removed. Both periods choose from this group |

The French tracked vehicles reuse the running gear of the FV432 with five pairs of wheels, or that of the Challenger 2 with six pairs. The wheeled vehicles reuse the single-wheel mesh of the Saladin. Hull, turret, track width, axles and weapons are assembled separately. The AMX-13 shows the shape of an oscillating turret, but in the game the gun mount still works with a turret that turns horizontally and a barrel that elevates separately. The Iraqi export T-72M1 is approximated with the cast turret of the existing T-72. Colours follow typical battlefield paint and were not matched to individual vehicle numbers.

Hulls can be checked against the [AMX-13](https://old.weaponsystems.net/weaponsystem/CC02%20-%20AMX-13.html), [VCI](https://www.chars-francais.net/index.php/engins-blindes/engins-divers?catid=33&id=1983%3A1967-amx-13-vci&view=article), [AML 90](https://www.arquus-defense.com/fr/panhard-aml-90), [AMX-13 DCA](https://weaponsystems.net/system/61-EE03%20-%20AMX-13%20DCA) and [AMX-10P outline drawings](https://20thcenturyplatoons.com/manuals/AMX10PEurosatory/AMX10.pdf). The French armoured forces association provides material on the [AMX-30 B2](https://www.unabcc.org/app/download/8279529/AMX%2B30%2BB2%2BFiche%2BTechnique.pdf), [10RC](https://www.unabcc.org/app/download/8279511/AMX%2B10RC%2BFiche%2BTechnique.pdf) and [Leclerc](https://www.unabcc.org/app/download/31421485/LECLERC.pdf).

## Aircraft and roundels

- `mir3`, `mir2k` and `mir2kd` have delta wings without a horizontal tail, and the 2000D is changed to a tandem two-seater. The different loads of the Mirage III share one airframe. `mirf1` and `mirf1iq` have a high wing and a horizontal tail instead. `jag` has two nozzles, rectangular air intakes and a rangefinder window in the nose. Intact and damaged airframes are generated from the same set of cross-sections, and the left wing, right wing and tail can come off separately. [Mirage IIIE](https://aatlse.org/fr/appareils/mirage-iiie/), [Mirage F1](https://www.dassault-aviation.com/fr/defense/soutien-militaire/avions-soutenus/mirage-f1/), [Mirage 2000](https://www.dassault-aviation.com/fr/defense/soutien-militaire/avions-soutenus/mirage-2000/), [2000D](https://www.defense.gouv.fr/sites/default/files/ministere-armees/Fiche%20LPM%20-%20Mirage%202000D.pdf), [Jaguar](https://www.escadrilles.org/avions/aeronefs-3/jaguar/)
- `alou3` and `puma` have their own fuselages, cabin windows, main and tail rotors and wheeled undercarriage. `gazhot` uses the existing SA 342, with the original Chinese insignia changed to the French roundel and sighting parts added. The undercarriage is shown as fixed. [Alouette III airworthiness document](https://www.aviation.govt.nz/assets/aircraft/type-acceptance-reports/Aerospatiale_SE_3160.pdf#page=5), [Puma at the French army aviation museum](https://www.museehelico-alat.com/index.php/visite-virtuelle/puma-sa-330-ba), [French Army Gazelle](https://www.terre.defense.gouv.fr/alat/nos-helicopteres/gazelle)
- `mi8iq`, `mi24iq`, `m21iq` and `su25iq` repaint the existing Soviet airframes and keep the doors, landing gear or broken wings. Iraqi aircraft use the [red ج and white dot inside a green triangle](https://commons.wikimedia.org/wiki/File%3ARoundel_of_Iraq.svg), drawn approximately by number 102 in [rig.gdshaderinc](../../../shaders/rig.gdshaderinc). The aircraft cards for 2003 show equipment held in stock. They are not evidence that it actually flew missions.
- The `rack` of the new airframes with wings is used both to generate the left and right bomb racks and for the [display position in battle](../../../src/View/Rig/Air.cs). Other aircraft still read the original shared table. Firing, ammunition use and destruction are still handled by the original simulation.

## Crew-served weapons

`gun_vf_aa52` has a new receiver, carrying handle and ammunition box, on the original machine-gun mount. `gun_vf_105` adds a gun shield and a front support arm to show the [tripod howitzer Model 1950](https://artillerie.musee-armee.fr/comprendre-artillerie/artillerie-campagne/obusier-105-mm-modele-1950-tf-105-tf-50-1). `gun_zf_trf` adds an auxiliary power unit, a control panel, a loading mechanism and a muzzle brake. The models keep the trunnion and muzzle distances of their source models, so that they work with the gun crew actions. The [upper limits of the mounts](../../../sim/Squad/Squad.GunElevation.cs) are set to [70° for the 105 mm gun](https://www.irsem.fr/storage/file_manager_files/2025/03/ouvrage-tauzin-tome-9-armenent-gros-calibre.pdf#page=177) and [66° for the TRF1](https://weaponsystems.net/system/727-155mm%20TR-F1) respectively.

## Checks

Run in the repository root under PowerShell 7. The model packs come with the project, and by default the script only reads and checks them. After changing an army list, first write `data/db/game.json`, then rebuild with `-Write`. Add `-Group fr`, `iq`, `air` or `guns` to handle one group, or use `-Out` to name an existing empty directory.

```powershell
& ./tools/modern/extra/vehicles.ps1
dotnet build bench/Bench.csproj -c Release --no-restore
dotnet bench/bin/Release/net10.0/Bench.dll howitzertest
```

The [mesh check](../../../tools/modern/extra/ExtraCheck.cs) covers pack names, parts, vertices, normals, bounding boxes and old national insignia. It verifies the wheel count, turret axis, elevation mount and both muzzle levels of the new vehicles, and the part tables, main and tail rotor radii, broken wings, and number and position of racks of the aircraft. In the first isolated rebuild of the 34 packs, every SHA-256 matched the finished files. Of the five display levels at run time, the last three are still simplified automatically by the original view.
