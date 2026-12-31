# 海战：十组分工和接口合同

先读 `decisions.md`（统一裁定），再读这一份，再读自己那组的规格。这里写的是**谁写哪些文件、谁能在什么时候读写什么、每组交什么**。代码里的类型以 `sim/Sea/Core/` 为准，注释写在字段旁边；这里不重抄签名，只写代码里看不出来的约定。

现在的样子：`sim/Sea/Stub/`、`src/View/Sea/Stub/`、`src/Ui/Sea/SeaPage.cs` 是替身，能搭起一场多方海战、推进、出快照、比哈希，在 Godot 里看到方块船在真的浪上走，从菜单走完一整场。替身的数字不作数。各组把自己那几样换成正式的，别的先不动，所以第一天起每组都能单独跑、单独测。

## 1. 文件归谁

一个文件只有一组能改。目录还不存在的自己建（git 不记空目录）。

| 组 | 独占的代码 | 独占的数据和工具 | 自检（`bench/`） |
|---|---|---|---|
| 1 data | `sim/Sea/Data/` | `phys/sea/*.json`（`people.json fit.json` 除外）、`data/sea/db.json maps.json text.json`（船型、海图的说明）、`tools/sea/export/` | `SeaDataTest.cs` |
| 2 hull | `sim/Sea/Hull/` | `data/sea/ship/ air/ tex/`、`tools/sea/bake/` | `SeaHullTest.cs` |
| 3 damage | `sim/Sea/Harm/` | `phys/sea/fit.json`（按试验拟合的数，见第 2 节） | `SeaHarmTest.cs` |
| 4 move | `sim/Sea/Move/` | — | `SeaMoveTest.cs` |
| 5 guns | `sim/Sea/Guns/` | — | `SeaGunsTest.cs` |
| 6 under | `sim/Sea/Under/` | — | `SeaUnderTest.cs` |
| 7 air | `sim/Sea/Air/` | — | `SeaAirTest.cs` |
| 8 mind | `sim/Sea/Mind/` | `phys/sea/people.json`（人的因素，第一版由 1 组导出，合并以后归 8 组） | `SeaMindTest.cs`、`SeaCalib.cs` |
| 9 view | `src/View/Sea/`（`Stub/` 除外）、`src/View/Audio/`、`src/Dev/Sea*View*.cs` | `shaders/sea_*`（`sea_wave.gdshaderinc`、`sea_mark_*`、`sea_stub_*` 除外） | `dev=SeaViewTest` |
| 10 ui | `src/Ui/`、`src/Dev/SeaUiTest.cs`、`sim/Sea/Ui/`（不碰 Godot 的那一半：文字怎么拼、按钮该写哪一档、战报怎么算） | `data/sea/text_ui.json`、`tools/sea/text/`、`shaders/sea_mark_*` | `SeaUiTextTest.cs`、`dev=SeaUiTest` |

9 组再分三队，都从 `src/View/Sea/Reg.cs` 接上（谁都不改它）：**viewsea** 管 `src/View/Sea/Water/`、`SeaStage.cs SeaCam.cs SeaSky.cs`、`shaders/sea_water* sea_coast* sea_deep* sea_foam*`（Sky Water Coast Deep Wake）；**viewship** 管 `src/View/Sea/Ships/`、`shaders/sea_ship* sea_sail* sea_oar* sea_crew* sea_plane*`（Ships Wreck Crew Planes）；**viewfx** 管 `src/View/Sea/Fx/`、`src/View/Audio/`、`shaders/sea_fx* sea_smoke* sea_spout*`（Fx Sound）。

`bench` 只引用 `sim/`，够不着 `src/`：10 组要在命令行里自检的东西都写在 `sim/Sea/Ui/`，画面只管摆。

**谁都不许改、要改找合并的人**：`sim/Sea/Core/`、`sim/Sea/Waves.cs`、和它逐项相同的 `shaders/sea_wave.gdshaderinc`（改一边船就不贴水面）、`sim/Sea/Stub/`、`src/View/Sea/Stub/`、`tools/export-windows.ps1`、`bench/SeaTest.cs`、`bench/SeaField.cs`、`src/Main.cs`、`src/View/Scene.cs`、陆战的全部文件（`sim/Phys`、`sim/Core` 等共用文件只许加，由合并的人加）、`docs/ARCHITECTURE.md`、`docs/API.md`、本文件。缺接口时先在自己的 partial 里加，说清要什么，由合并的人搬进 Core。

资料、状态、事件、池子里的东西、快照、开场设置全是 `partial`，字段直接加在自己目录里。结构体在合同里已经标了 `[StructLayout(LayoutKind.Auto)]`，自己那一处**不要再标**（标两遍编不过）；自己新写的结构体要分几个文件时，只在一处标，不标会报 CS0282：

```csharp
namespace Era.Sim.Sea;
public partial struct Msl { public float MyThing; }
public sealed partial class SeaGun { public float MyRate; }
```

`src/View/Sea/SeaStage.cs`、`SeaCam.cs`、`SeaSky.cs` 归 9 组，但别组用到的公开成员不许改名、改含义。`src/Ui/` 里陆战页面的行为不许变。

注意：
- **海战的自检不许叫 `navtest`**：那是陆战寻路的自检。规格里写的 `navtest`、`navuitest`、`NavalData`、`ShipModel` 一律换成上表的名字。
- `.git/info/exclude` 里有 `/data`，加新的数据文件要 `git add -f data/sea/...`，提交前用 `git status --ignored data/sea` 看一眼有没有漏。
- 每组再写自己的文件时，类名前面带 `Sea` 或自己组的词，不要和 `Era.Sim` 里已有的 `Battle Unit Shot Craft…` 撞。

## 2. 怎么接上去

合同文件全是 `partial`，各组在自己目录里写一个 `Reg.cs` 就接上了，不用改合同：

```csharp
// sim/Sea/Move/Reg.cs
namespace Era.Sim.Sea;
public sealed partial class SeaParts { static partial void MoveReg(SeaParts p) => p.Motion = new Motion(); }
public sealed partial class SeaShip { public float MyThing; partial void MoreMove() { MyThing = 1; } }        // 自己要多记的东西
public sealed partial class SeaSnap { public float[] Mine = []; partial void TakeMove(SeaBattle b) { /* 抄给画面；数组重用 */ } }
```

| 组 | 登记 | 装什么 | 还要实现的 partial |
|---|---|---|---|
| 1 | — | — | `SeaDb.Load`、`SeaDb.MakeKit`；`SeaShip.MoreData`、`SeaSnap.TakeData` |
| 2 | `HullReg` | `p.Hulls` | `MoreHull`、`TakeHull` |
| 3 | `HarmReg` | `p.Shots`、`p.Harm` | `MoreHarm`、`TakeHarm` |
| 4 | `MoveReg` | `p.Motion` | `SeaMap.Gen`；`MoreMove`、`TakeMove` |
| 5 | `GunsReg` | `p.Guns` | `MoreGuns`、`TakeGuns` |
| 6 | `UnderReg` | `p.Sense`、`p.Under` | `MoreUnder`、`TakeUnder` |
| 7 | `AirReg` | `p.Air` | `MoreAir`、`TakeAir` |
| 8 | `MindReg` | `p.Mind` | `SeaSkirmish.FillX SpanX UnfitX DeployX ScenarioX`、`SeaOrders.SplitX`；`MoreMind`、`TakeMind` |
| 9 | `SeaViewParts.ViewReg` | `p.Sky Water Coast Deep Ships Wake Wreck Crew Planes Fx Sound` | — |
| 10 | `SeaViewParts.UiReg` | `p.Marks`（画在海上的线、圈、航迹） | — |

