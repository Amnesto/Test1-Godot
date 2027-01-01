# Historical battles

English version of [docs/handoff/history.md](../../handoff/history.md). If the two differ, the Chinese file is the current one.

“Historical battles” in the main menu is a page of its own, ported from the web version. It now has two battles. It does not go through the army list page of skirmish: click a side and you command that side. Units and ships stand where they stood on the day. The battle opens paused, and you press Space to start; you can also give orders while it is paused. The strength of the opponent is chosen in the page header. On the battle report you can “Switch sides”, or go back to this page.

## Waterloo (18 June 1815, 13:50 to 20:15)

- The French have 31 units and the Anglo-Dutch army 39, 6,082 men in all. Of these, 21 units arrive by the clock: Lambert’s Brigade at 15:20, Ney’s cavalry at 15:58, Adam’s Brigade at 17:20, the Imperial Guard at 18:45 and the Prussian Army at 19:28. A battle lasts at most 16 minutes. The time of day is shown in the top left corner.
- The French must take La Haye Sainte farm and the northern crossroads and hold them together for 80 seconds, or break the allied army. The allies must hold out until dark, or break the French army.
- No rifle ammunition can reach the garrison of La Haye Sainte. Each man has 7 rounds left, and when they are gone he has only the bayonet.
- The AI commanders on both sides follow the script. The French first fire the Grand Battery, then d’Erlon’s columns go up by separate routes, then Ney’s cavalry, and last the Imperial Guard comes up along the west side of the main road. The allies hide on the reverse slope and open fire when the columns reach the ridge line. The heavy cavalry charges only columns that have come up the slope. After charging it must fall back to rest, and some regiments charge too far, straight at the Grand Battery.
- Unit numbers, positions, times and results come from `wat.js` in the web version. Weapons, ballistics and morale use this project’s general set; no physics values were adjusted for this battle.

| Location | Contents |
|---|---|
| `sim/Story/Story.cs` | The common interface of scripted battles: time of day, next reinforcements, arrival times, win and loss, and one line for the battle report |
| `sim/Story/Waterloo.cs` | Order of battle, positions, arrival times, and who holds the farm and the crossroads |
| `sim/Ai/Chief.Waterloo.cs` | The AI commanders that follow the script |
| `src/Ui/Hist.cs` | The historical battles page and the text of both battles |

Units that have not arrived yet are `UState.Wait`: they are not on the field and cannot be hit. Their guns still take up numbers in the snapshot (they are not drawn while `GSnap.Off` is true), so what the picture code stores by number does not shift.

## Trafalgar (21 October 1805, 11:45 to 17:00)

This uses the existing naval `SeaSkirmish.Options.Scenario = "trafalgar"`: 27 British ships of the line against 33 of the Combined Fleet of France and Spain, or 31 against 38 with the frigates, with the ship names, gun numbers and crews of the day. It can run at up to 30 times speed. In the battle report, each ship is followed by what happened to it on the day.

## Checks

```powershell
dotnet bench\bin\Release\net10.0\Bench.dll storytest            # order of battle, positions, arrivals, win and loss, repeated runs give the same result
dotnet bench\bin\Release\net10.0\Bench.dll storytest war n=6    # both sides played by the AI to the end, to see whether it goes like the real day
& D:\Claude\tools\g.ps1 -Dir <project> -Res 1600x900 dev=UiTest scene=hist real=1 me=1 noback=1 out=<existing folder>          # Waterloo, from the menu to the battle report, then switch sides
& D:\Claude\tools\g.ps1 -Dir <project> -Res 1600x900 dev=UiTest scene=hist real=1 me=0 sea=1 noback=1 out=<existing folder>    # Trafalgar
```

## Pictures on the selection page

Both pictures were taken in the game (shot at 3840×2160, reduced to 2560×1440) and are kept in `data/tex/card_wat.webp` and `data/tex/card_traf.webp`. To take them again after a model change, use the two commands below, then copy the pictures over:

```powershell
& D:\Claude\tools\g.ps1 -Dir <project> dev=CardShot map=滑铁卢 story=waterloo hour=14 sky=Clear t=1 run=4 viewport=3840x2160 size=2560x1440 ext=webp out=<existing folder> 'at=card_wat:2,13,-.6,5,36,1.5'
& D:\Claude\tools\g.ps1 -Dir <project> dev=CardShot sea=nap_2 story=trafalgar t=300 run=4 viewport=3840x2160 size=2560x1440 ext=webp out=<existing folder> 'at=card_traf:38,175,-1.1,4,32,24,12'
```

(`map=滑铁卢` is the map name Waterloo, given in Chinese because that is the name in the data.)
