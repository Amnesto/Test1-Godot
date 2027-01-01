# Modern land infantry and artillery

English version of [docs/handoff/modern-infantry.md](../../handoff/modern-infantry.md). If the two differ, the Chinese file is the current one.

`tools/modern/ground.ps1` handles infantry, command teams, crew-served weapons and towed guns. The four nations of 2001–2010 have 40 unit cards in all, and the six nations of 2020–2026 have 68. In addition each nation has one command team in each era. Squads are equipped for their tasks in the game. Public sources are used to confirm weapons, service dates and organisation. They cannot be used to work out the issue rate in particular units, hit probability in combat or a fixed win rate.

## Two US units

- The Rangers of the 2000s, `ua_ran`, are equipped for an assault task late in the decade. Six of the ten men have M4A1s with suppressors, and two of those carry the M203. There are also one Mk 12, two M249s and one M240B. They wear camouflage combat dress with helmets, goggles pushed up, headsets, plate carriers and ammunition pouches. Based on the [Army record of M4 issue](https://www.army.mil/article-amp/2471/army_positionm4_carbine_is_soldiers_battlefield_weapon_of_choice), the [suppressor item in the 2008–2009 fiscal year weapons budget](https://www.asafm.army.mil/Portals/72/Documents/BudgetMaterial/20082009/gta/ga-wtcv.pdf#page=102) and [Army material on the combat helmet](https://www.army.mil/article/32850/advanced_army_combat_helmet). Suppressors on all the rifles of the squad are a choice made for this game, and should not be taken as standard issue for the whole period.
- The Marines, `ua_mar`, have a squad leader and three four-man fire teams, with M16A4s, one Mk 12, three M249s and three M203s. They wear woodland digital camouflage, brown load-carrying gear and combat helmets. See the [rifle squad manual](https://www.marines.mil/Portals/1/Publications/MCWP%203-11.2%20Marine%20Rifle%20Squad.pdf#page=17) and [2010 equipment material](https://www.marines.mil/Portals/1/Publications/U.S.%20Marine%20Corps%20Concepts%20and%20Programs%202010_2.pdf#page=78).
- `ya_ran` of the 2020s changes to folded-up binocular night-vision goggles and suppressed M4A1s with new ammunition. `ya_mar` uses the M27 with a suppressor, and the squad keeps three teams and standalone grenade launchers. Staying at thirteen men is a game choice that makes the firepower of the two generations easier to compare. The Marine Corps has changed its organisation several times. See the [announcement of changes to organisation](https://www.marines.mil/News/Press-Releases/Press-Release-Display/Article/1516580/marines-announce-changes-to-ground-combat-element-aimed-at-improving-lethality/) and the [announcement of suppressor fielding](https://www.marines.mil/News/News-Display/Article/2459549/marine-corps-begins-widespread-fielding-of-suppressors/).
- Sound and muzzle flash of rifles and machine guns depend on the man actually holding the weapon. The suppressed version has separate near and far sound sources, lower volume and small puffs of smoke, and keeps the sound of passing bullets. A rifle with an M203 keeps the grenade effects when it fires a grenade. Machine guns without suppressors in the same squad still flash. The squad as a whole gets no extra concealment bonus.

## US marksmen and two-man sniper teams

`tools/modern/us-infantry.ps1` places one marksman in the original squad. The Rangers and Marines of the 2000s use the Mk 12. In the 2020s these two squads and `ya_ng`, of the 101st Airborne Division (Air Assault), use the M110. The five squads keep their numbers, and each keeps two single-use M72A3s. The two-man sniper team has the M82A1 and the M107 in the two eras respectively, and the spotter keeps a carbine. The anti-materiel rifles use the existing physics of the .50 armour-piercing round. Whether it penetrates depends on the point of impact and the protection.

## The nations of the 2020s

The table below includes the six FPV cards added by `tools/modern/fpv.ps1`. For the number of drones carried and the time to change drones see [Modern land warfare and retests](modern20.md).

| Unit key prefix | Cards | Main differences and sources |
| --- | ---: | --- |
| United States `ya_` | 13 | Regular squads use the M4A1 and M249, based on [M855A1 fielding](https://www.army.mil/article/41283/army_begins_shipping_improved_5_56mm_cartridge). The air assault squad `ya_ng` is separate and has the M7 and M250, treated as re-equipped late in this era. See the [101st trials](https://www.army.mil/article-amp/280826/101st_airborne_division_test_next_generation_squad_weapons) and the [Army type classification announcement](https://www.army.mil/article/285678/project_manager_soldier_lethality_announces_type_classification_approval_for_next_generation_squad_weapons_ngsw). There are also the M110 and the [M777A2](https://www.cpeae.army.mil/Project-Offices/PM-CAS/Organizations/Tactical-Artillery-Systems/Products/M777A2/). |
| Britain `yb_` | 9 | The armoured infantry squad uses the [L85A3](https://www.gov.uk/government/news/british-armys-rifle-set-for-multi-million-pound-upgrade), [L129A1](https://soldier.army.mod.uk/media/ohohvvyw/soldier-apr-2010.pdf#page=65) and L7. The para squad carries two general-purpose machine guns. |
| Russia `yr_` | 11 | The [AK-12](https://odin.t2com.army.mil/WEG/Asset/d6ca9abe73ed0aa0e3439489f6286e51) and AK-74M are mixed. Airborne, motor rifle and mobilised squads keep different equipment. |
| China `yc_` | 12 | Chosen from the [Type 191 rifle](https://www.news.cn/mil/2023-12/18/c_1212316903.htm), its [marksman version](https://www.news.cn/mil/2022-12/08/c_1211707835.htm) and the [HN-6](https://odin.t2com.army.mil/WEG/Asset/544eb8e0598967e4c9f7bca2ceedbaba). The reserve squad keeps the Type 95. |
| Ukraine `yk_` | 12 | The mechanised and territorial defence squads keep the AK-74, AKM and other [Soviet-type weapons](https://asv.mil.gov.ua/sites/default/files/2026-12/zbroyarnya-2026-zbirnyk.pdf#page=157). There are also an assault squad with the [M4A1](https://www.armyrecognition.com/archives/archives-land-defense/land-defense-2022/m4a1-5-56mm-assault-rifles-donated-by-us-are-now-in-service-with-ukraine-army), and [foreign aid equipment](https://media.defense.gov/2024/Oct/21/2003567968/-1/-1/0/UKRAINE-FACT-SHEET-PDA-68.PDF#page=1) such as the Javelin, Stinger and M777. |
| Iran `yp_` | 11 | Uses two rifles, the [G3 and KL-7.62](https://www.salw.lv/materials/catalogues/en/1.machine-guns-automatic-and-semiauto.pdf#page=252), together with the [MG3, RPG-7](https://salw-guide.bicc.de/pdf/countries/108/iran.std.en.pdf#page=2), [Toophan](https://odin.t2com.army.mil/WEG/Asset/Toophan_), [Misagh-2](https://www.smallarmssurvey.org/sites/default/files/resources/SAS-SANA-Report-2024-MANPADS-MENA-region-EN.pdf#page=43), D-30 and 107 mm rocket launcher. |

## Choices made

- Night-vision grades, plate coverage, ammunition factors and prices follow the rules of the game. The protection of reserves varies with the unit type. Camouflage patterns are generated by program. The original skeletons, skins and weapon-handling actions are kept, so at very close range some fingers, stocks and equipment clip into each other. Separately carried grenade launchers are worked out with the squad's existing ammunition and actions.
- The M7 and M250 use separate approximate values for an ordinary 6.8 mm round. The Type 191 keeps the game values of two 5.8 mm rounds. The HN-6 and Misagh-2 are approximated by similar infrared guidance, and the Toophan uses the rules of the early TOW. No special penetration, resistance to jamming or certain kill was added from advertised values.
- Artillery range is compressed to fit the map scale. The M777 family reuses the M198 mount and the ordinary 155 mm howitzer shell. The MG3 and some tripods, mortars and anti-aircraft launch tubes reuse the shape and performance values of similar weapons.

## Elevation of towed howitzers

`Squad.GunElevation.cs` sets the maximum elevation for each mount, and the trunnion and muzzle length of the model decide the actual firing position. The M198 and the M777 family share an upper limit of 1,275 mils (about 71.72°), based on the [US Army M777A2 specification](https://www.cpeae.army.mil/Project-Offices/PM-CAS/Organizations/Tactical-Artillery-Systems/Products/M777A2/) and the [Army artillery manual](https://rdl.train.army.mil/catalog-ws/view/100.ATSC/4BA86079-56B8-42E9-8F79-C340F08A9D39-1457034137314/tc3_09x81.pdf#page=178). Other guns that share a model are approximated by gun type. The elevation limit applies to both the actual trajectory and the picture. The barrel moves gradually into position while loading, the firing event comes from the muzzle along the axis of the gun, and the barrel recoils separately.

At map scale, towed howitzers have their own reduced-range firing table. If the aim point is in direct view, the low trajectory is preferred. If something is in the way, a high trajectory within the limits of the mount is tried. Stored shell parameters and the mortar firing tables keep their original values. Flight times, elevations and impact points here are results inside the game.

`howitzertest` verifies the model coordinates and checks actual firing and landing. On the El Alamein map with seed 53, the M198 and M777A2 are at about 23.4° for 250 m. At 1,100 m they are at about 24.5° with a clear view and about 64.8° when blocked. The M252 mortar can still reach about 80.1° at 250 m. Check the two elevations with `dev=ModernShow k=ya_155 d=1100 x=-750 out=直视.png` (直视 = direct view) and `x=450`.

## Rebuilding and acceptance

The main table is generated by `tools/modern/build.ps1` on top of the original data. The baseline directory must meet the description at the start of the [table-building script](../../../tools/modern/build.ps1). The appearance files are generated in the project root with PowerShell 7.5+ and the .NET runtime required by the project.

```powershell
Add-Type -Path sim/Io/UnitFile.cs,sim/Io/Pak.cs,sim/Io/MeshCodec.cs,tools/modern/ArmBake.cs,tools/modern/TroopBake.cs
[ModernArmBake]::Run("$PWD/data/proc")
[ModernTroopBake]::Run("$PWD/data")
```

`arm_m0.prc` contains 20 weapons, each at three levels of detail. The soldier files are in `data/units` and `data/fine`, with six levels per set. Each directory must contain the `.u` files of `ua_ran`, `ua_mar`, `ya_ran`, `ya_mar`, `ya_rif`, `yb_rif`, `yr_rif`, `yc_rif`, `yk_rif` and `yp_rif`.

Start a Debug build with each of the following sets of parameters in turn. The first checks muzzles and suppressors, the second checks sound sources, and the third checks the appearance of the two generations of US troops. The number of close-range effects changes with the frame rate and the course of the firefight. (阿拉曼 = El Alamein.)

```text
dev=TipTest map=阿拉曼 kinds=ua_ran+ua_mar+ya_mar+ya_ran+ya_ng+ya_snp+yb_rif+ya_jav+yk_par+yk_rif|yc_hn6+yc_rec+yc_snp+yr_rif+yr_vdv+yr_igl+yc_rif+yr_snp+yp_rif+yp_rec d=135 t=0 secs=6
dev=SndTest clips=1
dev=TroopTest kinds=ua_ran,ua_mar,ya_ran,ya_mar n=4 gap=.74 clip=idle frame=1 cam=0,1.18,2.78 look=0,.99,0 yaw=0
```

One mixed regression run of the six nations covered 20 squads and 148 men. The muzzle position was checked 46,008 times, and all 3,451 visible flashes were within two centimetres of the muzzle on screen. None of the 21 bursts from suppressed weapons had an ordinary muzzle flash. The other 36 bursts should have flashed 137 times, and 137 were measured. The sound check passed 374 clips, and the measured intervals of the near-field suppressor sound in continuous fire were 85 and 72 milliseconds respectively. The muzzle position test only checks the attachment point on screen. The simulated trajectory is still worked out by the combat system.
