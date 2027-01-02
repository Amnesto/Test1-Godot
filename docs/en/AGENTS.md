# Warfront, Godot version: for whoever takes over

English version of [AGENTS.md](../../AGENTS.md). If the two differ, the Chinese file is the current one.

A remake of the web game Warfront (real-time battles on a large scale, 20 eras on land and 20 at sea) in Godot 4.8 + C# (.NET 10). Speak Chinese with the user, in plain words.

**Read first**: `docs/handoff/HANDOFF.md` (how far the work has got, in what order to do it, the details of each line of work), then `docs/ARCHITECTURE.md` (coordinates, phases, threads, determinism, command line, free-for-all rules, coding style).

## What the user has asked for

- All eras share one set of real physics. Real physical values must not be changed for the sake of balance. Only the human factors may be adjusted (aiming error, skill, loading, morale); they are in `phys/kinds.json`.
- Balance within an era is about the same as in the web version (the baseline is in `docs/spec/baseline.md`). Balance between eras does not matter.
- Free-for-all: 2 to 8 sides to choose from, **1v1 by default**, teams possible, each side is any nation from any era. The details are in section 7 of ARCHITECTURE.
- The 18 eras of land battles (2026-12-30) and the 578 ship types of naval battles (2026-12-31) are all finished. The measured naval figures and the parts that are not good enough are in `docs/handoff/naval.md`. The specs are in `docs/spec/naval/`; read `decisions.md` (the common rulings) first.
- The picture must be at least as good as the web version, and preferably more realistic: high-detail models, a long view distance, a high frame rate (target machine RTX 5070 Ti, 2560×1440, 144 Hz).
- At the end, push to the public repository `Amnesto/Test1-Godot` (the remote is already set up).

- The interface is in Chinese and English and can be switched at any time. **Code and data are still written in Chinese only**; the English is in `data/lang/en/*.json`. When interface text, units, ships or maps are added or changed, add the translation at the same time. Section 10 of ARCHITECTURE explains how; `Bench.dll langtest` checks it.
- The README, the run notes and the current documents have English versions: `README.en.md`, `tools/How to run.txt` and `docs/en/`. When the Chinese one changes, change the English one too. Where the two differ, the Chinese one is right.

## What must not be done

- Everything in `data/` is in the repository except `data/local` (comparison data for this machine) and `data/phys` (old physics tables), and every working directory has its own copy. In the old directories in `D:\Claude\wt` created before 21:00 on 2026-12-30, `data` is still a directory junction that points to the real data of the main directory: recursive deletion and `git clean -x` are **not allowed** there. First remove the junction with `cmd /c rmdir <directory>\data`, then run `git worktree remove`.
- Ask the user before downloading or installing anything (name, source, size). No force pushes, no skipping of hooks.
- Commit with the noreply identity. Do not write the user's name, e-mail address or user folder into files or commits. Search for them once before pushing.
- The web version is in the GitHub repository Amnesto/Test1 and is already live. It may only be read, not changed, and not pushed.
- Do not report "finished" before it is finished: say clearly what has been tested and what has not.

## Commands (Windows PowerShell 5.1, no Node and no Python)

```powershell
. D:\Claude\tools\env.ps1          # needed at the start of every command: sets the paths of dotnet and Godot
dotnet build D:\Claude\Test1-Godot\bench\Bench.csproj -c Release -v q --nologo
dotnet D:\Claude\Test1-Godot\bench\bin\Release\net10.0\Bench.dll calib battle era=nap seed=1 n=4 max=3
dotnet build D:\Claude\Test1-Godot\Game.csproj -c Debug -v q --nologo
& D:\Claude\tools\g.ps1 -Dir D:\Claude\Test1-Godot -Res 1600x900 map=奥斯特里茨 'side=fr:nap,ru:nap' 'cam=-20,40,160' 'look=0,3,0' t=60 "shot=D:\Claude\Test1-Godot\shots\a.png"
& D:\Claude\tools\cmp.ps1 -Dir D:\Claude\Test1-Godot -Era nap     # side-by-side comparison with the web version from the same camera positions; images go to shots\cmp
```

(`map=奥斯特里茨` is the map Austerlitz.)

- Started without arguments, the program is the normal game interface. Compile the game successfully before starting it.
- Measure the frame rate with `g.ps1 -Solo … bench=5`, otherwise other programs affect the result.
- Full test suite: `& D:\Claude\tools\tests.ps1 -Dir D:\Claude\Test1-Godot -Build -All -Max 7 -Sec 270` (the slow ones are already split up and run in parallel, the two that check timing run alone at the end, about three minutes in total). Close-up screenshots: `closeup.ps1`; machine-gun rate of fire and suppression: `mgrate.ps1`; following one gun: `crewtest trace`.
- Test commands: `physdbtest phystest ruintest presstest ruinphys navtest covertest roomtest sighttest setuptest aitest landtest datatest langtest`. Each has a return value; anything other than 0 means it failed. `phystest` takes over a minute; group names can be added to run it in parts.
- The gun crew movements from 1914 on (carrying a gun between two men, carrying it on the shoulder, machine-gunner and assistant gunner, mortars, breech and loader) are made in code, not by motion capture. The poses are in `bench/CrewAnim.Clips.cs`. Look at a sample sheet first with `crewanim try m=动作 …` (动作 = the movement); when it is good, `crewanim make` writes it into `data/anim/anim-wwi.anim` (it replaces by name, can be run again and again, and leaves other movements alone). Where the gun sits while it is carried is worked out by `src/View/Rig/Haul.cs`. The grip spacing and heights in it (`Side` `Raise`, the height on the shoulder, the .60 m for firing standing) must match those in `CrewAnim.Clips.cs`; if you change one, you must change the other.
- Men with pistols (gun crews, machine-gun teams, officers, dismounted vehicle crews) normally have the pistol put away and both hands empty. The movements are in `bench/CrewAnim.Idle.cs`; `crewanim make idle=1` writes only this batch and does not touch other movements. Which pose is picked is decided in `Rest` in `WAct.cs`. The pistol comes out only for aiming and firing, and is put away three seconds later.
- To see who is carrying and who is firing, read `GSnap.Hand` in the snapshot (which soldier does each job, number plus 1, 0 means nobody). Do not guess from "the first few living men of the squad".
- Checking gun crews: `crewtest carry map=… side=… to=seconds [list=30] [un=unit number from=seconds]` (how far apart the two men are, which pose, how high the gun is above the feet, positions every half second). To see the picture: `g.ps1 … dev=CrewShow map=… side=… k=unit type nth=0 t=seconds for=seconds n=20 cols=5 [go=right,down[,run]] [kill=second:job;…] out=…png` follows one gun, takes a series of shots and joins them into one image. The parameters are described at the start of `src/Dev/CrewShow.cs`.
