# French and Iraqi naval battles from the Cold War to the 2000s

English version of [docs/handoff/naval-extra.md](../../handoff/naval-extra.md). If the two differ, the Chinese file is the current one.

Five fleets to choose from, nine ship packages, six aircraft packages and three new hypothetical charts. The extra files are in `tools/sea/extra/`. Play is based on representative configurations of each period. Numbers, costs, sensor performance, missile reliability, simplified armour and air group composition are all game estimates. Existing chart numbers and historical sides are kept.

| Period | Side | Ship types | Air group |
| --- | --- | --- | --- |
| c6 | vf France | vf_cle Clemenceau class, vf_sur Surcouf-class leader | F-8E(FN) intercepts, Étendard IV M bombs |
| c8 | zf France | zf_cle late Clemenceau class, zf_geo Georges Leygues class | F-8E(FN) with Magic II, Super Étendard with bombs or one AM39, the frigate carries an ASW Lynx |
| c8 | zi Iraq | zi_osa Osa II class, zi_pb PB-90 | No shipborne aircraft |
| m0 | uf France | uf_cdg Charles de Gaulle, uf_laf La Fayette class | Early Rafale M F1 for air superiority, Super Étendard Modernisé with bombs or AM39 |
| m0 | uq Iraq | uq_pb PB-90 | No shipborne aircraft or missiles |

## History and the limits of the hypothetical battles