**数从哪来**：`SeaDb.Load`（1 组）读完以后，合同统一盖四份表，谁的数谁自己改，不用找别人：

| 表 | 归 | 写法 |
|---|---|---|
| `phys/sea/people.json` | 8 | `{"nap":{"*":{"Skill":.6},"gb":{"AimErr":.8}}}`：年代 → 国家（`*` 是全体，先盖）→ `Navy` 的字段名 |
| `phys/sea/fit.json` | 3 | `{"ammo":{"弹种":{F Nx CosMin Graze TBreak Dive}},"steel":{"钢种":{S OakA OakB}}}`，别的字段不收 |
| `data/sea/text.json`，再 `text_ui.json` | 1，10 | 键 → 一句话，后读的盖前面的 |

键或字段写错当场报错；还是样船时，对不上的键跳过，所以真数据来以前就能先写。木料的阻力系数取 `Db.WoodOf(钢种)`，没写就是橡木。

**要加一个人的因素**：在自己目录里写 `partial class Navy` 加字段（倍数初值 1），`people.json` 就能按字段名写它，规则里读 `s.K.N.字段`，不用找 1 组。随年代变的基数已经由 `MakeKit` 乘好、放在 `ShipKit` 里的：`AimErr`（人的瞄准误差，弧度，加在炮自己的 `Disp` 上，平方相加）、`OpenFire`（最远开火距离）、`Crowd`（多近算被围住）。

一组的东西很多时，自己的系统里再分小类，由它按次序调。不要往 `SeaParts.All` 里加新的系统。

查问题的开关：`SeaParts.Stubs = "guns,mind"`（命令行 `stub=guns,mind`）把这几样换回替身，`all` 全换回；`SeaDb.ForceStub`（`seatest stubdb`）强制用样船；`sea=… vstub=1` 画面用替身。替身类没有封死，自检里可以继承它只改一个方法。

## 3. 一步的次序

`SeaBattle.Step()`，一步 .1 秒。每一段里九个系统的先后固定：Sense、Mind、Air、Under、Guns、Motion、Shots、Harm。**并行段收完以后才收拢 `SeaOut`**，按主线程、船号 0、1、2… 的次序，所以结果和线程无关。

| # | 段 | 线程 | 做什么 |
|---|---|---|---|
| 0 | 开头 | 主 | `Tick++`，算浪的相位 `Ph`，每条船 `Q = P`、`A0 = A`，重建 `Near` 用的粗格子，执行命令 |
| 1 | `Begin` | 逐个 | 4 组写 `B.Wind` |
| 2 | `Look` | 并行 | 6 组：本船看见了什么，记在自己的数组里 |
| 3 | `Looked` | 逐个 | 6 组：合进接触表 `Know`，按通讯延迟报给同队 |
| 4 | `Chief` | 逐个 | 8 组：每方 10 秒一次，各方错开 |
| 5 | `Think` | 并行 | 8 组：舰长写 `Plan`（2 秒一次，用 `B.Due`）；4 组：引水写 `Helm` |
| 6 | `Arm` | 并行 | 7 组先（`Duty`、防空、导弹），6 组（鱼雷、深弹、烟），5 组（炮、弓弩、枪） |
| 7 | `Move` | 并行 | 4 组：写 `P Way Vel`；段末主循环把 `A` 算好 |
| 8 | `Touch` | 逐个 | 5 组先（钩住、过人、夺船），4 组（船碰船、撞角、搁浅；把碰上的放进 `B.Hits`） |
| 9 | `Fly` | 逐个 | 7 组（飞机、导弹），6 组（鱼雷、水雷、深弹、烟团），5 组（落水的人），3 组（弹丸）。各自里面用 `B.Par` 飞，再按（时间，编号）逐个结算 |
| 10 | `Settle` | 并行 | 只有 3 组：这条船这一步挨的全部伤害，一次结算 |
| 11 | `After` | 并行 | 3 组：进水、稳性、火、抽水；5 组：装弹的人、士气、投降；其余各管自己那块的恢复 |
| 12 | 收尾 | 主 | 池子清掉没了的；每 1 秒 `Judge`（8 组）；每 5 秒记一次战力折线 |

几个后果，写的时候要记住：
- `Touch` 里 5 组在 4 组前面，看到的 `B.Hits` 是空的（段开头才清）。接舷要用“这一步碰上了谁”时，在 `Fly` 里看 `B.Hits`。
- `Settle`、`After` 里造成的伤害（殉爆、引燃邻舱、火烧到弹药库）进下一步的桶，不会在一步里连环递归。
- 第 6 段放出去的弹丸在第 9 段就飞；它的 `Wait` 是这一步里推迟几秒出膛，用来把一舷几十门错开。
- 7 组的导弹、炸弹打到船跟前时，在自己的 `Fly` 里直接 `B.Shots.Add(...)`（`Ammo` = `SeaMsl.Ammo` 或 `PlaneDef.BombAmmo`，`Arm` = `Weap.Missile` 或 `Bomb`），同一步里 3 组接着飞、接着穿甲。不要自己写穿甲。

## 4. 线程和读写规则

**并行段**（每条船一个任务）里只许写三样：这条船归自己组管的块、自己系统的数组里这条船那一格、传进来的 `o`。**逐个段**里可以改自己管的任何船、往池子加减。

| 块 | 谁写 | 在哪几段写 |
|---|---|---|
| `Plan`（放鱼雷的命令也在里面） | 8 | `Chief`（司令可以直接写自己那方各船的）、`Think` 只写本船的、`Command` |
| `Helm` | 4 | `Think` |
| `P A Vel Way` | 4 | `Move`、`Touch`（改完 `P` 要自己重算 `A`） |
| `F Comps Masts Parts W Str` | 3 | `Settle`、`After` |
| `Mnt` 里 `Port Casemate Pivot Turret Open Ballista`，以及 `Duty == 0` 的 `AaGun` | 5 | `Arm`、`After` |
| `Mnt` 里 `Rail Vls Sam Ciws` 和 `Duty == 1` 的炮；`Duty` 本身 | 7 | `Arm` |
| `Mnt` 里 `Tube Charge Hedgehog Rocket` | 6 | `Arm` |
| `Men Deck Posts` | 5 | `Arm`、`Fly`、`After` 只写本船；跨船的（过人、押船、记回死伤）只在 `Touch` |
| `Links` | 5 | 只在 `Touch` |
| `Sub Eye` | 6 | 只在 `Move`（或 `Looked`）。`Look Think Arm` 里别的线程正在读它们，在那几段决定的事先记在自己的数组里 |
| `Know` | 6 | 只在 `Looked` |
| `Air` | 7 | `Arm`、`Fly` |
| `Own` | 5 | 只在 `Touch`（逐个段），因为并行段里大家都在读它 |
| `S` | 沉没、自沉：3；降旗、被夺：5；脱离：8 | 3、5 在 `After` 或 `Touch`，8 在 `Judge`。改完叫 `B.Leave(s)`（降旗后还在水上的也要叫） |
| `Tally` | 谁造成的谁记 | 并行段只许记自己这条船；逐个段随便 |
| 池子 `Shots` | 3 飞、清 | `Fly`；谁都能往 `o.Shot` 加 |
| 池子 `Torps Mines Charges Clouds` | 6 | `Fly`；谁都能往 `o` 加 |
| 池子 `Msls Planes` | 7 | `Fly` |
| 池子 `Rafts` | 5 | `Fly` |
| 池子里每件的 `Seen`（哪几队发现了它） | 6 | 只在 `Looked` |
| `B.Wind` / `SeaFac.Str Out OutAt Place` | 4 / 8 | `Begin` / `Judge` |

