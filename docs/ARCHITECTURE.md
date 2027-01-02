# 千年战阵 Godot 版：架构和约定

目标：把网页版（three.js，当时是 18 个年代的陆战和海战）用 Godot 4.8 + C# 重做。全年代共用一套物理；同年代打起来和网页版差不多；另有大乱斗：2 到 8 方，默认 1v1，能分队，每方来自任何年代的任何国家，跨年代不管平衡。陆战和海战都已做完，现在各有 20 个年代。

规格在 `docs/spec/`（从网页版源码读出来的，英文）。**先看 `review.md`**：它列出了各规格写错的 17 处（W1–W17）和互相矛盾处的裁定（C1–C21），以它为准。网页版源码在 GitHub 仓库 Amnesto/Test1 的 `game/js`，只读，拿不准就去查源码。

## 1. 目录

| 目录 | 内容 |
|---|---|
| `sim/` | 模拟，纯 C# 类库，不引用 Godot。命名空间 `Era.Sim`，文件读写 `Era.Io` |
| `src/` | Godot 画面、界面、声音。`src/View` 画面部件，`src/Ui` 界面，`src/Dev` 开发小场景 |
| `shaders/` | 着色器 |
| `bench/` | 命令行工具和测试。`Bench.dll 名字 参数…` 会调用 `Era.Bench.名字.Run(string[])` |
| `data/` | 打好包的数据，代码里用 `Paths.Data` 找，用 System.IO 读。不经过 Godot 导入 |
| `sim/Sea` `src/View/Sea` `src/Ui/Sea` | 海战的模拟、画面、界面；数据在 `data/sea`、`phys/sea`，烘焙和导出脚本在 `tools/sea` |

接口文件（契约）：`sim/Core/*.cs`、`sim/Phys/PhysTypes.cs`、`sim/Phys/Phys.cs`、`sim/Data/GameDb.cs`、`sim/Data/PhysDb.cs`、`sim/Setup/Skirmish.cs`、`src/View/Stage.cs`、`src/View/Parts.cs`、`src/Main.cs`。各模块在自己的新文件里用 `partial` 补上实现，**不要改契约文件**；实在要加字段，只加不改，而且在交活时说明。

## 2. 单位和坐标

- 米、秒、千克、焦、弧度。x 东，z 南，y 上。地图以原点为中心。任一方来自 2000 年代或 2020 年代时战场为 1920×1920 米，其余为 1200×1200 米。战场边界用当局的 `LandData.Radius`，网格按对应实例的尺寸索引。
- 朝向 `dir`：前方是 `(sin dir, cos dir)`。局部坐标 +x 是**左手边**，+y 上，+z 前（JSON 里的 `p:[x,y,z]` 也是）。模型朝 +Z，摆的时候只绕 Y 转 `dir`，不要用 `LookAt`。
- 网格的正面在文件里是逆时针，Godot 要顺时针：建网格时把每个三角形后两个索引对调（`Assets.Mesh` 有例子）。
- 网页版每秒 10 刻，这里每秒 20 刻（`C.DT=.05`）。每刻的几率用 `M0.P20`，每刻的衰减系数开平方；计数器式的 `%n` 要换算。
- 顶点颜色、材质颜色是线性空间，除非文件说明写了是平方根编码。

## 3. 模拟

`Battle.Step()` 就是一刻的全部过程，顺序见代码。规则：