- `c6_8` Off Corsica, 1968, France against the Soviet Union. The two fleets meet in an imagined encounter. On older charts set before 1965, automatic fleet selection does not bring Clemenceau-class carriers with Crusaders. The three T 47 leaders are shown after the enlargement of their bridges, keeping three twin 127 mm guns, two twin 57 mm guns and two triple torpedo tube mounts. Kersaint and the others converted into air-defence ships are not listed here as gun ships any more. [T 47 conversions and pennant numbers](https://www.seaforces.org/marint/French-Navy/Destroyer-Frigate/Surcouf-class.htm) and [French naval Crusaders](https://www.ffaa.net/aircraft/crusader/crusader_fr.htm).
- `c8_10` Gulf escort route, 1987, France against Iraq. France’s despatch of a carrier to the Indian Ocean is covered by [a study of that year’s escort operation](https://www.persee.fr/doc/rharm_0035-3299_1995_num_201_4_4503). That French ships and an Iraqi boat squadron meet and open fire by mistake is imagined here, and no claim is made that the two sides ever fought this battle. Both versions of the Clemenceau class have two lifts and two steam catapults. The later one replaces four guns with two Naval Crotale launchers and is issued automatically only on charts set in 1987 or later. The fleet roster is shared by the class in its representative state; the real refit dates of the sister ships differ. [Carrier weapons and aviation facilities](https://www.ffaa.net/ships/aircraft-carrier/clemenceau/characteristics.htm), [Dassault Étendard](https://www.dassault-aviation.com/fr/passion/avions/dassault-militaires/etendard/), [Super Étendard](https://www.dassault-aviation.com/fr/passion/avions/dassault-militaires/super-etendard/), [F70 ASW frigate](https://naval-encyclopedia.com/cold-war/france/georges-leygues-class.php), [French Lynx](https://www.ffaa.net/helicopters/lynx/caracteristiques.htm).
- `m0_6` Mouth of Khor Abdullah, 2003, France against Iraq. [The French government opposed the use of force at the time](https://www.elysee.fr/jacques-chirac/2003/03/18/declaration-de-m-jacques-chirac-president-de-la-republique-sur-lultimatum-americain-adresse-a-lirak-le-17-mars-paris-le-18-mars-2003) and did not take part in the war against Iraq; this chart only plays out a night meeting between frigates and inshore patrol boats. Both sides keep the 2003 limits on automatic fleet selection, and Charles de Gaulle is left out. Other charts and free ship selection can still use the carrier. The difference in strength is stressed: four patrol boats facing several frigates head-on will have a hard time. [Service history of Charles de Gaulle](https://ffaa.net/ships/aircraft-carrier/charles-de-gaulle/historique2.htm), [flight deck](https://www.ffaa.net/ships/aircraft-carrier/charles-de-gaulle/caracteristiques.htm), [Rafale M](https://www.ffaa.net/aircraft/rafale/rafale_fr.htm), [La Fayette class](https://www.seaforces.org/marint/French-Navy/Frigate-Corvette/La-Fayette-class.htm).
- The [Iraq country study](https://www.marines.mil/Portals/1/Publications/Iraq%20Study_3.pdf#page=46) and [US Navy history](https://www.history.navy.mil/content/history/nhhc/about-us/leadership/directors-corner/h-grams/h-gram-058/h-058-1.html) record Iraq’s Osa class and patrol boats. The missile boats use the hull of the same Soviet type, and all boat names are numbers made up for the hypothetical battle. The PB-90 is assembled with its own lattice mast, wheelhouse, 40 mm bow gun and quadruple 20 mm stern gun. The records of hull size and speed in the [page on the Yugoslav-built patrol boats](https://www.navypedia.org/ships/iraq/iraq_cg_221.htm) and on [page 320 of the US Marine Corps handbook](https://upload.wikimedia.org/wikipedia/commons/1/14/Marines%2C_Iraq_Country_Handbook.pdf#page=320) differ. The handbook’s 90 feet and 25 kn are used here, the draught at the keel is an estimate, and rockets, man-portable missiles and mines of unclear status are left out. The handbook lists two boats and the [US Coast Guard’s war history](https://media.defense.gov/2017/Jul/02/2001772360/-1/-1/0/USCGINOIF.PDF#page=14) describes four, so the group limit is four. For 2003, no shore-based anti-ship missiles, embargoed Italian-built warships or new post-war ships were moved to the patrol boats’ side.
- The terrain of the new charts was drawn to suit the scene; no surveyed charts were used. The air groups keep three fixed-wing roles, fighter, bombing and anti-ship; no early-warning aircraft or complete historical air wings were added. The shapes of missiles, some shells, sensors and torpedoes are approximated from similar equipment in the game. The carrier and the destroyers and frigates each define their own flight deck, bridge, lifts, masts, and funnels or exhausts; turrets and radars use the project’s existing parts.

## Carrier aircraft, flags and deck crew

- `jets.mjs` uses the local modelling tools to draw five jet types. The Crusader has a chin intake and a high wing, the Étendard family has side intakes and different noses, and the Rafale has canards, a delta wing and twin tail nozzles. All carrier aircraft keep their landing gear and tail hook. The Rafale does not fold its wings; the other four fold their outer wings when parked. `lynxf` keeps the Lynx airframe with French Navy lettering and the anchor badge. Badge number 103 is handled separately by `shaders/rig.gdshaderinc`; the original mesh of the older British Lynx has the same hash before and after baking.
- The five land flags are in `shaders/flags.prc`, and when packing, the 109 existing flag images were compared one by one. The French navy keeps `frC`. Iraq uses three green stars and red, white and black stripes, with Arabic lettering between the stars in 2003 and the lettering turned on the back. The lettering is simplified with a system font. [Page 11 of the Iraq handbook](https://upload.wikimedia.org/wikipedia/commons/1/14/Marines%2C_Iraq_Country_Handbook.pdf#page=11).
- `src/View/Sea/Ships/Crew.cs` assigns nation and period to the sailor and officer models. The Cold War and modern periods are split, and modern navies have explicit mappings too. Both periods keep the existing deck stations and actions. The models are maintained by the general unit model generator.

## Rebuilding and verification

Run from the Godot project root. If the m0 base fleets are baked again from scratch, run this set of extra scripts last, to restore the added fleets and charts. Node uses the local modelling code already in the project; making the flags needs System.Drawing and Arial on Windows. The data directories may be affected by this machine’s exclude list, so take care to check for new packages.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore -o shots/inspect/navextra/bin
$bench = 'shots/inspect/navextra/bin/Bench.dll'
node tools/sea/extra/build.mjs shots/inspect/navextra/raw
dotnet $bench seahullbake shots/inspect/navextra/raw q=9 par=5
node tools/sea/bake/air.mjs shots/inspect/navextra/air f8fn etd4 sue sem rafm lynxf
dotnet $bench seahullbake shots/inspect/navextra/air air q=9 par=5
& .\tools\sea\extra\flags.ps1 -Bench $bench
dotnet $bench seaextra
dotnet $bench seadatatest
dotnet $bench seam0test
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench seahulltest
dotnet $bench seaairtest spec carrier maps
```

The ship packages `vf_cle vf_sur zf_cle zf_geo zi_osa zi_pb uf_cdg uf_laf uq_pb` are in `data/sea/ship/`, 1,250,077 bytes in total, and the finest level has 238,721 raw triangles altogether. The aircraft packages are in `data/sea/air/`, 742,302 bytes in total. The two flags are `data/sea/tex/ziE.png` and `uqE.png`.

## Measured results

`seaextra` checks side swapping and three starting distances on each of the three charts, then runs each to a result at ten minutes with seed 47. Remaining strength of the two sides was 0.72 and 0.90 off Corsica, 0.98 and 0.41 on the Gulf escort route, and 0.63 and 0.00 at the mouth of Khor Abdullah. Three pairs of carriers of the same type faced each other for 600 seconds, with deck positions and the total number of aircraft checked at every step; the two sides launched 12/13, 10/10 and 14/14 aircraft. These are only results under fixed conditions.

The 9 JSON tables were generated twice, and the hashes matched. The dedicated tests seaextra and seam0test passed. The dedicated naval air test seaairtest spec carrier maps passed 232 checks. In it, the three generations of French carrier had 16, 16 and 24 usable parking places, and launching and recovery were measured on all three. 119,595 checks in seadatatest, 160,212 in seauitexttest, 391,009 in seahulltest and 37,779 in seatest passed. When several regressions ran in parallel, the eight-sided stress item of seatest once took 3.46 ms, over the 3 ms limit; the full retest on its own took 1.267 ms, and the limit was not changed. The check for overlapping hull faces at four detail levels keeps its old sample and the Arleigh Burke Flight I of both eras, and also covers all 9 ships of this round.