上层零件 `Parts`（编号同 `H.Parts`）：`Down` 是 1 时雷达、测距仪、指挥仪不能用，2 是塌了，`Ray Walk` 要跳过它，画面要拆掉它。6、7、5 组用传感器和指挥仪以前先看这里，不看事件。

**人账**。人永远记在开局那条船的 `Crew` 上，`All = Fit + Hurt + Dead + Sea + Taken + Left + Away`；`Away` 是在别人船上的（跳帮的、押船的）。别船来的人看这条船的 `Deck.Men[方]`，几方都放得下。
- 跳过去：来源船 `Fit → Away`，对面 `Deck.Men[方]` 加、`Link.OnA/OnB` 加。钩子断了人还没回来的，那条 `Link` 留着，直到两个数都归零。
- 在对面死伤：3 组在 `Settle` 里只减 `Deck.Men[方]`、加 `Deck.Lost[方]`（并行段不许写别的船）；5 组在下一步的 `Touch` 里按 `Link` 和 `Deck.From` 记回来源船的 `Away → Dead Hurt`，再把 `Lost` 清零。
- 夺船：原来的人 `Fit → Taken`，夺船的人留在 `Deck.Men[Own]`、来源船的 `Away` 里；夺回来再 `Taken → Fit`。
- 现在能干活的人一律用 `s.Hands`（自己船员加押船的），不用 `Men.Fit`。
- 任何时候，全场 `Away` 的和等于全场 `Deck.Men + Deck.Lost` 的和。`seatest book` 每步查。

**例外只有一条**：`Settle` 只有 3 组跑，所以挨打的后果全由它写——炮座的 `S Hurt Crew Barrels`、`Men` 的死伤、`Deck`、`Air.Hurt`、`Posts`、`Sub` 的毁坏都在这里改，别组的 `After` 看到的就是改过的。平时这些块还是归上表那一组。

读别的船：
- `Q A0`（上一步的位姿）、`T H K Set Fac Team`、`Know`：任何时候都能读。
- `P A Vel`：第 2 到 6 段等于上一步的，能读；第 7 段（`Move`）**不能读**别人的；第 9 段以后能读。
- 别的块：查上表，正在写它的那几段里不能读别人的。拿不准就读 `Q`，或者挪到逐个段。
- `S` 在 `After` 里会变，并行读别人的 `Here Alive Fights` 只许在第 2 到 9 段。

其他：
- 随机数只从 `B.Rng(编号, Use.Sea…, 第几次)` 来。同一步、同一编号、同一用途要抽好几回时，第三个参数不能相同；`Use` 里海战一段每组用自己的，不够找合并的人在末尾加。
- 每步都走的地方不许分配内存：不写会捕获变量的 lambda（委托在 `Start` 里存好）、不用 LINQ、不拼字符串（`Ev.S` 只在一场几十次的事件里用）、不 `new` 数组。`seatest alloc` 会查。
- 敌友只问 `B.Foe`，某条船现在属于哪队问 `B.TeamOf(s)`（`s.Team` 是开局的，被夺以后不变）。不许出现 `1 - side`、长度 2 的数组。
- 规则里不许写年代键、国家键，要看船自己的 `K`（`ShipKit`）、炮、弹、传感器。没有这种设备就是 0 或 null，不给默认值。`seatest src` 只放过 `sim/Sea/Data/` 和文件名带 `Setup`、`Scenario`、`Kit` 的文件。
- 静态的可变变量不许有：两场仗会互相影响。只读缓存用 `ConcurrentDictionary`，算出来的值和谁先算无关。
- 看敌船不许直接读它的 `P Under S…`——算弹丸命中、碰撞、爆炸这些物理除外。**舰长、火控、鱼雷解算、导弹中段**问 `B.Sys.Sense.Knows(s, 敌船, out c)`：自己看见的马上有，队友看见的要等旗号或电报传到这条船；`Sees(s, 敌船)` 只问自己看见没有。**司令、快照、小地图**看全队的汇总 `B.Of(队, 船)`、`B.Know`。
- 能不能用炮打看 `c.Sub` 和 `B.Fresh(c)`：`Sub` 是知道它在水下，深弹、鱼雷才打得着，深度用 `c.Depth ± c.DepthErr`。
- 执行命令（`Command`、`Wing`）时可以抽随机数、用 `Due Near Fresh`：暂停时宿主先走到下一步的开头再执行，和重放时完全一样。

## 5. 单位、坐标、编号

- 米、秒、千克、焦、弧度。**船的质量和进水用吨**，抽水机是吨每小时。只有界面上换成节、链、公里。
- x 东、z 南、y 上，平均水面 y = 0。朝向 h 的前方是 `(sin h, cos h)`；罗盘方位换算用 `SeaM.Compass / ToCompass`。
- 船坐标：原点在船中、设计水线、中线；+x 左舷、+y 上、+z 船头。`Pitch > 0` 埋首，`Roll > 0` 右舷下沉。船坐标和世界互换只用 `Axes`（`s.A.World / Local`），不自己写三角函数。
- 炮座的 `Yaw` 是船坐标：船头 0，左舷为正。`El` 是对甲板的仰角，瞄准要减掉船摇。
- 弹种、爆炸编号全程序一套：小于 `SeaC.AmmoBase`（4096）是陆战弹药表的（弓箭、弩、火枪直接用），往上是海战的。取用一律 `Db.AmmoOf(id)`、`Db.BurstOf(id)`。
- 炮座编号：事件和界面里用“这条船的第几座”；快照的 `M[]` 和 `SeaStage.Mount(k)` 用全场编号 `s.MO + 第几座`。同一座炮，`HullDef.Mounts`、`SeaBattle.Mounts`、`ShipPack` 的 `Which`（= `MountDef.Group`）三处对得上。
- 池子里的东西（弹、雷、机、弹……）的 `Id` 从 1 起，从不复用，按它升序排好，用 `Find(id)` 查。没有就是 −1。
- `SeaShot.Ship` 是谁打的（−1 飞机打的），`Plane` 是哪架飞机打的（−1 不是飞机），`Tgt` 是瞄着哪条船。
- 时间：`B.T` 战场秒。画面里 `SeaStage.T` 是插值后的战场时间，`SeaStage.Clock` 是画面时间。**弹丸、雷、导弹、飞机、浪、船按 `T`；烟、水柱、火光、灯按 `Clock`**（10 倍速时只快 1.6 倍，否则一闪就没）。

### 事件表

`EvT` 从 `Broadside` 到 `SeaEnd`。没填的编号一律 −1；`Fac` 没填是 255；`P` 是世界坐标，**`ShipHole`、`HullHit`、`Planks`、`DeckHit` 的 `P V` 是船坐标**（船开走了、换了画质，洞还在船上；画面用 `S.Where(e)` 换）；`Time` 由收拢时填，要在一步里分先后就自己填。`SeaEnd` 只是末尾的记号，不发。事件只给画面、声音、战报用，规则不许靠它传话。

