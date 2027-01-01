# Skirmish alliances and unit selection

English version of [docs/handoff/teams.md](../../handoff/teams.md). If the two differ, the Chinese file is the current one.

## How to use it

Land and naval skirmishes have two teams, with at most 8 sides from the same era in all. On either team you can press “＋ Ally” to add a new force, and the same nation can be picked more than once. The nation list above replaces the nation you are editing. The tags in the “This team” row, such as “France 1” and “France 2”, let you edit each one separately. Each side has its own funds and is bought, cleared, deployed and counted for losses on its own. Attack and defence battles keep the map’s funds multiplier for the attacker.

- The player commands only the side on the left marked “You”. Click a friendly tag and then “My command” to take it over; the other nations are commanded by the AI. “Remove” takes a side away, and each team must keep at least one. Use free-for-all if you need three or more teams, different eras, or just to watch.
- “Use historical sides” and “Use hypothetical sides” restore the nations and teams set for the historical battle and reset the main nations. When several nations face one, the preset fills the single nation’s team up to the same number of forces. When you pick the battle again, existing forces are kept by nation and by order among forces of the same nation, including lists you emptied by hand. Only new forces get an automatic army list. Adding or removing by hand, and loading a save, keep the actual number of sides. To fill the lists again, press a preset such as “Balanced”.
- When you choose land units by hand, every priced unit type of that nation and era is listed. Unit cards stay whatever the number chosen, the year or the opponent; a count of zero is written as 0. The general is still set automatically by the game. Automatic army lists in free-for-all still take the opponent into account.
- The first automatic fleet for naval battles still follows the map and the year. Lake ships show their limited use on maps that are not lakes. The limit on total ships and the depth and space checks of sea maps keep the original rules. Cape Trafalgar uses free fleet selection for three nations, with two British fleets against France and Spain. Saves from the old fixed script move to this map.
- After choosing your main nation and allies and returning to the menu, land and naval each keep their own forces. Switching between land and naval syncs the usable main nation by the existing rules. Changing the era, or replacing the main nation from the other mode, resets the allies concerned.

## Implementation and data

[Land setup](../../../src/Ui/Setup.Teams.cs) and [naval setup](../../../sim/Sea/Ui/SeaSetupCfg.cs) share the [alliance buttons](../../../src/Ui/Alliance.cs). Saves keep the original two entries of `Nat` and `Army`, and the extra nations of each team go in `Allies`. When an old Greek battle is loaded, foreign support that can be recognised is moved to its own nation. Each force of the same nation really takes up one side. The preview, colours, validity checks and battle all expand in the same order. When the player is in the north, the index of the player’s faction equals the number of sides in the southern team.

In a land historical battle, `nat` is still the main nation of each team, and `allies` is two arrays listing only the extra nations, in the order of the two teams. `Fame.Members` works out the preset’s actual line-up, and `Fame.Matches` checks nations and how many times each appears. The default teams of multi-nation battles are below.

| Historical battle | Team one | Team two |
|---|---|---|
| Plataea | Sparta, Athens | Persia × 2 |
| Chaeronea | Macedon × 2 | Athens, Thebes |
| Austerlitz | France × 2 | Russia, Austria |
| [Waterloo](waterloo.md) | France × 2 | Britain, Prussia |
| Cape Trafalgar (naval) | Britain × 2 | France, Spain |

Local troops with no matching nation to choose still use the original representative nation. Naval Cape Trafalgar is set up in `SeaMeet.Preset` as two teams, Britain against France and Spain. Players can remove allies themselves, and the changed line-up is kept when a save is loaded. The old data `add`, `no` and `HistoricArmy` are kept for comparison tests against the old version. The current land army list page and the menu background use `OpenArmy`. To add an alliance, extend `allies` and update the generation script and the regression cases together.

## Checks

Build Bench in the repository root. Running `dotnet bench/bin/Release/net10.0/Bench.dll setuptest open` on its own checks, battle by battle, that the full unit list of each nation can be bought, and really deploys the four land alliance battles both ways round. Add `alliedwar` to fight them to a result with ordinary forces. The existing `gold maps mixed many rules war` still covers old records, all maps, free-for-all, ally detection and win and loss rules.

To self-check the real interface, add one of these after the program’s `--`, together with `real=1 noback=1 out=<screenshot folder>`.

- `dev=UiTest scene=waterloo`. Checks the army lists of the two French forces separately, adding, removing, swapping sides and restarting, then checks the forces and colours entering the field one by one.
- `dev=UiTest scene=gp deploy=普拉提亚` (Plataea) or `deploy=喀罗尼亚` (Chaeronea). Covers adding and removing within a team, changing command, emptying and restarting, the historical battle buttons, and the unit cards and deployment of each nation.
- `dev=UiTest scene=modern` or `scene=recent`. Covers the aircraft loadouts that used to be hidden by year, and actually buying them.
- `dev=SeaUiTest scene=allies`. Two nations on each side; changes command, then swaps sides and starts the battle. `scene=traf` reads an old Trafalgar save, changes the two British fleets and the Spanish fleet separately, then starts the battle. Ordinary and modern sea maps are checked with `scene=gp` and `scene=m2`.
