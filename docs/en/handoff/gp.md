# City-States & Warring States

English version of [docs/handoff/gp.md](../../handoff/gp.md). If the two differ, the Chinese file is the current one.

500 to 221 BC, era key `gp`. Skirmish and free-for-all share 12 land armies, 71 purchasable unit cards, 10 fleets and 40 ship types. The armies of each faction stand for different stages of the period. To set up a skirmish around a particular historical battle, press “Use historical sides” or “Use hypothetical sides”. This divides the teams as in the battle. Each nation then gets its own free army list.

| Faction | Key | Character on land |
|---|---|---|
| Athens | gk | Citizen hoplites hold the line; peltasts, archers and cavalry manoeuvre |
| Sparta | gs | Spartiate hoplites, Lacedaemonian hoplites and allied light troops |
| Thebes | gt | The Sacred Band, Boeotian hoplites and cavalry work together |
| Chu | gc | Halberdiers, Jianghan spearmen, archers and crossbowmen, and war chariots |
| Wei | gv | Two kinds of Wei Wuzu, sword and shield and heavy crossbow, with pi pikemen and halberdiers |
| Qi | gq | Qi Jiji fighters, Donglai light infantry, ambush crossbowmen and light cavalry |
| Mauryan Empire | gm | Indian war elephants, longbowmen, four-horse chariots, infantry and cavalry |

The era also has Macedon, Persia, Qin, Zhao and the Xiongnu. Zhao and the Xiongnu fight on land only. Warring States Chu and Qi are separate from Spring and Autumn `cu` and `qi`. The original Greek key `gk` now belongs to Athens. The old `gk_spa` can still be read by old data and regression comparisons, but it is no longer in the army list. The new Spartiate hoplites are `gs_spa`.

## Historical battles and sources

- At Plataea, Sparta leads with Athenian support. At Chaeronea, Athens leads with Theban support. At Leuctra you can fight Sparta directly. See [Battle of Leuctra](https://www.historyofwar.org/articles/battles_leuctra.html), [Sacred Band of Thebes](https://www.worldhistory.org/Sacred_Band_of_Thebes/) and [Battle of Chaeronea](https://www.livius.org/articles/battle/chaeronea-338-bce).
- The Wei Wuzu and the Qi Jiji fighters are based on [*Xunzi*, “Debating Military Affairs”](https://www.haoshuku.com/book/dabeb8/b08607/). The two clashes between Qi and Wei are based on [*Records of the Grand Historian*, “Biographies of Sun Tzu and Wu Qi”](https://cn.jic.io/topic/shiji/065). The split into sword-and-shield and heavy-crossbow cards, and the number of men in each unit, are game organisation.
- The Mauryan Empire is set up with the [four arms: infantry, cavalry, chariots and elephants](https://ignca.gov.in/Asi_data/14199.pdf#page=62). Indus Crossing is a hypothetical battle, in which the Macedonian army stands in for the army of Seleucus I.
- [Land terrain and battle notes](gp-maps.md) covers the six new maps and the sources for each. [Unit models](gp-art.md) explains the shapes, patterns and reuse of base models for 44 unit types and generals. [Naval warfare](gp-sea.md) explains the 24 new ship types, the sea maps and the scope of the hypothetical battles.

## Changing and retesting

Run from the repository root, with .NET 10 and the project dependencies ready. The generated data ships with the repository, so there is usually no need to rebuild it.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench newnat data tools/gp/spec.json data
dotnet $bench datatest
dotnet $bench physdbtest
dotnet $bench gpmapsTest
dotnet $bench setuptest gold maps mixed many rules war
dotnet $bench pairtest era=gp n=1 seed=23 par=10
```

- In `tools/gp/spec.json`, `as` picks a similar unit type as the base, and `ph` refers to existing equipment and sets the abilities of the men. Existing weapon, armour and ballistics values are unchanged. `patchNat` updates Athens, `mapsFile` brings in the new maps and historical battles, and `keepOrder` keeps the old numbering. The screen sorts them by year.
- [Alliances](teams.md) are set by `allies` in each historical battle. Each nation has its own full unit list, general and deployment zone. `add` and `no` are only for historical regression. The comparison with the old web version’s army lists has 762 sets: 747 keep the original result, 9 follow the price change for Spring and Autumn Jin, and 6 check the make-up of two allied battles separately.
- In this round, the 12 nations played each other in pairs with sides swapped, 132 battles in all, and each of the 12 land maps played its historical battle once. All reached a decision. This is a smoke test with one fixed seed and says nothing reliable about long-term win rates. The six new maps were checked with 720 army lists. In the line-of-sight comparison with the web version, 9 of 2,400 lines differ; see the map notes. The seven sea maps and the seven-sided battle are tested separately.
- In Godot or the exported program, add `dev=UiTest scene=gp real=1 noback=1 out=<screenshot folder>` after `--`. It clicks through every nation and historical battle of this era and checks reinforcements, switching and deployment. By default it enters Indus Crossing; add `deploy=留克特拉` (Leuctra) to change that. For naval battles use `dev=SeaUiTest scene=gp real=1 noback=1 chart=gp_1 out=<screenshot folder>`.
