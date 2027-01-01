# 千年战阵 · Godot 版

从青铜时代打到 2020 年代的三维即时会战，陆战和海战各 20 个年代。这是[网页版](https://github.com/Amnesto/Test1)用 Godot 4 引擎的重做。

和网页版不同的地方：

- **通用物理**：陆战各年代用同一套物理。石弹、箭矢、铅弹、穿甲弹都按质量、速度、口径、阻力飞行，按材料和厚度算能不能打穿；刀枪、马匹、战象、坦克的撞击也按质量和速度算。
- **全年代大乱斗**：陆战、海战都默认 1v1，可以改成 2 到 8 方、自由分队，每一方选任何年代的任何国家。原有年代的同代对局参考网页版，跨代保留装备差异。
- **[现代陆战](docs/handoff/modern20.md)**，2001–2010 年有美、英、俄、中四国，2020 年代加上乌克兰和伊朗。两个年代分别有 87 和 135 张选兵卡，使用 1.92 公里见方的战场。2020 年代六国都可选 FPV 无人机组。遭遇战中点“使用推演双方”按剧本年份选兵，点击“恢复自由选兵”开放当代所有型号。
- **亚述与春秋**在 4 国之外加了[吴、齐、新巴比伦](docs/handoff/ia-three.md)，带尼尼微、鞌、柏举、艾陵四场陆战和琅琊海战。
- **[城邦与战国](docs/handoff/gp.md)** 有 12 支陆军、10 支舰队。雅典、斯巴达和底比斯各自选兵，战国楚、魏、齐与孔雀王朝也可独立参战。选普拉提亚或喀罗尼亚后点击“换成当年的双方”，能指挥不同城邦的联军。
- **海战**共有 686 种舰船，从桨帆船到航空母舰。可指挥接舷战、舰载机出击和潜艇作战。船体受损后按破口和分舱计算进水与倾覆。[2000 年代海战](docs/handoff/naval-m0.md)包括美、英、俄、中四国的 34 型舰与六张假想推演海图。[2020 年代海战](docs/handoff/naval-m2.md)有六国 40 型舰和八张假想海图，可指挥福特级、山东舰和伊丽莎白女王级。
- **本机运行**：模拟和渲染用满多核处理器和独立显卡，不受浏览器限制。

主菜单里有“遭遇战”和“大乱斗”，进去以后在标题旁边选陆战还是海战。陆战双击部队、旗标或兵卡即可跟随，平移镜头、按 Y 或 Esc 松开。按住 Alt 单击可选中同类部队。

## 目录

| 位置 | 内容 |
| --- | --- |
| `sim/` | 模拟：物理、战斗、电脑指挥官。纯 C#，不依赖 Godot |
| `bench/` | 命令行工具：不开画面跑战斗，查平衡和速度 |
| `src/` | 画面、镜头、操作、界面 |
| `shaders/` | 着色器 |
| `data/` | 兵种、动作、地图数据 |

## 运行

需要 Godot 4.8（.NET 版）和 .NET 10 SDK。

```
dotnet build Game.csproj
godot --path .
```

## Windows 离线导出

本机验证使用 Windows x64、系统自带的 PowerShell 5.1、Godot 4.8 .NET 便携版和 .NET 10 SDK。先准备好官方 Windows 发布模板和项目所需的 NuGet 缓存。导出脚本在独立工程副本中构建，不会改动共享资源。请选择尚未存在的输出目录。

```powershell
& ./tools/export-windows.ps1 -Editor $GODOT -OfflineSdk $env:DOTNET_ROOT -Destination 'D:\Games\Warfront'
```

`$GODOT` 为 Godot 控制台版可执行文件路径，模板位于相邻的 `editor_data/export_templates/4.8.stable.mono`。游戏附带运行时。复制整个发布目录，双击 `Warfront.exe`。

实测结果见[陆战交接核验](docs/handoff/land_delivery.md)、[陆战同代复测](docs/handoff/land_balance.md)和[海战说明](docs/handoff/naval.md)。

## 素材来源

沿用网页版的素材：动作来自卡内基梅隆大学动作捕捉库（mocap.cs.cmu.edu），人体来自 MakeHuman（CC0），贴图和天空来自 Poly Haven、ambientCG（CC0），树木来自 ez-tree（MIT），高程来自 AWS Terrain Tiles。