1. **并行阶段**（`Brain.Men`、`Brain.Act`）里，一支队伍的任务只写自己编队和自己士兵的数据。读别人只读 `Px/Py/Pz/Pdir`（上一刻）和这一阶段里没人改的列。要伤人、出声、出事件，放进 `U.Out`。
2. **串行阶段**（`Think`、`ISystem` 各步、`Phys` 结算、`Commander`）按编队号顺序走，可以改公共数据。
3. 随机数只用 `B.Rng(编号, 用途)`。不许用 `System.Random`、时间、线程号。同一台机器上同一个种子必须每次一模一样，不管几个线程（`Battle.Serial=true` 和并行结果要相同，测试里要比）。
4. 每刻不分配内存：不用 LINQ，不在循环里建闭包，列表复用。
5. 伤人只有一个入口 `Battle.Hurt`。`Outcome.Disabled` 和 `Dead` 都算网页版里的“死”。
6. 编队的脑子：1914 年以前的步、骑、炮、象、车用阵列脑（`Form`）；近现代步兵、炮组用小队脑（`Squad`）；车辆、飞机各一套。脑子按**兵种**选，不按这一仗的年代选，所以可以混着打。不许写“对面一定是同一种规则”的代码。
7. 阵营有 N 个。不许出现 `1-side`、南北两边这类写法。“前方”用编队朝向或者 `Faction.HomeDir`；溃兵往自家边缘跑（`HomeX/HomeZ`），那边有敌人挡着就改去最近的安全边缘。

## 4. 物理（全年代一套）

见 `docs/spec/physics.md`。`sim/Phys` 里不许出现年代、国家、兵种名字。

- 物理数据（质量、速度、直径、护甲厚度）用真实值，**不许为了平衡改**。平衡只靠人的因素：瞄准误差 `Sa`、真正瞄准的比例 `Pa`、装填时间、近战技巧 `SkA/SkD`、士气系数。这些放在 `KindPhys`，按兵种调。
- 弹丸打到谁算谁，自己人也一样。例外：同一编队里离射手 4 米以内的人不挡直射火力（前排会让开枪口）。
- 树林：炮弹、火箭、车辆撞真实树干；枪弹、箭按每米 .013 的几率打在树上。房屋、墙、工事、地形都是真的几何。地面代码 `COV` 只对 2 灌木、10 乱石、11 院落、13 水田这类没有几何的掩护生效，乘在露出面积上。不要重复计算。
- 砖石对小口径的抵抗只用物理规格里的尺寸效应，不再乘网页版的 .3/.7。
- 射程 `Range` 只是指挥和瞄准的上限，弹丸本身飞到停为止。

## 5. 画面

`Stage` 每帧更新一次：推进模拟、插值、放出到点的事件，再依次调用各部件的 `Frame`。部件只读 `Stage` 的公共数据，不互相调用内部东西。

- `Stage.Ground` 是画面自己的一份地形状态，靠事件和模拟同步。**不要读 `Battle` 里会变的东西**（模拟在另一个线程上跑）。`Stage.Units[i]` 只读固定的字段；变化的在 `Stage.B.U[i]`。
- 要问模拟问题（路线、能不能打到），用 `Host.Ask`；下命令用 `Host.Post(b => b.Cmd(...))`。
- 批量的东西用 `RenderingServer` 和 `MultiMesh`，不要一人一个节点。实例数据用 `Batch`（Troops.cs）的办法直接写显存。
- 只画镜头里的（`Stage.Sees`），按距离选网格档，影子用单独的低档网格。
- `Unload` 要把自己建的 Rid、节点全部释放。
- 全局着色器参数由 `SkyPart` 建和更新（`src/View/Globals.cs`）：`g_time g_wind g_sun g_suncol g_night g_wet g_snow g_noise g_soil g_dust`。
- 画面目标：和网页版一样或者更好。2560×1440、RTX 5070 Ti、一万人的场面不低于 60 帧。

### 开场以前发生的事

画面可能比战斗晚打开（`t=` 预演、菜单背后的仗、换画质）。规矩：

