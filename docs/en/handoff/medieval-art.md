# Unit models and interface for the six medieval nations

English version of [docs/handoff/medieval-art.md](../../handoff/medieval-art.md). If the two differ, the Chinese file is the current one.

The model generator reads `tools/em/spec.json`, `tools/hm/spec.json` and `tools/lm/spec.json`. The armies have 34 purchasable units and 6 mounted generals. Each unit type has six levels of mesh in `data/units` and `data/fine`. As elsewhere in the game, equipment is fixed per unit type; colours and ornament are there to tell units apart on the battlefield. For the source unit types, equipment sets and historical battles see the [land record](medieval.md); for the fleets and flags see the [naval record](medieval-sea.md).

| Army | How to recognise it on the battlefield |
|---|---|
| Byzantium | Purple-red robes and kite shields with a gold cross. The spearmen use the spear-bearing skeleton, and their short-sleeved mail has gained base colour and normals. The Varangian Guard has mail and long axes. The cataphracts now use the lance-bearing model with horse armour. |
| Göktürks | Blue robes, and round shields with a light lozenge pattern. Foot archers in felt caps are kept distinct from horse archers in iron helmets. The mounted general has a fur helmet rim. |
| Jurchen Jin | Ochre foot formations with dark long shields. The Jurchen horse archers have metal helmets. The Iron Pagoda cavalry has dark lamellar armour and face protection for the horses. |
| Kamakura Japan | Changed to layered neck guards, turned-back helmet flaps (fukigaeshi) and large shoulder guards (o-sode). The back banners, horo capes and lacquered face masks of the later Japanese models were removed. The naginata and the foot archers’ yumi are kept. |
| Timurid Empire | Blue-green cavalry with round shields in a flower pattern. The guards and heavy cavalry have light-coloured cloth wound round their helmets. |
| Venice | Red and gold coats with the winged lion. The general’s horse cloth has gold vertical bands and lozenges, and the cavalry has red and white helmet ornaments. |

## Sources and choices

The outline of the Byzantine cataphracts follows a [study of arms production in the Middle Byzantine period](https://digitalcollections.trentu.ca/_flysystem/fedora/2022-04/How_to_Forge_an_Empire_Arms_Production_in_the_Middle_Byzantine_Period.pdf#page=90). The helmet brims, neck guards, shoulder plates and lacing of the Kamakura armour follow the [Metropolitan Museum of Art’s exhibition of Japanese armour](https://www.metmuseum.org/exhibitions/listings/2009/art-of-the-samurai/photo-gallery). The Venetian coat design comes from the [Museo Correr’s notes on the winged lion of St Mark](https://correr.visitmuve.it/wp-content/uploads/2013/09/VENEZIA-E-IL-MARE.pdf#page=29). Each era spans several generations, so patterns, helmet plumes, robe colours and exact combinations all involve artistic choices.

The samurai horse archers use the Japanese rider and saddlery, plus an asymmetric yumi of about 2.15 m taken from the foot archers. The grip is on bone 19. The arrow nock was rebound from bone 22 of the foot archery rig to bone 45 of the mounted archery rig, and the string moves with the drawing hand. The existing mounted archery, riding and dismounted melee animations are shared. The lamellar armour, bowstrings and shoulder plates have no colliders of their own and may clip in places when moving. At a distance, cloth folds, lacing and ornaments are simplified step by step.

## Retesting

Run from the repository root. `$GODOT` points to the local Godot 4.8 .NET console program.

```powershell
foreach ($era in 'em','hm','lm') { & ./tools/gp/models.ps1 -GodotPath $GODOT -Only $era }
dotnet build bench/Bench.csproj -c Release --no-restore
dotnet bench/bin/Release/net10.0/Bench.dll medievalarttest
```

`medievalarttest` checks all meshes, indices, action groups, bone counts, bow limbs and arrow nocks of the forty models. For the Godot tests, pass the following after `--` in the game arguments. Change `scene` to `em`, `hm` and `lm` in turn, and use an existing writable directory for `out`. (新奥尔良 is the map New Orleans.)

```text
dev=UiTest scene=hm real noback out=shots
dev=SeaUiTest scene=hm real noback out=shots
dev=TroopScene play=row map=新奥尔良 at=-100,0 gap=200 ks=hk_ha,hk_ha,hk_ha clip=aim spacing=1.62 yaw=-.3 seq=.5@3.2,2.55,4.65@0,1.75,0 out=shots/archers
```

The graphical interface was run for all three eras. The units on offer were checked nation by nation, every card of the six nations was bought, sides were swapped for each historical battle, and the run then went from unit selection into deployment and battle. The naval check covered the four new fleets, the two land-only armies and automatic fleet selection on the charts. The unit model scene was used to check the front and back of every new unit type, the bow-holding position of the horse archers and the look of the generals. The ship model scene was also used to check the distant views of the Arleigh Burke Flight I of both eras and representative ships of the four fleets.
