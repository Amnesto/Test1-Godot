# 千年战阵 Godot 版：给接手的人

用 Godot 4.8 + C#（.NET 10）重做网页版游戏“千年战阵”（陆战、海战各 20 个年代的即时大规模战斗）。和用户说中文，用平实的话。

**先读**：`docs/handoff/HANDOFF.md`（现在做到哪、按什么顺序做、每条线的细节），再读 `docs/ARCHITECTURE.md`（坐标、阶段、线程、确定性、命令行、大乱斗规则、写法）。

## 用户定下的要求

- 全年代共用一套真实物理。真实的物理数值不许为了平衡去改，只能调人的因素（瞄准误差、技巧、装填、士气），写在 `phys/kinds.json`。
- 同年代的平衡和网页版差不多（基准在 `docs/spec/baseline.md`）；跨年代不管平衡。
- 大乱斗：2 到 8 方可选，**默认 1v1**，能分队，每方是任何年代的任何国家。细则在 ARCHITECTURE 第 7 节。
- 陆战 18 个年代（2026-12-30）和海战 578 种船（2026-12-31）都已做完。海战的实测数字和没做好的地方在 `docs/handoff/naval.md`，规格在 `docs/spec/naval/`，先看 `decisions.md`（统一裁定）。
- 画面至少和网页版一样好，最好更真实：高精度模型、看得远、帧数高（目标机器 RTX 5070 Ti，2560×1440，144 Hz）。
- 最后推送到公开仓库 `Amnesto/Test1-Godot`（远端已配好）。

- 界面有中文和英文，能随时切换。**代码和数据里照旧只写中文**，英文放在 `data/lang/en/*.json`。加了或改了界面文字、兵种、舰船、地图，要把译文一起补上，办法见 ARCHITECTURE 第 10 节；`Bench.dll langtest` 会查。
- README、运行说明和现行文档有英文版，在 `README.en.md`、`tools/How to run.txt`、`docs/en/`。改了中文的，英文的也改；两边不一样时以中文为准。

## 不能做的事

- `data/` 除 `data/local`（本机对照数据）和 `data/phys`（旧物理表）以外都在仓库里，每个工作目录自带一份。`D:\Claude\wt` 里 2026-12-30 21 点以前建的旧目录，`data` 还是目录联接，指向主目录的真实数据：**不许**递归删除或 `git clean -x`，先 `cmd /c rmdir <目录>\data` 拆掉联接，再 `git worktree remove`。
- 下载、安装任何东西之前先问用户（名字、来源、大小）。不强推，不跳过钩子。
- 提交时用 noreply 身份，不要把用户的名字、邮箱、用户目录写进文件或提交。推送前搜一遍。
- 网页版在 GitHub 仓库 Amnesto/Test1，已经上线，只许看，不许改，也不许推送。
- 完成以前不要报“做完了”：说清楚哪些测过、哪些没测。

## 命令（Windows PowerShell 5.1，没有 Node 和 Python）

```powershell
. D:\Claude\tools\env.ps1          # 每个命令开头都要：设好 dotnet、Godot 的路径
dotnet build D:\Claude\Test1-Godot\bench\Bench.csproj -c Release -v q --nologo
dotnet D:\Claude\Test1-Godot\bench\bin\Release\net10.0\Bench.dll calib battle era=nap seed=1 n=4 max=3
dotnet build D:\Claude\Test1-Godot\Game.csproj -c Debug -v q --nologo
& D:\Claude\tools\g.ps1 -Dir D:\Claude\Test1-Godot -Res 1600x900 map=奥斯特里茨 'side=fr:nap,ru:nap' 'cam=-20,40,160' 'look=0,3,0' t=60 "shot=D:\Claude\Test1-Godot\shots\a.png"
& D:\Claude\tools\cmp.ps1 -Dir D:\Claude\Test1-Godot -Era nap     # 和网页版同机位并排对照，出图在 shots\cmp
```

- 不带参数启动就是正常的游戏界面。游戏先编译成功再启动。
- 量帧数用 `g.ps1 -Solo … bench=5`，否则别的程序会影响结果。
- 全套测试：`& D:\Claude\tools\tests.ps1 -Dir D:\Claude\Test1-Godot -Build -All -Max 7 -Sec 270`（慢的已拆开并行，看用时的两项最后单独跑，共约三分钟）。近景截图：`closeup.ps1`；机枪射速和压制：`mgrate.ps1`；跟踪一门炮：`crewtest trace`。
- 测试命令：`physdbtest phystest ruintest presstest ruinphys navtest covertest roomtest sighttest setuptest aitest landtest datatest langtest`，各有返回值，非 0 就是没过。`phystest` 要一分多钟，可以加组名分开跑。
- 1914 年以后的炮组动作（抬枪、扛枪、机枪射手和副射手、迫击炮、炮闩和装填手）是用代码做的，不是动作捕捉：姿势写在 `bench/CrewAnim.Clips.cs`，`crewanim try m=动作 …` 先看样张，满意了 `crewanim make` 写进 `data/anim/anim-wwi.anim`（按名字换，可以反复跑，别的动作不动）。枪抬着时摆在哪儿由 `src/View/Rig/Haul.cs` 算，里面的握距、高度（`Side` `Raise`、扛肩的高度、站着打的 .60 米）要和 `CrewAnim.Clips.cs` 里的一致，改一边就要改另一边。
- 带手枪的人（炮组、机枪组、军官、下车的乘员）平时手枪收着、两手空着：动作写在 `bench/CrewAnim.Idle.cs`，`crewanim make idle=1` 只写这一批，别的动作不碰；挑哪个姿势在 `WAct.cs` 的 `Rest`。瞄准、开枪时手枪才出来，三秒后收起。
- 谁在抬、谁在打看快照里的 `GSnap.Hand`（每样活是哪个兵，编号加 1，0 是没人），不要拿“班里前几个活人”去猜。
- 查炮组：`crewtest carry map=… side=… to=秒 [list=30] [un=队号 from=秒]`（两人隔多远、什么姿势、枪比脚高多少、逐半秒的位置）；看画面：`g.ps1 … dev=CrewShow map=… side=… k=兵种 nth=0 t=秒 for=秒 n=20 cols=5 [go=右,下[,run]] [kill=秒:活;…] out=…png`，跟着一门枪连拍，拼成一张图。参数写在 `src/Dev/CrewShow.cs` 开头。