- `SimHost.Past` 是接手以前的事件。`Stage.Open` 照着更新 `Ground`，把留痕迹的挑进 `Stage.Past`（弹坑、焦痕、火、照明弹、插着的箭、血），把近 36 秒冒过烟的放进 `Stage.Fresh`。部件在 `Load` 里照着补，**不当新事件播**（没有声音、没有闪光）。
- 换画质：`Stage.Old` 是被换下来的那一份，`Load` 期间还活着，可以拷它的贴图（草的磨损就是这么来的）。换之前等 `Host.Quiet`，换上去那一帧 `Follow(old)` 接过还没播的事件。
- 部件之间只有这几处直接读：`HousePart.Smokes`（烟囱、营火，`On` 假就别冒）和 `HousePart.Puffs`（这一帧倒塌扬出的尘烟，`C` 是颜色）给 `FxPart`；`RigPart.Seats` 给 `TroopPart`（所以顺序是 House → Rig → Troop → Fx）；`SkyPart.Lamp` 是太阳那盏灯；`TroopPart.Muzzle(man)` 给特效和声音。
- 坐在车里、飞机里、骑在拉炮马上的人由 `RigPart.Seats` 决定画在哪：脑子要把他们的 `M.St` 写成 `Do.Off`，否则会画两遍。

几份画面可以同时活着（旧的没收完、新的已经在读），所以共用的东西要数着人头放：模型 `RigLib.Open/Close`，草木网格 `Trees.Open/Close`，兵种 `Assets.Hold/Release`；着色器一律用 `Assets.Gd("文件名")` 或 `Assets.Code(代码)` 拿，只建一次，谁也不许自己 `Dispose`。主线程等后台任务用 `Assets.Join`（边等边清渲染队列，直接 `Wait` 会互相等死）。

### 事件表

字段名见 `sim/Core/Events.cs`。`P` 地点（世界坐标，都要填，除非写着“不用”），`V` 速度或方向。A、B、C 没有就填 −1，**不要留 0**（0 是第 0 队、第 0 个人、第 0 种弹）。

**已经有人发的**（物理、地形、规则）：

| 事件 | 谁发 | 字段 | 画面 | 声音 |
|---|---|---|---|---|
| Impact | Phys.Settle | A 打中什么：1 地 2 水 3 墙 4 树干 5 石头 6 矮墙沙袋 8 车壳；B 弹丸号 C 弹种 V 速度 F 剩余能量 J；G 0 停住 1 穿过去 | Fx；插着的箭 | 有 |
| Ricochet | Phys.Settle | A 1 地 2 水（或硬物）C F，V 弹开后的速度 | Fx | 有 |
| Splash | Phys.Settle | C F，G 口径 | Fx、Water | 有 |
| HitMan、HitShield | Phys.Settle、Phys.Melee | A 编队 B 人 C 弹种（−1 是白刃）V F，G 部位（HitShield：1 穿透） | Fx（血、插箭）、Troop | 有 |
| Clash | Phys.Melee | A 编队 B 人（砍车时 −1） | Fx | 有 |
| Fall | Battle.Hurt | A 编队 B 人 | Fx、Troop | 有 |
| Neigh | Bodies.Hit | A 编队 B 人 | 无 | 有 |
| Boom | Phys.Blast | A 弹种（−1 没有）B `Bursts` 号 C 0 地面 1 空中 2 屋里 3 水里 4 埋着；F 当量千克 G 坑半径 | Fx、草木、人躲 | 有 |
| Airburst | Phys.Settle | A 编队 C 弹种 F 千克 G 弹子数 V | Fx、人躲 | 有 |
| Fire | Phys.Blast（Heat） | A 编队 F 半径 G 烧几秒；V 长度大于 2 是喷火器的一道，落在 P+V | Fx、草木 | 有 |
| FireOut、Ignite、WallHit、PanelFall、RoofFall、Raze、Core、Crater、WireCut、PillHit、FortWall、WallCut、TreeFall | LandState | 见 Events.cs，`LandState.Apply` 照做 | 地面、草木、房子、Fx | 有（Crater 没有，炸声已经响过） |
| Flare | Sight.Look | A 编队 P 打开的地方（95 米高）V 飘的速度 F 亮几秒 | Fx | 有 |
| Capture、Over、Msg | Rules | 见 Events.cs | 界面 | Capture、Over 有 |
| Goal | Rules/Goals.cs | 见 Events.cs。界面画的圈直接读快照里的 `Goals`，不靠它 | 无 | 无 |

