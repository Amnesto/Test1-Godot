# 主线画面复核

编号按[原缺陷表](view_defects.md)的条目顺序。下文日志和专项图以本机 `shots/handoff/` 为根目录，未入库。

## #35 植被巡拍

`src/Main.cs` 遇到 `dev=PlantTest` 时把 `tour` 留给 `src/Dev/PlantTest.cs` 逐行读，普通战斗仍读 JSON 机位表。`qa/2.log` 记录 `qa/tour.txt` 连拍 m013、m021，生成 `plant1.png`、`plant2.png`，退出码 0，未见 `JsonReaderException`。这次只测了两行有效参数。退出警告见 #61、#96。

## #36 换图时偶发崩溃

只给 Assets 和 Flora 加锁后，`playcheck/1.log` 仍在第 3 轮后报 `array.cpp:67`，栈指向 `RigMesh.Make`（`src/View/Rigid.cs`），退出码 `0xc0000005`。现有 22 处网格上传都走 `src/View/Assets.cs` 的 `UploadTriangles`。原始数据可并行准备，上传时共用一把锁。形变数组和细节层级字典用 `using`，顶点数组用 `GC.KeepAlive` 保活至调用返回。

`qa/3.log` 的 LifeTest 完成第 0 至 9 轮换图、开战、换画质和退出，各轮游离节点为 0，开关检查通过，退出码 0。第 1、5、6 轮仍报地形“差半拍”。十轮未再崩溃，不能排除低频故障或长期资源增长。

## #59 开局队形和树干

实装队形已接入。按 `sim/Form/` 下的 `Form.Slots.cs`、`BigBrain.cs`、`Battery.Move.cs`，骑兵横队通常两排，横纵间隔 1.55、3.1 米。战车、象默认单排，横距各为 5.4、7 米。旧炮按 13 米布位，炮手各有站位。骑兵可看 `shots/cmp/gp_deploy.jpg` 和 `troopreview/after/cav.jpg`。战车和象未补同机位近照。

旧式军阵和战车、象部署时补查树干，沿用 `sim/Core/Bodies.World.cs` 的碰撞半径。恰在树心时按人号奇偶选方向，避免除零。`bench/TreeTest.cs` 在 m021 林外孤树复现并验证横队、方阵、骑兵、战象、战车，未撞树的两翼和倒树处阵位不动。`treetest` 11 项、`formtest shape` 22 项通过。最多投影四次，遇水或墙保留上个可站位置。灌木穿插和密林夹缝没有全面覆盖。

## #60 跳镜头后树冠有点阵

`src/View/Plant/Trees.cs` 在截图、首帧、单帧位移超过 20 米或视角系数变化超过 0.25 时直接选新档。普通相邻档过渡约 0.125 秒。保留默认 `gap=24`，复看 `housereview/second/bridge.jpg` 和 `shots/cmp/c6_near.jpg` 未见整树点阵。慢移换档仍有短暂抖动，详见[植被复核](view_town.md)第 4、93 项。

## #61、#96 全局噪声贴图警告

两条涉及同一个 `g_noise`。`Main` 开场前调用 `Assets.Init` 注册一次，`Assets.Quit` 先清材质和着色器，再释放贴图引用，全局参数留给引擎退出时清理。`visual/` 下 18 个年代的日志均有 `exit 0`。`qa/1.log`（音频）、`qa/2.log`（植被）、`qa/3.log`（换图）也正常退出。上述日志未见 `g_noise` 移除警告。只核对了本机运行和退出，未单测运行中重载着色器。