**“放出去了”的事件要真编号**：东西放进 `o` 的时候还没有编号，紧接着写 `o.Go(EvT.TorpGo, PoolK.Torp, …)`，收拢的人把 `B` 填成池子里的真编号。`TorpGo MslGo ChargeGo MineLay CatShot ManOver` 都这样发，不自己填 `B`。

**谁看得见**（`S.Show(e)` 已经照这个写好，画面、声音、战报都先问它，不自己查 `Seen[e.A]`：`A` 不一定是船，会越界）：

| 看谁 | 事件 |
|---|---|
| 船 `A` 看得见（`A` = −1 时改看地点） | 没列在下面的都是：开炮、打穿、着火、断桅、放烟、沉没…… |
| 两条船看得见一条就行 | `Ram Bump Grapple Ungrapple BoardGo Taken` |
| 只看地点：我方有船在能见度和地平线以内 | `Splash Boom Airburst UnderBoom MineBlow ChargeBlow TorpDud MslDead MslMiss Bomb PlaneLost Ditch`。视距外的敌舰打过来的水柱要看得见 |
| 船看得见，或者地点看得见 | `TorpHit MslHit` |
| 我方放的，或者那一件的 `Seen` 有我方那一位 | `TorpGo MineLay`；`MslGo` 还可以是船看得见 |
| 只给我方 | `Contact Lost`（`C` 是我方那一队）、`Signal Lock Jam`（我方的船）、`Msg`（`Fac`） |

| 事件 | 谁发 | A | B | C | F | G | 其他 |
|---|---|---|---|---|---|---|---|
| `Broadside` 一舷齐放 | 5 | 船 | +1 左舷 −1 右舷 | 弹种（混着 −1） | 响了几门 | | P 这一舷中点；每舷每步最多一条 |
| `Gun` 单座炮开火 | 5、7 | 船 | 第几座 | 弹种 | 几管 | | P 炮口、V 弹的初速、Fac；`Port` 炮不发，归 `Broadside` |
| `Volley` `Arrow` 火枪、弓弩齐放 | 5 | 船 | ±1 舷 | 弹种 | 几支 | | V 方向 |
| `Ciws` 近防、小高炮一阵 | 7 | 船 | 第几座 | 弹种 | 几发 | 目标多远 | V 方向；一阵一条，不是一发一条 |
| `ShipHole` 打穿 / `HullHit` 没穿 | 3 | 挨打的船 | 舱 | 弹种 | 口径毫米 | 炸了几千克 TNT | **P V 船坐标**，V 弹来的方向；Fac 谁打的。船壳上每开一个洞都要发，撞角、鱼雷、水雷、触礁开的也要（弹种 −1，口径写洞的直径毫米），不然画面没有洞 |
| `DeckHit` 甲板冲击与补板 | 3 | 挨打的船 | 下方舱或 −1 | 破口编号或 −1 | 破口半径（米） | 熏黑半径（米），补板时取负 | P 是船坐标。同船同编号的活动破口只留最新形状。半径为零时仅有冲击痕。0–31 属于飞行甲板，32–55 属于普通钢甲板。 |
| `Splash` 落水 | 3、7 | 打的船 | 瞄的船 | 弹种 | 弹重千克 | | |
| `Boom` `Airburst` 水面、空中炸开 | 3、7 | 弹种 | | | 千克 TNT | | 和陆战同一个含义 |
| `ShipHurt` 上层零件坏了 | 3 | 船 | `H.Parts` 第几个 | 1 坏 2 塌掉 | 剩几成 | | |
| `MountOut` 炮座坏了 | 3 | 船 | 第几座 | `MState` | 炮座重千克 | | `Gone` 时画面让它飞出去 |
| `Flood` 一个舱开始进水 | 3 | 船 | 舱 | | 破口平方米 | | 每舱一次，堵住以后再破可以再发 |
| `List` 歪过一档 | 3 | 船 | 第几档 1–4 | | 横倾弧度 | | 10、20、30、40 度 |
| `MastFall` | 3 | 船 | 第几根 | `MastS.Down` | 倒向（船坐标角） | | P 断口 |
| `SailTear` | 3 | 船 | 第几根 | | 撕掉几成 | | |
| `OarShear` | 3 | 船 | ±1 舷 | 谁撞断的 | 断几成 | | |
| `RudderOut` `EngineOut` | 3 | 船 | 0 坏了 1 卡住 2 修好 | | 剩几成 | | |
| `Fire` `FireOut` 船上起火、扑灭 | 3 | 船 | 舱（−1 露天） | | 火势 0..1 | | |
| `Magazine` 弹药库炸了 | 3 | 船 | 舱 | 谁打的 | 千克 TNT | | |
| `Breakup` 断成两截 | 3 | 船 | 谁打的 | | 断在船长几成 −1..1 | | |
| `Sinking` 开始沉 / `Sunk` 没了 | 3 | 船 | 谁打的 | `Fate` | `Sunk`：没离开的人数 | | |
| `Ram` 撞角 / `Bump` 擦碰 | 4 | 撞的船 | 被撞的船 | | 相对速度 | 破口平方米 | V 从 A 指向 B |
| `Aground` / `Afloat` | 4 | 船 | | | 当时的速度 | | |
| `Grapple` / `Ungrapple` | 5 | 船 | 船 | | | | |
| `BoardGo` 跳帮 | 5 | 出人的船 | 被跳的船 | | 过去几个人 | | |
| `Taken` 被夺 | 5 | 船 | 夺它的船 | 原来哪方 | | | Fac 新主人 |
| `Strike` 降旗 / `Scuttle` 自沉 | 5 / 3 | 船 | 向谁 | | | | |
| `Withdrew` 脱离 | 8 | 船 | | | | | |
| `TorpGo` | 6、7 | 船 | 雷编号 | 型号 | | | V；飞机扔的 A = −1 |
| `TorpHit` / `TorpDud` | 6 | 挨打的船 | 雷编号 | 型号 | 千克 TNT | 离壳几米 | `TorpDud` 跑完沉底时 A = −1 |
| `MineLay` / `MineBlow` | 6 | 布的 / 触的船 | 雷编号 | 型号 | 千克 TNT | | |
| `ChargeGo` | 6 | 船 | 编号 | 型号 | 一次几枚 | | V |
| `ChargeBlow` / `UnderBoom` | 6 / 3 | 船 | 编号 | 型号 | 千克 TNT | 多深 | `UnderBoom`：近失弹等其他水下爆炸 |
| `Dive` / `Surface` | 6 | 船 | | | 要去的深度 | | |
| `Smoke` 放烟、停烟 | 6 | 船 | 1 开始 0 停 | | | | |
| `Ping` 声呐一响 | 6 | 船 | 找到的船 | 吊放的飞机编号 | 多响 | | |
| `Contact` 第一次发现 / `Lost` 丢了 | 6 | 被看见的船 | 看见它的船 | 哪一队 | | | Fac 看见的那条船归谁 |
| `MslGo` | 7 | 船 | 导弹编号 | 型号 | 1 防空 0 反舰 | | V；飞机打的 A = −1 |
| `MslHit` | 7 | 打中的船 | 导弹编号 | 型号 | 千克 TNT | 打中的飞机或导弹编号 | 打天上时 A = −1 |
| `MslDead` 被打掉 / `MslMiss` 落空 | 7 | 谁打的 / 原来的目标 | 导弹编号 | 型号 | | | 每枚反舰导弹恰好一个结局 |
| `Lock` `Jam` | 7 | 船 | 导弹编号 | | | | |
| `Chaff` | 7 | 船 | | | | | |
| `CatShot` / `Trap` | 7 | 母舰 | 飞机编号 | 型号 | 0 弹射 1 滑跑 2 垂直 / 0 好 1 摔了 | | |
| `Bomb` 投弹 | 7 | 目标船 | 飞机编号 | 弹种 | 千克 | | |
| `PlaneLost` / `Ditch` | 7 | 谁打的 | 飞机编号 | 型号 | 机上几人 | | V；Fac 飞机归谁 |
| `ManOver` / `Rescue` | 5 | 船 | `Raft` 编号 | | 几个人 | | |
| `Signal` 旗号、信号 | 8 | 旗舰 | | | | | S 文字 |
| `Msg` 只给界面 | 谁都行 | 船 | | | | | S 文字，Fac 给谁看 |
| `Over` | `B.End` | 赢的队（−1 平） | | | | | S 为什么 |

