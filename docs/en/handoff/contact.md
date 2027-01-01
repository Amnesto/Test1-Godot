# Land formations and contact

English version of [docs/handoff/contact.md](../../handoff/contact.md). If the two differ, the Chinese file is the current one.

## How it is checked

`crowdtest` uses one seed at New Orleans. Two units charge each other, or three units attack one target. Each sample counts soldiers still on the field and not stunned. For infantry, a man whose nearest neighbour is under 45 centimetres away counts as too close, and a man with at least six others within 1 metre counts as crowded. Horses have length, so cavalry uses 80 centimetres and 1.6 metres for the two radii. One man can be counted again at different times. The number of strikes is also checked, so that it does not look fine just because the two sides have separated and nobody can hit anyone.

`squadcontacttest` checks rifle squads of World War I, World War II, the Cold War, the 2000s and the 2020s separately. One squad or three squads storm one target, and the nearest spacing, local density and close fighting are compared. Firing is still allowed during an ordered attack. In the last stretch of a charge, a wide squad keeps its sideways spacing. When the centres of two squads coincide, they spread out by their facing.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench crowdtest
dotnet $bench squadcontacttest
dotnet $bench formtest
dotnet $bench presstest
```

To watch how formed infantry behave in real combat, add the parameters below after `--` in the game’s launch arguments. The debug scene uses the real combat logic and only simplifies how the ground is drawn. Remove `counter=1` and change `a` to `gs_spa*3:116` to see a converging attack. The facing, spacing and ownership of units in the test field differ slightly from the numerical regression.

```text
dev=TroopScene play=contact map=新奥尔良 seed=7 gap=54 at=-100,0 a=gs_spa:116 b=gt_sac:150 counter=1 cam=6,22,-10 look=0,1,0
```

(`map=新奥尔良` is the map name New Orleans.)

## Results in fixed scenes

Seed 7, 35 seconds per scene. To stop skirmishers and cavalry leaving early, the test field keeps the defender’s morale up for a short time. The morale data in the game is unchanged.

| Scene | Original crowded share | After the change |
|---|---:|---:|
| Heavy infantry charging each other | 66.1% | 0.1% |
| Three heavy infantry units converging | 70.9% | 1.4% |
| Musket line melee | 38.9% | 0.1% |
| Skirmishers converging | 15.9% | 0.0% |
| Heavy infantry pursuing skirmishers | 76.5% | 0.2% |
| Three units heading for the same point | 60.6% | 0.0% |

Cavalry charges, counted by a nearest neighbour under 80 centimetres, fell from 24.7% to 10.3%. A converging attack of 996 men was compared between single-threaded and multi-threaded runs over 480 ticks, for positions, facing and casualties. The figures describe only these fixed test scenes.

## What was changed

- March orders to the same spot are spread out by the direction they come from before pathfinding. Positions set by dragging a line, garrisons, and narrow roads that cannot be passed sideways keep the original target. Cavalry attacking together have separate charge directions and can still pass through the line of contact.

- Infantry of formed units take the front and sides of the enemy formation first. Rear ranks fill gaps at their places in the formation, and men who can reach an enemy can still strike. Weapon, armour and morale values were not changed.
- On large maps, the collision buckets for men now cover the 1,920-metre map and the rout zone. Before, men beyond the old map edge were pressed onto one line.
- Individual soldiers may still be close together for a short time when dodging, passing through a doorway, rushing for a small piece of cover or chasing survivors in combat. Crowding and nearest spacing are regression measures. The game does not force every man to hold a fixed cell.