**还没有人发的，写脑子的人要发**（画面、声音、界面都已经接好，字段照这里填）：

| 事件 | 什么时候 | 字段 |
|---|---|---|
| Shot | 一个人放一枪、射一箭（在他自己的 `U.Out` 里）；车上机枪、飞机机炮每发也用它 | A 编队 B 人（车、飞机上的武器 −1）C 弹种 P 枪口 V 出口方向（长度不限）|
| Gun | 一门炮、坦克主炮响一次 | A 编队 B 第几门 C 弹种 P 炮口 V 方向；霰弹 S="can" F=弹子数 |
| Launch | 火箭筒、导弹、迫击炮、枪榴弹、机载火箭离架 | A 编队 B 人（没有人 −1）C 弹种 P V。发了它就不要再发 Shot |
| Throw | 标枪、投石、手榴弹脱手 | A 编队 B 人 C 弹种 P V。喷火器喷一下：S="flame" F=射程米 V=方向，另外调 `Phys.Heat` |
| Volley | 军官喊齐射，那一刻一次 | A 编队 P 队伍中心 |
| Arrow | 弓队齐射的一声，不是每支箭（每支发 Shot） | A 编队 B 随便一个射手 C 弹种 P V |
| HullHit | 打在车壳上没穿 | A 被打的编队 C 弹种 F 口径毫米 P 弹着点 V 来的速度 |
| HullPen | 打穿 | 同 HullHit；弹孔另记进 `VehRec.Holes`（车身坐标），晚打开的画面靠它补 |
| HullDead | 车不行了，一次 | A 编队 P |
| Cookoff | 弹药殉爆，炮塔掀飞 | A 编队 P。另外调 `Phys.Explode` |
| TrackOff | 履带、轮子断了 | A 编队 P V 朝外 |
| Bail | 车组弃车 | A 编队 P 舱口。之后把活着的人放到车外 |
| AirHit | 打中飞机 | A 编队 B 第几架 P V F 口径毫米 |
| AirDead | 飞机打坏了，开始往下掉，每架一次 | A 编队 B 第几架 P V 当时的速度 |
| Bomb | 炸弹脱钩 | A 编队 B 第几架 C 弹种 P V |
| Eject | 跳伞、弹射 | A 编队 P |
| Break、Rally | 士气垮了、又整好队 | A 编队 P 队伍中心（不填按编队位置算） |
| General | 将军、连长倒下 | A 编队 P |
| Charge | 开始冲锋的那一刻 | A 编队 P |
| Horn | 吹号、敲鼓下令 | A 编队 |
| Cheer | 打赢了欢呼 | A 编队 |
| Scream | 受伤没死的人喊 | A 编队 B 人 P |
| Trumpet | 大象受惊、冲锋时叫 | A 编队 B 象上随便一个人（−1 就是第一头）P |
| Door | 门被撞开、炸开 | A 房屋 P 门口 V 朝里 |
| Kick | 踹门一下（没开） | A 编队 B 人 P 门口 V 朝里 |
| Chip | 命令执行不了，要告诉玩家为什么 | A 编队 C=(int)Why，或者 S=文字。不用 P |

每一发弹丸都要有对应的 Shot、Gun、Launch 或 Throw，不然天上凭空飞出弹来；反过来，发了事件一定要真的 `Phys.Fire`。
## 6. 命令行

```
. D:\Claude\tools\env.ps1                                       # 每个 PowerShell 命令开头都要
dotnet build <工程>\bench\Bench.csproj -c Release -v q --nologo
dotnet <工程>\bench\bin\Release\net10.0\Bench.dll landtest <工程>\data
& D:\Claude\tools\g.ps1 -Dir <工程> -Build -Res 1600x900 map=m095 side=wb:ww,wd:ww 'cam=0,60,200' 'look=0,0,0' 'shot=D:\...\a.png'
```

