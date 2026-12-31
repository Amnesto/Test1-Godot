# 2001–2010 陆战（首版存档）

现行编制、地图和投弹规则见[现代陆战](modern20.md)。以下内容保留首版的测试结果。

在遭遇战选择陆战的“21 世纪初 · 2000 年代”。想试美军制导炸弹，可选 2010 年“丘陵对峙”，点“使用推演双方”，在美军航空栏购买名称中带 GBU-38 或 GBU-31 的编队。点地指定坐标，圈选分配区域内的落点。炸弹离机后仍飞往原定坐标，车辆开走可能躲过打击。普通挂载保留。

新年代只开放陆战。六场假想推演沿用原地图，“使用推演双方”会套用该场双方及装备限制。2001 年双方都不能派固定翼，2008 年双方都不能派重型轰炸机。选“恢复自由选兵”可调动十年内全部兵力。大乱斗可自由跨年代组队。陆战现有 19 个年代，海战仍为 18 个。

## 兵力和取值

| 编号 | 阵营 | 可买兵卡 |
| --- | --- | ---: |
| ua | 美国 | 23 |
| ub | 英国 | 18 |
| ur | 俄罗斯 | 22 |
| uc | 中国 | 22 |

85 张兵卡包括 39 张步兵和火炮、20 张车辆、26 张航空兵卡。同机型不同挂载分卡计算。另有四个指挥单位。自由模式采用十年后期的代表性编组。按公开服役记录选型号，四方共用物理和伤害规则。对缺少可核对资料的装甲、弹药、观瞄和车内布置做保守估算，尤其区分中俄早期服役型、改进型和展会指标。没有按国别给命中率或伤害加系数，也没有设定五成胜率目标。

- 美国的 M4 和标枪采用本年代已经装备的型号。标枪发射后可独立制导。[陆军采购记录](https://www.asafm.army.mil/Portals/72/Documents/BudgetMaterial/20082009/gta/ga-wtcv.pdf#page=70) · [标枪服役及试验记录](https://www.army.mil/article-amp/269600/u_s_army_yuma_proving_ground_hosts_javelin_missile_operational_test)
- 英国采用 SA80 系列改进型，参考[英国议会国防委员会资料](https://publications.parliament.uk/pa/cm200304/cmselect/cmdfence/572/572we05.htm)和[英国国防部弹匣使用记录](https://www.gov.uk/government/news/troops-in-afghanistan-get-new-lightweight-rifle-magazines)。
- 俄方短号参考[2001 年装备手册](https://man.fas.org/dod-101/sys/land/row/weg2001.pdf#page=186)的早期版本。中方保留 81 式和 95 式并存的装备差异，参考[2009 年报道](https://news.cctv.cn/china/20090915/107452.shtml)和[95 式研制记录](https://jf2.hep.com.cn/e630f22f2c5149838355b4134f143501.pdf#page=3)。
- 见[车辆型号和防护假设](m0-vehicles.md)以及[航空支援与制导炸弹精度](m0-air.md)。没有独立雷达搜索、超视距空战、激光制导炸弹或卫星干扰模拟。夜视按单位配置处理。

新增 9 份车辆和 13 份航空模型文件，含同系列改型。6 种手持武器有三档细节。士兵制服、部分机体和车辆复用冷战后期模型，个别武器的手部握持位置有偏差。模型细节不代表所有相应的设备功能都已模拟。

## 同代复测

每场各用 142、45、279、1318、71、219 六个种子。双方各有 10000 点预算，自动均衡编组。各跑一次原位置和交换位置，保留双方编组。下表按阵营计胜，包含限时判定。72 局都得到结果，0 号位胜 33 局，1 号位胜 39 局。每场的地形、攻守任务、天气和禁用装备都可能影响结果，不能据此排列四国整体强弱。

| 年份 | 推演 | 地图 | 12 局结果 |
| --- | --- | --- | --- |
| 2001 | 谷地交锋 | 潘杰希尔谷地 | 美国 2，俄罗斯 10 |
| 2004 | 封冻江面 | 珍宝岛 | 中国 5，俄罗斯 7 |
| 2006 | 运河防线 | 汉诺威平原 | 英国 7，俄罗斯 5 |
| 2008 | 坝上风云 | 张北 | 中国 3，美国 9 |
| 2009 | 松林边缘 | 北德平原 | 英国 2，中国 10 |
| 2010 | 丘陵对峙 | 富尔达缺口 | 美国 6，俄罗斯 6 |

另测了八方混编、反坦克弹、指令防空弹失去引导、飞机投弹和模型挂点。六种美军挂载共 96 次固定点试验，每种制导挂载各记录 64 个爆点。独立版验证了六场选兵限制与恢复自由选兵、三种制导挂载购买部署、陆战导弹标记、掩体提示及战场残骸留存。模拟测试与独立版界面检查分开执行。

## 复现

常规编译和运行直接读取已提交的数据。在仓库根目录用 .NET 10 运行以下检查。

```powershell
dotnet build bench/Bench.csproj -c Release
$b = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $b datatest
dotnet $b physdbtest
dotnet $b moderntest full series
dotnet $b moderntest full series swap
dotnet $b airtest precision
dotnet $b samtracktest
dotnet $b vehtest armor wreck msl pen same
```

需要改表时，在独立工作副本中用 PowerShell 7.5 或更新版执行 `./tools/modern/build.ps1 -Base <基准数据目录>`。基准目录按提交 `7f23f83` 保留原有的 `data/db/game.json`、`data/proc/arm.json` 和 `phys/*.json`。脚本会写入当前副本，随后运行 `dotnet $b physdbtest fit` 重建 `phys/fit.json` 并重新检查。请保留基准目录，避免在已有 m0 的表上重复添加。车辆、机体和手持模型的构建代码分别在 `tools/modern/vehicles.ps1`、`AirBake.cs` 和 `ArmBake.cs`。手持模型独立重建命令如下。

```powershell
Add-Type -Path sim/Io/Pak.cs,sim/Io/MeshCodec.cs,tools/modern/ArmBake.cs
[ModernArmBake]::Run("$PWD/data/proc")
```
