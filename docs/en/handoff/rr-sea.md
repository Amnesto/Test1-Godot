# Naval battles in Rise of Rome, and the Chu and Han flags

English version of [docs/handoff/rr-sea.md](../../handoff/rr-sea.md). If the two differ, the Chinese file is the current one.

Rise of Rome (`rr`) has six fleets, 27 ship types and five sea maps. Western Chu (`rc`) and Han (`rh`) have four ship types each, separate from Spring and Autumn Chu, Warring States Chu and the Han dynasty of the next era (`ha`). With these added, the whole game has 694 ship types and 125 sea maps, counting the general-purpose maps.

## Aocang reach

`rr_4` is set against the fight for the grain route at Xingyang in the third year of Han, 204 BC. [*Records of the Grand Historian*, “Annals of Xiang Yu”](https://www.chinakongzi.org/content/2741_25240.html) records that the Han army took its grain from Aocang. [*Records of the Grand Historian*, “Annals of Gaozu”](https://ctext.org/text.pl?if=gb&node=4935&remap=gb&show=parallel) records that Xiang Yu cut the Han army’s walled road. The Chu ships coming from downstream to cut off the grain are this game’s own idea. The sea map sets `drill=1`, so the screen shows “Hypothetical”, and the result follows the ordinary skirmish rules.

| Fleet | Ships | Soldiers on deck |
|---|---|---|
| Western Chu | The Pengcheng tower ship anchors the line; Jiangdong Great Wings carry troops and board; Western Chu assault boats and Huai-Si light wings come in groups of two | Sons of Jiangdong, Chu halberdiers, Chu archers |
| Han | Han crossbow tower ships meet the enemy with bed crossbows at the bow; Guanzhong grain escorts and Yellow River twin-hull barges guard the flanks; Han river patrol boats come in groups of three | Pei sword-and-shield men, Guanzhong halberd-shield infantry, Han heavy crossbowmen |

Both sides use `rw_chn` for the rowers. The hulls are based on the Chu and Qin wooden ships already in the project. Mesh, weapons, crew, displacement, planking, speed and single-ship cost are kept; the paint is new. Assault boats and patrol boats are bought by the group. Within 24 groups, a balanced fleet can include all four types of its side. Ship names, identification flags, tactical preferences and map terrain are game settings.

## Generation

Run from the project root. You need Windows, the KaiTi font and System.Drawing. The ship configuration is in `tools/rr/sea.json`. It shares the line-by-line table writing and the ship-pack repainting logic of `bench/SeaGp.cs` with City-States & Warring States. When updating, also include `data/sea/ship/rc_*.prc`, `rh_*.prc`, `data/sea/tex/rcE.png` and `rhE.png`. This machine’s Git exclude list hides these new files.

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench searr build
& .\tools\rr\sea-flags.ps1
dotnet $bench searr
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seahulltest
dotnet $bench seauitexttest
dotnet $bench seagp
dotnet $bench searun side=rc:rr,rh:rr map=rr_4 serial seed=1 min=120 limit=120
```

Land battle flags are 512×448, with the lettering area on the back centred at 0.5 with a half-width of 0.285. The script makes the two new flags in `shots/inspect/rrsea`, then calls `searr flags` to write them into `shaders/flags.prc`. The designs of the original 91 flags are compared byte by byte and then written back. If this machine also has an old `data/tex/flags.prc`, the game reads that one first when it runs. Naval battle flags are 768×448. As in the naval flag shader, the lettering is centred at 0.42 on the horizontal axis. Western Chu has a streamer with four tails, Han one with two.

`searr` checks both sets of flags, the ship packs and flag positions of the eight types, the differences between the fleets, swapping sides on the map, and the default fleets. It runs the Aocang preset to a result at 20 minutes. It then fights a four-sided battle across eras, with a hand-picked fleet of the eight Chu and Han types against Rome and the Han dynasty. Hull checks compare 72,343 original fine-level triangles of the new ships separately, against a compressed budget of 1 MiB, and leave the baseline of the original ship packs unchanged.

## Results of this round

* `searr`, seed 31: both Aocang sides with 34 ships each, 1,200 seconds simulated, 902 hull hits and 149 boardings recorded. The four-sided battle across eras, with 14 ships, ran the full 900 seconds. Both reached a result.
* The default Aocang fleets, with a limit of 120 minutes, all reached a result for seeds 1 to 8: Western Chu won 1, Han won 2, and 5 were draws. The draws mostly have little fighting strength left on both sides and follow this era’s retreat conditions. Eight battles are not enough to judge long-term win rates.
* `seadatatest` passed 108,007 checks, `seatest` 35,418 and `seauitexttest` 150,610. `seahulltest` passed 362,658 checks, and the eight new ship packs total 578,704 bytes. The `seagp` regression on seven maps and the seven-sided battle passed.
* Comparing the old and new land flag packs, the 91 old designs and the original lettering-area parameters are unchanged. The new flags were checked against the back-flip area of both shaders, and the lettering in all four images falls inside it. This check was made on the textures; the graphical interface was not run.