### 命令表

`SeaOrder.C < Launch` 由 `SeaMind.Command` 执行（8 组），往上由 `SeaAir.Wing`（7 组）。`Ship` 是给谁的，`Fac` 是谁下的，执行的人要核对这条船还归他。司令自己下令直接调这两个方法，不走 `B.Order`（会被记进重放）。

| 命令 | 用到的字段 |
|---|---|
| `Free` 交还舰长 `Stop` `Flee` | — |
| `Go` | `X Z`，`HasDir Dir` 到了以后朝哪，`Arg` 队形 `SeaForm`（只有拆命令时看） |
| `Follow` `Attack` `Board` `Ram` | `Tgt` 船号 |
| `Pace` `Fire` `Shell` `Aim` `Msl` | `Arg` 是 `SpeedP FireP ShellP AimP MslP`；`Msl = Named` 时看 `Tgt` |
| `Torp` | `Arg` 0 现在就放，`Tgt` −1 自己挑；1 觉得合适就放；2 攒着只听命令；3 一条不放 |
| `Mine` `Smoke` `Fly` `Radar` `Sonar` `Auto` | `Arg` 0 / 1；`Auto` 是整方交给副官，不看 `Ship` |
| `Dive` | `Arg` 0 浮起 1 潜望镜 2 深潜 |
| `Group` | `Arg` 新的分队号 |
| `Launch` | `Ship` 母舰，`Wing` 哪种（同 `Craft.Role`），`Arg` 几架，`Tgt` 打谁或 −1 去 `X Z` 巡逻 |
| `Recall` | `Ship` 母舰，它的飞机全部回来 |
| `WingHit` `WingGuard` `WingAir` | `Wing` 哪队，`Tgt` 船号；`WingAir` 是飞机编号 |
| `WingPatrol` | `Wing`，`X Z` |
| `WingHold` `WingFree` `WingHome` | `Wing` |

## 6. 每组交什么、用谁的

“能用”只列要特别说的。`B.Db B.Map B.Env B.Near B.Of B.Rng B.Par` 大家都用。

### 1 data
- 交：`tools/sea/export/` 用 VS Code 自带的 Node 离线读网页版表，写出 `data/sea/db.json maps.json text.json`；`sim/Sea/Data/` 读成 `SeaDb` 的数组；`MakeKit` 把船型设备、国家、年代合成每条船一份 `ShipKit`。`phys/sea/` 分开放：`steel.json gun.json ammo.json torp.json mine.json charge.json missile.json air.json sensor.json ship.json`（真实排水量、甲板装甲、钢种）`people.json`。每条都有 `src`：出处，或“估：按什么估”。
- 用：可以上网查公开资料，不许下载文件。网页版的“熟铁毫米”和减半的造价只用来对账。
- **先给**：`gun ammo steel ship` 四张和 `db.json` 的船型、国家。第一次提交就能让 `SeaDb.Real` 为真，数还是估的也行，字段不许空着不说。
- `text.json` 只放船型、海图、国家的说明；界面的文字归 10 组的 `text_ui.json`，不用等谁提键。
- 防空导弹的通道数写 `Store.Channels`（`seatest sys` 查，没写不过），鱼雷的装填写 `ShipType.TorpReload`（秒，0 是海上不能装；潜艇约 130、快艇 10、驱逐舰 20），深弹、刺猬弹、反潜火箭写 `ChargeDef.Reload Min`。
- 只给剧本用的船（s136 s112 s100 s80 s74 s64）标 `ShipType.Scenario`，可以没有国家和造价。
- 海图的 `Vis` 一律写白天的能见度：夜战的图在导出时换算回白天，夜里打几折由 6 组算。
- 编号写错载入时就报：炮用的弹种必须在表里，海战弹的 `Burst` 只能用海战的爆炸表（从 `AmmoBase` 起）。
- 验收：`data.md` 第 12 节全部；`seatest sys hull`；每个数有 `src`。

### 2 hull
- 交：`tools/sea/bake/` 烘 `data/sea/ship/<键>.prc`、`data/sea/air/<Look>.prc`、`data/sea/tex/`，**格式写死在 `sim/Sea/Core/ShipPack.cs`**；`Hulls.Of` 从包里读 `HullDef`，缺包用 `StubHulls.Box`；`Ray Walk CompAt`。
- 炮座一律单座，`MountDef.P` 是**炮耳轴点**，`Group` 对上网格里的 `Which`；雷达、发射架也要有自己的编号。静水表用 `HullDef.Hydro()` 积，网格偏胖时按真实排水量缩放水下部分，让满载吃水等于船型吃水。
- `Ray Walk` 在并行段里每步跑几千次：不分配内存，先盒子后三角，一次 `Ray` 平均不超过 2 微秒。
- 航母要给 `HullDef.Fly`（`DeckDef`）：甲板边线、挡着的上层建筑、升降机、弹射器、着舰点、拦阻网、排位前沿，全在船坐标里。7 组起降、9 组画飞机都只看它；`StubHulls` 现在给的是一块长方形。`seatest hull` 查先后对不对。
- **先给**：四条样船 `b100 xj_yam za_nim my_tri` 的完整包（减面也先在这四条上试），再烘全部。9 组靠这四条开工。这四条的键、国家、年代、主尺度、炮位已经在样船资料里（`side=gb:nap=b100,…`、`xj:w2=xj_yam`、`za:c8=za_nim`、`my:bz=my_tri`），不用等 1 组。
- 验收：`models.md` 第 14 节；`seatest hull`。单文件 ≤ 1 MB，全部 ≤ 90 MB。