`g.ps1` 会编译（`-Build`）、运行、过滤输出、超时就停；同时最多 3 个 Godot 在跑，`-Solo` 独占（量帧数时用）。Godot 启动后的参数：

| 参数 | 意思 |
|---|---|
| `dev=类名` | 只跑 `src/Dev` 里的小场景 |
| `map=m000` 或地名 | 直接开一仗。地图表在 `data/land/maps.json`，`ww` 为 1 的是近现代地图 |
| `side=国家:年代[:资金],…` | 各方，2 到 8 个，年代可以不同。例：`fr:nap,wd:ww` |
| `story=waterloo` 或 `story=trafalgar` | 历史战役，`side` 不用写。陆战配 `map=滑铁卢 hour=14 sky=Dull`，海战配 `sea=nap_2` |
| `cam=x,y,z look=x,y,z` | 固定镜头 |
| `shot=路径` | 画到第 `wait`（默认 45）帧存图退出 |
| `bench=秒` | 量帧数后退出 |
| `t=秒` | 先在后台把战斗推进这么多秒 |
| `parts=Sky,Terrain` | 只要这几个部件 |
| `q=0..3` `qfar=0.25..4` `hour=0..24` `sky=Sun/Clear/Dull/Mist/Rain/Snow` `seed=` `pause` `fog` `speed=` | 画质、陆战固定细节距离倍数、时间、天气、种子、暂停、开战争迷雾、倍速 |
| `sea=海图键`（`sea=1` 是第一张） | 直接开一场海战。`side=国家:年代[:资金][/队号][=船型*几条+…],…`，例：`side=xj:w2=xj_yam*2+s_dd*4,xb:w2/2`，写错就报错退出；另有 `min=` 时限分钟、`sep=` 开场距离米、`wind=` 风速节 |
| `ship=第几条,距离,方位,俯角` | 海战镜头对着一条船（方位弧度，俯角度） |
| `stub=名字,…` `vstub=1` `parts=` `viewport=2560x1440` | 海战的哪几个系统用替身；画面用替身；只要这几个部件；量帧数（`bench=`）时按这个大小画 |

## 7. 大乱斗规则

- 2 到 8 方，开局前选人数，默认 2 方（1v1）。每方是“国家 + 年代”，从全部陆战年代里任选，可以重复。不看 `vs/not`，只看 `eras`。
- 能分队（`Team` 相同就是一队，-1 是单独一家）：1v1、2v2、3v3、4v4、一家打几家、各打各的都行。同队共享视野，不互相攻击，一起输赢。
- 一共两队（1v1、2v2、1v3……）：就是普通的两军对战，和同年代的遭遇战同一套摆阵、据点、胜负，遭遇和攻守都能选（`Rule.Meet`、`Rule.Hold`）。同队的几方并排摆在自己那半边。
- 三队以上（`Rule.Brawl`）：绕中心等角分布，中心距 430 米，朝向战场中心，同队的挨在一起。摆阵时转动整圈角度，挑互相看得见最少、最少落水的一个。中央有一个据点：在场分量 = 该编队的造价 × 剩余比例 ÷ 自己开战时的总值，某一队的分量超过其余之和的 1.7 倍并且守满 90 秒就赢。给出完整名次。
- 默认资金：2–3 方 10000，4–5 方 8000，6–8 方 6000，每方可以分别改。编队上限按各自年代（16 或 26）。全场超过 12000 人时按比例缩小 1914 年以前各编队的人数。任何地图都能选。
- 摆阵：每方用自己年代的摆法（1914 年以前成列，以后散开）。两队对战时只要有一方是近现代，两边的摆阵区就用近现代的远近。
- 战斗力是“现在的值 ÷ 自己开战时的值”，所以年代之间不用比价钱；一队的战斗力是队里各方的平均。各方按自己年代的线算垮（1914 年以前 .34，以后 .30），垮了剩下的编队溃散。只剩一队时结束；到时间，战斗力高的赢。
- 不搞开局保护，不缩短武器射程，不按年代补贴资金。跨年代不公平是故意的。
## 8. 写法

