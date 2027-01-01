# Wu, Qi and the Neo-Babylonian Empire (2027-01-01)

English version of [docs/handoff/ia-three.md](../../handoff/ia-three.md). If the two differ, the Chinese file is the current one.

“Assyria & Spring and Autumn” has gone from 4 nations to 7. Assyria, Elam, the Neo-Babylonian Empire, Jin, Chu, Wu and Qi all have land armies. Assyria, Elam, Chu, Wu and Qi have navies. Jin and the Neo-Babylonian Empire have no fleet.

## What was added

| | Land | Naval |
|---|---|---|
| Wu | Dagger-axe infantry, Wu-hook swordsmen, long-spear men, strong and swift vanguard, archers, chariots; generals King Helü of Wu and Sun Tzu | King’s ship (Yuhuang), Great Wing, Middle Wing, ram boat, Small Wing |
| Qi | Dagger-axe infantry, halberdiers, Qi champions, Laiyi foot, archers, war chariots; generals Duke Huan of Qi and Duke Qing of Qi | Sea-going royal ship, great boat, medium boat, assault boat, light boat |
| Neo-Babylonian Empire | Heavy spearmen, Chaldean tribesmen, Babylonian archers, palace guard, Median allies, spear cavalry, Median horse archers, heavy chariots; generals Nabopolassar and Nebuchadnezzar II | None |

- Four historical land battles: Nineveh (612 BC), An (589 BC), Boju (506 BC) and Ailing (484 BC). Each has its own map, numbered m127 to m130.
- Naval: Langya (485 BC, Xu Cheng’s Wu fleet against Qi) was added. Chang’an (525 BC) used to be Chu against a Chu stand-in, and is now Chu against Wu.
- The Qi ship flag was made in the style of the Wu one, as a separate image, `data/sea/tex/qiE.png`.

## Where to make changes

Everything is in `tools/ia/spec.json`: which old unit type each new one is based on, clothing and armour colours, values, costs, names, historical battles, maps, ship repaints and descriptions. Run these after any change; they can be run again and again:

```powershell
dotnet bench\bin\Release\net10.0\Bench.dll newnat data tools\ia\spec.json data   # unit types, nations, historical battles, map registration
dotnet bench\bin\Release\net10.0\Bench.dll newnat sea  tools\ia\spec.json data   # fleets, sea maps, descriptions
```

The unit model packs and map packs are already in `data/`, so value changes do not need them remade. `bake.js` is only a record of how they were made at the time. New files under `data/` are blocked by this machine’s ignore list, so commit them with `git add -f`.

## Balance

`pairtest era=ia n=1 seed=23` (or 37) makes the seven nations fight each other in pairs with equal funds, one battle each way with sides swapped. One round is 42 battles and takes about a minute. `pairtest hist=1` plays the historical battles.

Two rounds, 84 battles in all, gave these win rates: Jin 58 and 58, Chu 17 and 33, Wu 50 and 42, Qi 58 and 42. Because of this, the costs of Jin’s six unit types were cut by about 5%; before the change, the two rounds gave only 17% and 0%. Each nation plays only 12 battles in a round, so a difference of ten or twenty points is normal variation. Physics values were not touched.
