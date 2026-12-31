# 2020 年代海战

在遭遇战里选海战和“2020 年代”，点击“菲律宾海”与“使用推演双方”。默认预算下，美中分别以福特级和 002 型山东舰为核心。大乱斗支持 2 至 8 方，可以把现代舰队与其他年代放在一起。

本年代有 40 型舰艇。美 8、英 6、俄 8、中 9、乌 4、伊 5。加上原有舰型，共 652 型或变体，含 6 型剧情舰。各国能买的舰艇和可用数量有差别，未按对手调整命中率或伤害。建模依据和简化项见[美英舰队](naval-m2-west.md)、[中俄舰队](naval-m2-east.md)、[乌克兰和伊朗](naval-m2-coast.md)。

## 航母和机群

| 年代 | 舰级 | 制空 | 轰炸 | 反舰导弹 | 直升机 |
|---|---|---|---|---|---|
| 2000 年代 | 尼米兹级，2010 年初配置 | F/A-18E × 12 | F/A-18C × 22 | F/A-18F × 12 | SH-60F × 7 |
| 2020 年代 | 福特级 | F-35C × 20 | F-35C × 24 | F-35C × 8 | MH-60R × 6 |
| 2020 年代 | 山东舰 | 歼-15 × 16 | 歼-15 × 8 | 歼-15 × 8 | 直-9C × 8 |
| 2020 年代 | 伊丽莎白女王级 | F-35B × 12 | F-35B × 12 | 无单独分队 | 灰背隼 × 8 |

- 尼米兹的机型参考[2009–2010 年部署记录](https://www.navysite.de/cvn/cvn68deploy.htm)和[第 14 战斗攻击中队沿革](https://www.airpac.navy.mil/Organization/Strike-Fighter-Squadron-VFA-14/About-Us/History/)。任务分工和数量按游戏配置，未单列运输、预警与电子战支援机。F-14 保留在 1980 年代的尼米兹。C 型共用早期大黄蜂外形，E/F 使用独立机身与折翼，双座 F 型有加长座舱，E/F 两型共用[第 11 联队 NH 尾码](https://uswarships.jounin.jp/cvn_nimitz.htm)。[F/A-18 系列资料](https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2383479/fa-18a-d-hornet-and-fa-18ef-super-hornet-strike-fighter/)
- 福特级全 F-35C 战机联队是指定的假想编成，含反舰任务。现实中的福特号曾部署[超级大黄蜂](https://www.navy.mil/Resources/Photo-Gallery/igphoto/2003276111/)。游戏里保留 4 条弹射轨道与 3 部升降机。[F-35C 外形](https://www.f35.com/f35/news-and-features/everything-you-need-to-know-about-the-f-35c.html)和[英方 F-35B](https://www.royalnavy.mod.uk/equipment/aircraft/f-35)分别建模。B 型不折翼，升力风扇舱门为静态。
- [山东舰的歼-15](https://www.mod.gov.cn/gfbw/sy/rt/16397561.html)经两部升降机和滑跃甲板出动。三组战机共用一种外形，按任务携带不同武器。机长和停放翼宽由模型尺寸给定，甲板队列和滑行避让共同读取。
- 舰炮、雷达、导弹、鱼雷中有沿用同类外形和估算参数的条目。未公开性能均为游戏数值。多体舰采用统一的伤害和浮力包络。独立级的总宽含水道，船体测试按三体舰检查。885M 的编制采用[64 人估计](https://www.armyrecognition.com/military-products/navy/submarines/cruise-missile-submarines/yasen-m-project-885m)。

## 八张假想推演图

| 海图 | 年份 | 默认双方 |
|---|---|---|
| 菲律宾海 | 2025 | 美、中 |
| 北海 | 2024 | 英、俄 |
| 黑海西岸 | 2021 | 乌、俄 |
| 霍尔木兹海峡 | 2023 | 美、伊 |
| 阿拉伯海 | 2022 | 英、伊 |
| 日本海外缘 | 2020 | 俄、中 |
| 吕宋海峡 | 2026 | 英、中 |
| 印度洋 | 2024 | 美、英 |

自动配舰按舰型年份筛选，手动选舰可用整个年代的装备。开场距离以 60 公里为基准，战场半径下限 70 公里，地形、队形与海图参数会改变实际距离。

## 再生成与复测

在项目根目录使用 Node 24 和 .NET 10。先生成 2000 年代的表，再生成这一代。舰体与飞机各用独立的空临时目录。导表程序只传脚本路径时不烘焙几何体。

```powershell
dotnet build bench/Bench.csproj -c Release
$bench = 'bench/bin/Release/net10.0/Bench.dll'
node tools/sea/m0/build.mjs shots/inspect/naval20/raw ua_nim
node tools/sea/m2/build.mjs shots/inspect/naval20/raw
node tools/sea/bake/air.mjs shots/inspect/naval20/planes f18e f18f f35c f35b j15
dotnet $bench SeaHullBake shots/inspect/naval20/raw q=9 par=6
dotnet $bench SeaHullBake shots/inspect/naval20/planes air q=9
dotnet $bench seam0test
dotnet $bench seam0test m2
dotnet $bench seaairtest wing carrier surface heli sam ciws cmd
dotnet $bench seatest
dotnet $bench seadatatest
dotnet $bench seahulltest
dotnet $bench seauitexttest
```

Godot 参数 `dev=SeaUiTest scene=m2 noback out=截图目录` 会从菜单进入大乱斗和遭遇战，检查各张图的双方、缩略图和自动配舰，再开战。把场景改为 `scene=m0` 可复测上一年代。