- 和现有代码一样：紧凑、短名字、中文短注释只说“为什么”和单位。不留 TODO、占位、假数据、注释掉的代码。
- 不许悄悄吞掉错误：数据缺了就抛异常或者在加载时打印清楚。
- 测试写成 `bench` 命令：失败时返回非 0，一分钟内跑完，输出能看懂的数字。
- 界面文字用中文，平实。英文译文另外放，见第 10 节。

## 9. 海战

规则、分工、线程规则、事件和命令表都在 `docs/spec/naval/teams.md`；有矛盾时以 `docs/spec/naval/decisions.md` 为准。这里只说和陆战怎么分。

- **两套模拟，一套物理。** `SeaBattle`（`sim/Sea/Core/SeaBattle.cs`）和 `Battle` 互不引用。共用的是 `Drag`、`Terminal`、弹药表、`Rand`、事件和天气的类型；这些文件只许加，陆战的结果不许变（`phystest same` 的三个哈希）。
- **步长不同。** 海战 `SeaC.DT = .1` 秒，陆战 `C.DT = .05` 秒。海战倍速 1、5、10、20、30，默认 10；算不过来时 `SeaHost` 自己降速，`Actual` 是真正跑到的倍速。
- **和陆战同样的规矩**：串行并行结果一样、每步不分配内存、随机数只从 `Rng` 来、伤害只有一个入口（`SeaOut.Hurt`）。多一条：同一步的伤害先收集、步末按船一次结算，船号小的不占便宜。
- **九个系统可以单独换**：`SeaParts` 里先装替身，各组在自己目录里实现对应的 `partial … Reg` 换成正式的。`stub=guns` 能把某一样换回替身，用来分清是谁的错。
- **浪是纯函数**（`sim/Sea/Waves.cs`），模拟、画面、着色器（`shaders/sea_wave.gdshaderinc`）用同一条式子，跟战场时间走。船的升沉和摇摆由模拟算好，画面只插值。
- **画面两个 Stage**：`Stage`（陆战）和 `SeaStage`（海战）都实现 `IScene`。天空、粒子、灯只认 `IScene`，声音用 `Ear`。改这些共用部件要两边都看。`SeaStage` 打开时把远裁面放远（`Lens`），关掉时还回去。
- **界面一个 Shell**：`Shell.Now` 是正在打的那一场（`IPlay`），`Shell.OnSea` 说明这页是海战的。`Shell.Play` 只指陆战那一种。海战那一半在 `src/Ui/Sea/ShellSea.cs`。
- **坐标和陆战一样**（x 东、z 南、y 上，朝向前方 `(sin, cos)`），原点在战场中心，平均水面 y = 0。船坐标 +x 左舷、+z 船头，原点在船中的设计水线。船的质量用吨。
- **自检**：`seatest`（合同，每次合并都跑）、`searun side=fr:nap,gb:nap say=1`（看一场仗的过程）、`dev=SeaUiTest out=目录`（开画面走一遍界面流程）。

## 10. 界面语言

