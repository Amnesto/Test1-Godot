# Naval warfare in City-States & Warring States

English version of [docs/handoff/gp-sea.md](../../handoff/gp-sea.md). If the two differ, the Chinese file is the current one.

The save keys of the original `gk` and its four ship types are kept, and the display name is now Athens. The six new factions add 24 ship types. With the original Macedon, Persia and Qin, `gp` has ten sides and 40 types. Warring States Chu and Qi use `gc` and `gq`. Spring and Autumn `cu` and `qi` are unchanged.

| Key | Fleet | Ship types | Play and sources |
|---|---|---:|---|
| gk | Athens | 4 | Fast ramming. Keeps its troop ship and the fire ship for free fleet selection |
| gs | Sparta | 4 | Peloponnesian allies, leaning towards boarding, with a heavily loaded ship and a scout ship |
| gt | Thebes | 3 | Triremes escort a troop ship. The rowers work together less well than the Athenians |
| gc | Chu | 5 | Great wings, ram boats and tower ships work together. Good at taking ships |
| gv | Wei | 4 | Hypothetical river-crossing fleet. Twin-hull barges carry troops and light boats escort them |
| gq | Qi | 4 | Hypothetical river-mouth fleet. Assault boats attack from both sides and great boats provide crossbow fire |
| gm | Mauryan Empire | 4 | Hypothetical river fleet: war boats, archer boats, troop ships and light boats |

Each type inherits its hull, collision compartments, armour material, rowers and speed from a similar type in the project. The new ship packs are repainted. Each fleet has its own skills and its own preference for boarding or ramming. The soldiers on board refer to land unit types of the same nation. The Mauryan Empire borrows early Mediterranean and West Asian wooden ship models and the `rw_lev` rowers. Ship names, identification flags, crew values and performance are game settings. Sparta, Thebes, Wei and the Mauryan Empire each have a new flag. Athens, Chu and Qi use existing designs.

## Sea maps and sources

* `gp_0` Salamis: Athens represents the Greek alliance. `gp_1` Arginusae is now fought by two separate fleets, Athens and Sparta; see [Xenophon, *Hellenica*, Book 1, chapter 6](https://scriptura.si/works/xenophon-hellenica/3/). `gp_2` Tyre keeps its original setting.
* `gp_3` Jiangguan is now Qin against Chu. The [Hunan Research Institute of Culture and History](https://css.hunan.gov.cn/css/tslm/hxws/wssy/201304/hxwhyj_10/201609/t20160905_3253466.html) describes Sima Cuo attacking Chu from Shu. A Chu force intercepting him at Jiangguan is this map’s own idea.
* `gp_4` Off Chios is based on the [chronology of Yale University’s ancient Greek history course](https://oyc.yale.edu/sites/default/files/files/13twilightofthepolis_1.pdf#page=4), which records Epaminondas leading a fleet into the Aegean. The map imagines Athens sending out ships to intercept it.
* `gp_5` Yellow River crossing assumes that the armies of Qi and Wei race to cross. The look of the boat fighting follows the [*bronze jian with scenes of battle on land and water*, China Social Sciences Net](https://www.cssn.cn/kgxc/kgxc_bwzc/202210/t20221031_5557323.shtml). Images on the vessel cannot establish the exact ship types of each state.
* `gp_6` Indus sandbanks is set against the [Indian expedition of Seleucus I](https://www.iranicaonline.org/articles/india-iv-relations/). According to [chapter 10 of Mookerji’s *Chandragupta Maurya and His Times*](https://indike.org/pramana/ins.polity.mookerji-1943.c13), information on the Mauryan navy is limited. The river battle is hypothetical. The opponent borrows the Macedonian fleet, and the default fleet excludes quadriremes and quinqueremes.

The last four maps have `drill=1`. The screen shows “Hypothetical”, and you can press “Use hypothetical sides”. The result is decided by the actual fighting.

## Generation and checks

Run from the repository root. To change ship types, fleets or sea maps, edit `tools/gp/sea.json` first. `bench/SeaGp.cs` writes the five JSON files and 24 ship packs. Repainting the four flags needs Windows, System.Drawing and the KaiTi font. The new ship packs and PNG files are ignored on this machine by `.git/info/exclude`, so they must be included explicitly when publishing.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench seagp build
& .\tools\gp\sea-flags.ps1
dotnet $bench seagp
dotnet $bench seadatatest
dotnet $bench seahulltest
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench searun side=gm:gp,mk:gp map=gp_6 serial seed=44 min=46 limit=45
```

`seagp` checks flags, fleet selection, ship packs and descriptions, and swaps sides on every map. It simulates 720 seconds on each of the seven maps and requires a hull hit, ramming or boarding to happen. At the end a seven-sided battle with all 28 ship types runs to a result. The regression of all ship packs lists ten Spring and Autumn Wu and Qi types and the 24 types of this round separately. It checks 312055 original fine-level triangles against a compressed budget of 4 MiB, and keeps a separate baseline for the old packs.

The self-check of the real interface uses `dev=SeaUiTest scene=gp out=<screenshot folder>`. It clicks the seven factions, the seven sea maps and the fleet buttons in turn, then checks that the battle starts and time advances. By default it enters Jiangguan; add `chart=gp_1` to enter Arginusae instead. The screenshots are `s_gp_0.png` to `s_gp_6.png` and the `_battle.png` of the chosen sea map.
