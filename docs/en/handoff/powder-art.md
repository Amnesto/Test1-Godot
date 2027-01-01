# Unit models of the seven nations and retest of unit selection

English version of [docs/handoff/powder-art.md](../../handoff/powder-art.md). If the two differ, the Chinese file is the current one.

The equipment and skeletons are those of the [land unit lists](powder.md). The seven nations have 54 purchasable unit cards and 7 general unit types, and every model has six levels of mesh. The boarding troops in the [naval battles](powder-sea.md) use the same models. When the levels are simplified, headgear, outline, weapons and the rider’s posture are kept as far as possible; close up there are added trimmings, helmet plates, feather shafts and folds of cloth. Coat colours, helmet ornaments, unit numbers and the look of the guns involve choices made for the game. They are fixed per unit type and do not change from battle to battle.

## What changed

- **Poland–Lithuania**. The winged hussars have steel helmets with nose guards, segmented neck guards and a single wing. The helmet follows [a Polish helmet in the Metropolitan Museum of Art](https://www.metmuseum.org/art/collection/search/27090). The single wing comes from what the [history of the cavalry by the National Bank of Poland](https://nbp.pl/wp-content/uploads/2022/11/2009_01___husarz_XVII_wiek_en.pdf#page=2) says about ornament in battle. In the game everyone wears the wing so that the unit is easy to recognise. The lance is 4.8 m long overall, 3.95 m ahead of the grip and 0.85 m behind it, after the [lance in the Polish Army Museum](https://muzeumwp.pl/mwpedia/kopia-husarska-z-xvii-wieku/). Changing to an unarmoured mount also replaced the horse mesh, the saddlery, and the base colour and normals of the right half of the atlas; the rider’s skeleton is unchanged.
- **Ming and Qing**. The late Ming keeps its padded coats, rattan shields and cavalry equipment, and its firearm troops wear wide-brimmed iron hats. The armoured troops of the Later Jin and early Qing now have helmets with neck guards and shoulder guards that move with the upper arm. Their livery coats, armour studs and flag colours were adjusted, and firearm troops and gunners wear light dress. The forms follow the [Palace Museum’s study of early Qing arms](https://www.dpm.org.cn/Uploads/File/2020/03/26/u5e7c1fae7a18e.pdf). In unit selection they are still filed under “Qing dynasty”; the Sarhu historical battle shows “Later Jin Eight Banners”.
- **Russia and Spain**. Russian infantry wear green coats with red facings, and grenadiers tall caps. Spanish infantry wear light-coloured coats, grenadiers black fur caps and the Guards blue coats. The models derive from the tricorne, cuirass, dragoon and gunner skeletons of the Seven Years’ War period. The look follows the [plates of Russian infantry uniforms](https://www.kronoskaf.com/syw/index.php?title=Uglitskiy_Infantry) and the [plates of Spanish uniforms of 1762](https://lossoldaditosdeplomo.com/wp-content/uploads/2021/07/SOLDADOS-DE-ESPAN%CC%83A-JOSE-MARIA-BUENO_compressed.pdf#page=89).
- **Ottoman Empire**. The Janissaries keep their white caps with a hanging flap and now have flintlocks. The New Army has blue soft caps, red coats and trousers, and flintlocks with bayonets, after the early organisation in [Shaw’s study of Selim III’s New Army](https://psi424.cankaya.edu.tr/uploads/files/Shaw%2C%20The%20Nizam-i%20Cedid%20Army%20under%20Sultan%20Selim%20III%2C%201789-1807%20%281965-1966%29.pdf#page=13). The Albanian skirmishers gained pleated kilts, after a [drawing of a man with a gun in Royal Museums Greenwich](https://www.rmg.co.uk/collections/objects/rmgc-object-133458).
- **India**. The Maratha allied army at the [Battle of Assaye](https://collection.nam.ac.uk/detail.php?acc=1971-02-33-550-3) is taken as representative. The European-drilled infantry and grenadiers use flintlocks with bayonets, and local musketeers use matchlocks. Cavalry, gunners and infantry wear turbans of several layers whose colours change with the unit type. No single uniform stands for all the armies of South Asia.

Wings, shoulder guards, turbans and kilts are driven by the existing bones, without their own cloth dynamics or colliders. Ornaments may clip in places during sharp turns, when riding and when falling. Gunners appear in their own army’s dress; the guns, ammunition and horse teams come from a gun of the same type named in the unit list.

## Results in the running game

The exported Windows version was run through the land and naval battles of all three eras. Each nation was picked and every unit card was bought. The map was changed and the historical sides were selected, and the run then went from the unit selection screen into deployment and battle. On the first run of the Napoleonic Wars, the development version once failed to select the Egyptian Mamluks; a separate retest and the final exported version both selected them. The cause of the occasional missed click was not found. The seven nations’ models, the side view of the winged hussars and the Albanian skirmishers on the march were also checked in a display scene.

## Rebuilding and checks

Run from the repository root. The unit models use only models already in the project and the .NET and Godot on this machine.

```powershell
foreach ($era in 'tyw','syw','nap') { & ./tools/gp/models.ps1 -GodotPath $GODOT -Only $era }
dotnet build bench/Bench.csproj -c Release
dotnet bench/bin/Release/net10.0/Bench.dll medievalarttest powder
```

This reads back all 61 unit types and 366 levels of mesh, and checks the action groups, bones, indices, single wing, long lance and the presence or absence of bayonets. Gunners without a ramrod use the first 22 bones of the general infantry actions.

Add the parameters below after the game argument separator `--`. For the checks of unit and fleet selection, change `scene` to `tyw`, `syw` and `nap` in turn; the screenshot directory must be writable. The four fleets of Trafalgar are checked separately with `scene=traf`. (新奥尔良 is the map New Orleans.)

```text
dev=UiTest scene=tyw real noback out=shots
dev=SeaUiTest scene=tyw real noback out=shots
dev=TroopScene play=row map=新奥尔良 at=-100,0 gap=200 ks=pl_hus yaw=0.1 seq=0.5@-3.8,2.85,2.1@0,1.94,0 out=shots/hussar
```