- 代码、数据、事件、存档里一律是中文，**不写英文分支**。显示时才翻：`Lang`（`sim/Text/Lang.cs`，纯 C#）查表，`Tongue`（`src/Ui/Tongue.cs`）把它接进 Godot 的翻译，所以 `Label`、`Button`、提示框自己就会变。
- 自己用 `DrawString` 画的字 Godot 不管，要写成 `Lang.T("…")`；量宽度时也量翻过的。卡片上的部队名用 `Tongue.Short`，搜索用 `Tongue.Has`（中英文都能搜到），会断行的长提示用 `Tongue.Wrap`。
- 比较、存盘、查表只能用中文原文，不许拿译文去比。
- 译文在 `data/lang/en/*.json`，`"中文": "English"`。带变化部分的写 `{0}`，写法在 `Lang.cs` 开头和 `docs/en/TRANSLATING.md`（术语也在那儿）。一整句没有译文时会按标点拆开逐段翻，翻不出来就显示中文。
- 查缺：`Bench.dll langtest` 查规则和数据；`dotnet run --project tools/lang -c Release -- check` 连代码里的字一起查，`missing 表.tsv` 列出缺的，`merge 表.tsv 译文.tsv 文件.json` 收进去，`try en '一句话'` 看翻成什么。界面自检加 `lang=en` 会在退出时报出缺的译文，加 `words=文件` 把显示过的每一句和译文倒出来。
- 命令行 `lang=en` 或 `lang=zh` 只管这一次，不改用户的设置。`data/` 在本机被排除在 git 外，新加的语言文件要 `git add -f data/lang`。
- 再加一种语言：建 `data/lang/代码/`，在 `Lang.All` 里加一行，按上面的办法补齐；设置页和主菜单的按钮现在只按中英两种写，要改成列表。

## 11. 地图的修正

`data/land/mNNN.land`、`.view` 是从网页版烘焙来的，**不改文件**，读进来以后在内存里改。顺序在 `LandData.Mend()`（`sim/Land/LandData.Mend.cs`）：挪位置不对的东西 → 桥对准河道和路 → 顺路 → 补房子和城墙（`LandData.Fill.cs`）→ 修台地 → 铺桥头 → 把压在路上、水里、桥上的房子挪开 → 修坡 → 重算地面代码 → 修墙顶（`LandData.Wall.cs`）→ 清掉长在房子、路、墙里的树。模拟和画面都走这一份，所以两边永远一致；画面里那几张只管画的图层（踩秃的地、路面）由 `LandData.Tread`、`LandData.Roads` 现算。

- **桥**：桥身和路、和水流方向对齐，两头落在岸上，桥头不高不低接着路。桥身底下有船的是浮桥，船是托着桥面的。
- **城墙**：墙顶能站人。`House.Top` 不是空的就是能上人的墙：走道、垛墙、台阶、城门楼都在 `WallTop` 里，同一道墙的各段串成一个 `WallRun`。人归在一段名下（`M.In`），可以走到同一道墙的别段上，`M.Fl` 一直从名下那段的房基算起。走路、找站位、架云梯在 `Walls.cs`，攻守的命令在 `Chief.Wall.cs`。墙打塌一段，上面的人会掉下来，走道从那里断开。
- **房子**：按年代和地区认样子在 `LandData.Local.cs`（`House.Look`），真正的网格开局时现搭（`src/View/House/Homes*.cs`、`Roofs.cs`、`Ramparts.cs`、`Ladders.cs`），不进数据包。加一种样子：`LookOf` 认出来，`Homes` 里加一个搭法，材料和门窗高矮写在同一个文件里。
- **俯视图**：选图界面用 `data/land/plan/mNNN.webp`，没有才用 `.view` 里的旧图。改了地图就重拍：`dev=MapShow maps=m000,m001 views=plan hour=11 sky=Sun out=<目录>`，窗口 1240×1240，拍好的拷进 `data/land/plan`。

改完地图要过的检查：`Bench.dll mapcheck`（159 张图：桥、路、房子、墙、树互不相压，门口走得通）、`walltest`（守墙、架云梯、塌墙）、`navtest`、`landtest`、`roomtest`、`presstest`。查一张图用 `mappeek m001`、`mapascii m001`、`wallpeek m038`、`gatepeek m046`、`housepeek m071 105`、`deploypeek m001 t=180`；拍照用 `dev=MapShow maps=m001 views=all,bridge,gate,wall,stair,town,house,look out=<目录>`。