### 3 damage
- 交：`Shots`（弹丸飞、射表、`Aim Range At Effect`、入水和跳弹、弹束 `N > 1`）和 `Harm`（结算、进水、稳性、火、弹药库、动力、舵、桅、断裂、沉没、`Condition`、`Str`）。
- 用：`Drag.Step(…, ro, sn)` 加 `Drag.Air`（随高度变稀的空气），`Terminal` 算穿甲（橡木用 `Terminal.Oak`，每种弹自己的 `Nx CosMin Graze FuzeT FuzeMm Dive`），`Hulls.Walk`。不许另写穿甲式子，`seatest src` 会查。
- `Aim` 的 `v` 是**对自己船**的初速（长度 = `v0`），里面按 `v + vs` 飞、算上 `B.Wind`；放出去的弹 `V = v + s.Vel`。`seatest aim` 让两条船都动着、不加散布，真飞一遍，偏不许过 10 米。
- 零件坏了写 `Parts`，再发 `ShipHurt`；船壳上每个洞都发 `ShipHole`（见事件表）。
- 要调的数（钢材的 `S`、木料的 `OakA OakB`、弹的 `F Nx CosMin…`）写在 `phys/sea/fit.json`，不改 1 组的表。
- `HarmK` 里只有已经着起来的火写 `Arm = Fire`。火罐、火船点着的那一下写打过来的兵器：“十五分钟没人打伤过人”（`B.LastHarm`）只认敌人打的。
- `Burst`、`Under` 只在逐个段调；5、6、7 组造成的爆炸都交给它们。
- 沉没要写 `F.Why`、`F.SinkAt`，再改 `S`、叫 `B.Leave`。人怎么离船归 5 组。
- **先给**：`Aim Range At`，别组的瞄准、舰长的距离都靠它。
- 验收：`reuse.md` 9.2、9.3；`rules_sail.md` 16 的 B。

### 4 move
- 交：`Motion`（帆、桨、蒸汽、轮机；转向、横漂；浪里的升沉和摇摆；引水 `Think`；碰撞、撞角、搁浅）、`SeaMap.Gen`（`ai_scen.md` 5.3 的高度场）、`B.Wind` 的小幅摆动。
- `SeaMap.DepthX`：只问一两点有多深，和 `Gen` 同一条式子，不建整张图。选图页一百多张图判“太浅”全靠它；没写以前是老老实实建一张。整张图一律用 `SeaMap.Get(def, r)` 取，用过的留着几张。
- 用：`Env.Waves.Ride`、`HullDef` 的静水表、3 组写的 `F W Masts`（进水、断桅、断桨都会变慢）、5 组的 `Links`（钩住的船一起走）。
- 撞的后果用 `B.Main.Hurt(…, HarmK.Hole / Shock / Oars …)` 交给 3 组。
- `Top Path TurnR` 舰长每次想都调，`Path` 要便宜（缓存走过的路，不分配内存）。
- **先给**：`SeaMap.Gen`，摆船和海岸画面都要。
- 验收：`ai_scen.md` 14 的海图一节（水深差 ≤ .02 米）；`rules_sail.md` 16 的 B；摇摆周期 `.8·B/√GM`（系数 .75–.85），十分钟后停正。

### 5 guns
- 交：全部火炮和弩炮的瞄准、测距校射、装填、选弹；弓弩和火枪（弹束）；接舷、火攻、火船；船上的人、岗位、士气、降旗、弃船；落水的人和救生艇。
- 用：`Sense.RangeErr`、`Shots.Aim / Effect`、`Plan` 的开火命令、`Air` 写好的 `Duty`。炮烟用 `o.Cloud`（`K` = 1）。
- 打谁先问 `Sense.Knows(s, 目标, out c)`：不新鲜的（`B.Fresh(c)`）、`c.Sub` 的不许用炮打。`Aim` 传上 `s.Vel`。
- 人账照第 4 节，每步都要对上。三方以上在一条船上时 `Deck.Men` 各记各的，`Deck.Top` 写谁占上风。
- 接舷一套公式：能拿起武器的人 × 技巧 × 武器 × 士气 × 干舷高差。三方以上缠在一起时在 `Touch` 里一次算完，再定归谁。同队不互夺。
- 验收：`rules_sail.md` 16 的 A、B（炮和接舷），`rules_ww.md` 13 的 C（12–16 公里命中率 2–5%）；守恒每 100 步查一次。

### 6 under
- 交：`Sense`（目视、雷达、电子侦察、声呐一套；同队共享的延迟；最后看到的位置和误差）、`Under`（鱼雷、水雷、深弹、反潜火箭、潜艇、烟幕、`Cover`）。
- `Clouds` 归这组推进和变淡；5 组加炮烟，3 组加船火的黑烟，7 组加箔条。
- `Know` 每条都要填 `At First By Known Err`；眼睛、光学（飞机上看到也算）看见的才更新 `EyeAt`；知道它在水下写 `Sub Depth DepthErr`。**光靠声呐、电子侦察、超视距雷达知道的不更新 `EyeAt`**，画面就不会把真船画出来。丢了接触以后位置按航向航速外推、`Err` 变大，不许偷看真位置。
- 200 条船 8 队是 1600 条接触，看谁先走 `B.Near` 和距离，再查 `Map.Hit` 和 `Cover`；每船每秒只扫一遍（`LookEvery`）。
- `Knows`、`Sees` 在并行段里被 5、7、8 组和自己大量调：只查表，不扫描。自己看见的即时；队友的要过了 `K.CommT`、联络得上（`K.CommR`），位置是报的那一刻的。
- 放鱼雷看 `Plan.Torp TorpAt TorpTgt`：8 组把命令写进去，6 组记住自己办过的 `TorpAt`，看到更大的才放，二十秒放不出去作废。谁都不用写别组的块。
- **先给**：`Look / Looked / Knows / Sees`，没有它别组都瞄不准。
- 验收：`rules_ww.md` 13（声呐 2875 / 1751 米、鱼雷、深弹），`rules_cold.md` 16 的 4、5、9、15；鱼雷每步位移误差 < 1 毫米。

### 7 air
- 交：`Air`：甲板、起降、机群、俯冲和鱼雷攻击、空战、高炮和近防（按弹束密度）、舰空和反舰导弹、干扰箔条、直升机。
- **自动派机全归这组**：巡逻、攻击波、轮番起降、打谁、什么时候回来，都在 `Air.Arm` 里按 `Plan.Fly`、`Plan.Tgt` 和 `Know` 自己决定。8 组只写 `Plan.Fly`（许不许飞）和航母怎么走（离敌多远、什么时候迎风），不下 `Launch`、`Wing…`。
- 停在甲板上的飞机 `DeckP DeckDir` 是船坐标，`P` 仍然是世界坐标，每步跟着母舰算。
- 导弹中段在往哪飞写 `Msl.Aim`，从第几座打出去的写 `Msl.Mount`，还通道靠它。
- 飞机扔的鱼雷 `o.Torp.Add`，以后归 6 组；炸弹、导弹的末端见第 3 节最后一条。
- 每个发射系统的通道数在一场仗里要还得回来；每枚反舰导弹恰好一个结局事件。
- 验收：`rules_ww.md` 13 的空战和高炮，`rules_cold.md` 16 的 1–3、6–8、10–14、17。

### 8 mind
- 交：舰长、司令、玩家命令、`SeaOrders.SplitX`、胜负撤退、配兵、开场距离、“太浅”的理由、队形、特拉法加；`seacalib` 批跑对照 `baseline.md`。
- 用：各系统的查询（`Reach Bears BoardOdds Top TorpReach MslReach Condition See`）。舰长问 `Sense.Knows`，司令看 `B.Of`，都不看敌船的真位置。
- 队形：`SeaFac.Form` 是开场选的（玩家选了自动的，`DeployX` 把算出来的写回 `SeaFleet.Form`），司令照它排。
- 判“太浅”用 `SeaMap.DepthAt`，不建整张图。
- 对照时网页版的秒数乘 2。调的只许是 `phys/sea/people.json` 里人的因素。
- 开场距离：`ui.md` 10.2 的表是网页版的，一战以后要跟着真实射程放大，用首个伤亡时间核对；混合年代取几何平均，半径取最大。
- 验收：`ai_scen.md` 14；`seacalib` 每个年代两边损失比、沉没和被夺比例和基准差 15 个百分点以内；171 种年代配对各 2 个种子都能结束。

### 9 view
- 交：第 2 节表里的十一个部件，镜头、声音（在 `src/View/Audio/` 里加海战那 12 种音色）、着色器。
- 数据只从 `S.A S.B`（快照）、`S.At S.Vel S.Seen S.Mount()`、`S.Events S.Past` 拿。**不许读 `S.Host.Battle` 里会变的东西**（后台线程在写）；`Ships Map Env Hulls` 建好后不变，能读。
- 看不见的敌船（`!S.Seen[i]`）什么都不许漏：船、尾迹、烟、影子、声音、倒影；事件先问 `S.Show(e)`；池子里的东西看 `Seen` 那一位。`Seen` 是**这三秒里亲眼看见**：光听声呐、电子侦察、超视距雷达知道的不算，由 10 组按 `B.Know` 的 `By Known Err` 画标记和误差圈。
- 事件的地点用 `S.Where(e)`。`S.Past` 里的弹孔存的是船坐标，直接贴；太多时只丢小的弹孔，别的一件不丢。
- 上层零件照 `S.B.Parts[S.B.PartAt[船] + 第几个]` 画：坏了熏黑，塌了拆掉。
- 甲板上的飞机（`Deck`、`Taxi`）用 `S.At[Home]` 乘 `DeckP DeckDir`，不插 `P`，不然船一摇它就滑。
- `SeaCam` 的 `Dive Rise Under FollowPlane Plane` 签名和最基本的动作已经有了，10 组照着接按键；水下看见什么、怎么运镜由这组接着写。
- 水面着色器 `#include "res://shaders/sea_wave.gdshaderinc"`，`wa wd ws` 开场设一次，`wp mid` 每帧设（`StubWater.Tick` 就是样子）；坐标相对 `mid`，不然离原点远了会抖。船边水面高用 `S.WaterY`。
- 换画质、晚开画面都要能从 `S.Past` 和快照补出已有的破洞、断桅、残骸。
- 天空、粒子、灯走 `IScene`，陆战也用，行为不许变；声音用 `Ear`。
- 验收：`view.md` 第 20 节；2560×1440 画质 2：同年代整仗 ≥ 144 帧，8 方 200 条 ≥ 60 帧，最坏一帧 ≤ 25 毫秒。替身现在是 1.4 毫秒一帧，这是底。

### 10 ui
- 交：海战遭遇战页（换掉 `SeaPage`）、大乱斗页顶上的“陆战 / 海战”切换、战斗控件、小地图、船况、机群、战报、怎么操作；`Marks` 部件；`brawl_sea` 等存档。
- 入口已接好：`Shell.SeaSetup(brawl)`、`Shell.BeginSea(SeaMatch)`、`Shell.Now`（现在这一场，不分陆海）、`SeaPlay`、`SeaLoader`。`Shell.Play` 仍然只是陆战的，`St` 不加新状态，`OnSea` 说明这页是不是海战。
- 命令档位、目的地、分队看快照：`S.B.S[i].Plan Grp`，`S.B.Auto Form`。停着下命令一两帧就到，时间和位姿不动。`Ships[i]` 里的 `Plan Grp` 后台在改，不许读。
- 余弹：`Torps Ssm Sam Charges` 各是各的。甲板上各方几个人看 `Deck.Men[方]`，`FoeDeck` 是敌对各方合计。
- `Seen` 为假而 `S.B.Know` 里还新鲜的，画标记和误差圈，不画真船，也不能点中。
- `Options.WindKt Sky Hour`、`Side.Form Preset` 已经接到战场里；`Preset` 用 `bal big lite`。写成一行字的阵容用 `SeaSkirmish.Parse`。
- 战斗里问模拟的话用 `S.Host.Ask(b => …, r => …)`：炮够不够得着、鱼雷解、战报明细都这么问，答案下一帧以后回来。下命令用 `SeaPlay.Give`，它会叫 `SeaOrders.Split`。
- 战报折线用 `SeaFac.Curve`，明细用 `SeaShip.Tally`。倍速要显示 `Host.Actual`。
- 验收：`ui.md` 第 13 节（第 1 到 11 条做成 `bench SeaUiTextTest`，开画面的做进 `dev=SeaUiTest`）；陆战 `dev=UiTest scene=flow` 和 `scene=input` 照旧通过。

## 7. 每步的时间

目标：8 方 200 条船、几千发弹、上百架飞机，每步平均 < 2.5 毫秒，最慢百分之一 < 8 毫秒（20 倍速一秒 200 步，要留一半给画面）。现在全是替身时 .2 毫秒。各组的份额，用 `seatest speed` 加自己的计时看：

| 组 | 3 damage | 4 move | 5 guns | 6 under | 7 air | 8 mind | 主循环 |
|---|---|---|---|---|---|---|---|
| 毫秒 | .7 | .4 | .4 | .4 | .4 | .15 | .1 |

几条数据上的约束：每步都碰的东西用数组和结构体，不用对象列表；两两比较先过 `B.Near`；炮座只在有目标或正在回正时转；没着火没进水的船 `After` 直接返回；接触表按秒刷，不按步刷。

## 8. 验收命令

```powershell
. D:\Claude\tools\env.ps1
dotnet build <目录>\bench\Bench.csproj -c Release -v q --nologo      # 0 警告 0 错误
dotnet build <目录>\Game.csproj -c Debug -v q --nologo               # 0 警告 0 错误
& D:\Claude\tools\tests.ps1 -Dir <目录> -Max 4 -Sec 100 seatest 'phystest same' physdbtest 自己的自检
```

| 命令 | 谁跑 | 要求 |
|---|---|---|
| `seatest` | 每组每次提交 | 0 项不对 |
| `seatest stub=all stubdb` | 合同坏了时 | 0 项不对；用来分清是合同坏还是自己坏 |
| `searun side=fr:nap,gb:nap say=1` | 随时 | 看一场仗的过程；`stub=` 换替身 |
| `phystest same` | 碰了共用文件的 | 哈希仍是 `9c0f579533640efc`、`d4928ff73d120558`、`9f9e26e2cd80c5d5` |
| `physdbtest` | 同上 | 87651 项（以后会随资料变多），0 不对 |
| `phystest setuptest navtest guntest 'aitest one'` | 合并的人 | 都过 |
| `dev=SeaUiTest out=目录` | 9、10 | “海战界面自检通过” |
| `& D:\Claude\tools\g.ps1 -Dir <目录> -Solo sea=1 'side=fr:nap,gb:nap' t=200 speed=10 bench=8 viewport=2560x1440` | 9 | 帧时见 9 组 |

`side=` 的写法处处一样（`SeaSkirmish.Parse`：`seatest`、`searun`、`sea=1`）：`国家:年代[:资金][/队号][=船型*几条+…]`，写错当场报错。

`seatest` 各组：`sys` 装得上、资料查得通、几张表盖得上、写错的会报；`nats` 用真实的国家年代表（98 条，冷战只有四国）把搭场和各用例过一遍；`waves axes air` 浪、坐标、空气；`aim` 瞄准和真飞对得上；`hull` 船体、飞行甲板；`src` 源码里不许有的写法；`same` 单线程和多线程哈希相同；`order` 重放；`pack` 命令拆分、船包、折线、快照里的数、事件里的编号、风和天气；`book` 人账；`alloc` 每步不分配；`speed` 每步用时；`host` 倍速和暂停。

## 9. 合并次序

数据先行，规则按“谁被别人依赖多”排，画面和界面最后。每组合并前先并进最新的主分支，跑第 8 节的命令。

1. **data**（`SeaDb.Real` 变真，后面都换真数据）
2. **hull**（四条样船先合一次，全部烘完再合一次）
3. **move**（`SeaMap.Gen` 可以先单独合）
4. **under** 的 `Sense`
5. **damage**
6. **guns**
7. **under** 的其余、**air**
8. **mind**，合完跑 `seacalib` 开始调人的因素
9. **view**、**ui**：不挡别人，做好一块合一块
10. **发布**：合并的人跑 `tools/export-windows.ps1`。它带上 `data/sea`、`phys/sea`，缺船型表、海图、炮或一条船的包就停下；两个目录都没有时只警告。发布版里 `SeaDb.NeedReal` 为真：没有真数据，进海战页会报“没有海战资料”，不会悄悄拿样船开仗。导完开一场海战看一眼

规则组可以提前合：没合的那几样还是替身，`seatest` 照样要过。只有 `same` 的哈希每合一组都会变，记新的就行，单线程和多线程相等才是要求。

## 10. 裁定落在哪

| 裁定 | 接口 | 归 |
|---|---|---|
| 1.1 另开 `SeaBattle`，共用物理只加 | `SeaBattle`；`Drag.Air`、`Terminal`、`AmmoDef` 新字段 | 合同 |
| 1.2 步长 .1，连续求交；2 秒、10 秒一想 | `SeaC.DT`；`Shots.Fly` 用 `WorldAt`；`CaptainEvery ChiefEvery`、`B.Due` | 3、6、7；8 |
| 1.3 真实时间，倍速，自动降速 | `SeaC.Speeds Speed0`；`SeaHost.Actual Slow` | 合同、10 |
| 1.4 网页版秒数乘 2，时限 80/120/180 | `SeaC.Limits`、`Options.Minutes`；`seacalib` | 8、10 |
| 1.5 每条船一份年代参数 | `ShipKit`、`Navy`、`SeaDb.MakeKit`；`seatest src` 查年代键 | 1 |
| 1.6 多方、分队 | `SeaFac.Team`、`B.Foe`、`B.TeamOf`；`seatest src` 查两方写法 | 全部 |
| 1.7 确定、不分配、一个伤害入口、先收集后结算 | `B.Rng`、`SeaOut.Hurt`、`Collect`、`Settle`；`seatest same alloc` | 合同、3 |
| 2.1 没有血条，按进水沉 | `Float Comp Works Cond`、`Fate`、`F.Sink` | 3 |
| 2.2 全部船有舱、排水量、人；接舷一套公式 | `HullDef.Comps`、`ShipType.Disp`、`Crew`、`Guns.BoardOdds` | 2、1、5 |
| 2.3 真实装甲加钢种，橡木 | `SteelDef Plate`、`Terminal.Oak` | 1、3 |
| 2.4 资料写出处 | 各 `Src` 字段；`seatest sys` 查 | 1 |
| 2.5 每种弹一个斜角，空气变稀 | `AmmoDef.Nx CosMin Graze`、`Drag.Step(…, ro, sn)` | 3 |
| 2.6 单座炮，真仰角，编号共用 | `MountDef`、`Mnt.El ElWant`、`ShipPack.Which` | 2、5、9 |
| 3.1 真的弹丸，弹束 | `SeaShot.N Spread`、`Shots.Aim` | 3、5 |
| 3.2 近防按密度，导弹真飞，可靠率、诱饵、通道 | `Msl`、`SeaMsl.Reli Decoy Pk`、`Navy.MslOk` | 7 |
| 3.3 鱼雷真跑，潜艇深度电池，声呐 | `Torp.Run Depth`、`SubS`、`SensorDef` | 6 |
| 3.4 探测一套，同队共享有延迟 | `SeaSense.Knows Sees`、`Contact.By Err EyeAt Sub`、`ShipKit.CommR CommT Radio Link` | 6 |
| 3.5 只打看得见的或最后的位置 | `Sense.Knows`、`B.Fresh`，第 4 节最后一条 | 全部 |
| 3.6 海战自己的飞机、导弹表 | `phys/sea/air.json missile.json` | 1 |
| 3.7 射程真值，战场按最远的取 | `SeaSkirmish.SpanX` | 8 |
| 4.1 不布阵，停着下令 | `SeaPlay.Paused` 开场为真；`SeaHost` 暂停时执行命令 | 10 |
| 4.2 开场距离、太浅 | `SpanX`、`UnfitX` | 8 |
| 4.3 资金、24 组 56 艘 200 艘 | `SeaSkirmish.Funds`、`SeaC.Groups PerFac MaxShips`、`Cap` | 8 |
| 4.4 撤退、互相打不动、时限 | `SeaMind.Judge`、`B.LastHarm`、`SState.Fled` | 8 |
| 4.5 多方接舷，可夺回，同队不互夺 | `Link`、`Boarders.Men[方]`、`Crew.Away Taken`、`SeaShip.Own Hands` | 5 |
| 4.6 投降看自己；一战以后自沉 | `SState.Struck Scuttled`、`ShipKit.Scuttles` | 5、3 |
| 4.7 修网页版的毛病 | 各规格“看着像毛病的地方” | 各组 |
| 4.8 岸炮留结构、不做登陆 | `ShipType.Fixed`、`Hull0.Stone` | 不做 |
| 4.9 特拉法加在名仗里 | `Options.Scenario`、`ScenarioX`、`SeaSetup.Scenario` | 8、10 |
| 5.1 `data/sea/`，单文件 ≤ 100 MB | 第 1 节 | 1、2 |
| 5.2 VS Code 的 Node 离线烘，`Decim` 先试 4 条 | `tools/sea/`、`ShipPack` 四档 | 2 |
| 5.3 耳轴点、炮塔编号、雷达和发射架转轴 | `MountDef.P Group`、`ShipPack.Kind` | 2 |
| 5.4 真实满载排水量，静水吃水 | `ShipType.Disp`、`HullDef.Hydro DraftOf` | 1、2 |
| 6.1 浪是纯函数 | `sim/Sea/Waves.cs`、`sea_wave.gdshaderinc` | 合同 |
| 6.2 自己的 `SeaStage`，小接口两边共用 | `SeaStage`、`IScene`、`Ear` | 合同、9 |
| 6.3 看多远按这一仗定 | `SeaStage.Far Show`、`SeaLight`、`Know`、`Contact.EyeAt` | 9、10 |
| 6.4 新画的东西，落水者守恒 | `SeaViewParts` 各格、`Raft`、`Crew` | 9、5 |
| 6.5 144 帧、60 帧 | 第 6 节 9 组 | 9 |
| 7.1 陆海切换、共用设置 | `Shell.SeaSetup`、`SeaMatch` | 10 |
| 7.2 海战按键，写进怎么操作 | `SeaPlay.Input`、`SeaDb.Text`（`text_ui.json`）、`SeaCam.Dive FollowPlane` | 10 |
