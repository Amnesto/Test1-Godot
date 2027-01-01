# 罗马帝国与三国水战

本轮给罗马帝国时代（`re`）增加魏、蜀、吴三支独立舰队和两张海图。这个年代共七支舰队、30 种船、六张海图。全游戏有 707 种船、127 张海图，含五张通用图。

| 舰队 | 选船与打法 | 甲板战士 | 识别旗 |
|---|---|---|---|
| 魏 `rw` | 抛石楼船和淮南斗舰掩护运兵舫，蒙冲探路 | 戟盾、盾刀、强弩 | 靛蓝底魏字，海旗双齿 |
| 蜀 `rl` | 弩楼船和斗舰守住正面，连舫载兵，走舸三艘一组 | 白毦刀盾、戟盾、强弩 | 绛红底蜀字，海旗三齿 |
| 吴 `rd` | 武昌楼船压阵，斗舰与蒙冲接舷，走舸穿插，火船顺风出击 | 解烦刀盾、戟士、弓手 | 松绿底吳字，海旗四齿 |

桨手共用 `rw_chn`，甲板战士按所属国查陆战兵种。蜀用 `rl`，保留 19 世纪俄国的 `rs` 及舰队。三国船包取自项目内汉朝与战国木船，重绘各国船漆，沿用原有船体、舱室、武器、排水量、甲板战士和桨手人数、航速与造价。蜀军走舸按三艘一组购买。舰名、编制、旗帜、战术偏好和地图地形均属游戏设定。

## 海图与史料

* `re_3` 赤壁仍为 208 年，双方保留 `ha`，分别显示孙刘联军与曹军，旗号为 `suE` 和 `caoE`。
* `re_4` 濡须口，223 年，魏对吴。[《三国志·吴主传》](https://ctext.org/text.pl?if=gb&node=603932&show=parallel)将常雕乘船晨渡记在黄武二年三月，[《朱桓传》](https://ctext.org/text.pl?if=gb&node=604355)记有魏军袭取中洲、吴军分兵夺船。地图推演双方都派战船增援的情形，以运兵舫表现渡兵任务，油船的实际结构没有复原。
* `re_5` 夷陵江面，222 年，蜀对吴。[《三国志·先主传》](https://ctext.org/text.pl?if=gb&node=603400)记载吴班、陈式率水军屯驻夷陵两岸。本图假想吴军溯江截击。

两张新图都设 `drill=1`，界面标明“假想推演”。玩家可以交换双方、自选船型，沿用遭遇战规则结算。

## 生成与自检

在工程根目录运行。舰队、船型和海图在 `tools/re/sea.json`，造船共用 `bench/SeaGp.cs`。脚本用 Windows、System.Drawing 和楷体画旗，海旗放在 `data/sea/tex`，陆旗由 `seare flags` 写入 `shaders/flags.prc`。本机 Git 排除表会隐藏新增的 13 个船包和 3 张海旗，需要单独纳入。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore -o shots/inspect/resea/bin
$bench = 'shots/inspect/resea/bin/Bench.dll'
dotnet $bench seare build
& .\tools\re\sea-flags.ps1 -Bench $bench
dotnet $bench seare
dotnet $bench searr
dotnet $bench seagp
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench seahulltest
dotnet $bench searun side=rw:re,rd:re map=re_4 serial seed=22 min=120 limit=120
dotnet $bench searun side=rl:re,rd:re map=re_5 serial seed=22 min=120 limit=120
```

## 本轮实测

* `seare` 检查换边、三档配舰、国旗、船旗位置和武器，核对赤壁、俄国舰队。两图各跑 1,200 秒，濡须口命中 2,184 次、接舷 34 次，夷陵江面命中 2,369 次、接舷 151 次。汉朝和魏蜀吴四方自选混战 17 艘，打满 900 秒结算。
* 另以种子 22、时限 120 分钟实跑，濡须口 5,652 秒双方脱离判平，夷陵江面 6,078 秒吴胜。每图仅测一个种子，不能由此推算胜率。
* `searr`、`seagp` 回归通过。`seadatatest` 110,189 项、`seatest` 35,593 项、`seauitexttest` 152,452 项、`seahulltest` 常规检查 366,430 项均通过。13 个新船包共 1,036,650 字节，精细档原始三角合计 152,362。新船四档重叠面 52 项全部通过。
* 陆战旗包 93 面增至 96 面，原图和原字区参数逐项核对无变化。按陆海着色器的背面翻转范围抽查六面新旗，字形都在翻字区内。此项检查依据贴图，未启动图形界面。

## 伯克 I 型远景重叠面修复

三国新船改变了抽样顺序，暴露了 2020 年代的 `ya_bur` 问题。2000 年代的 `ua_bur` 也有同样的问题。用原烘焙器从各自的原始模型重烘，文件与原包逐字节一致。两船第 0–3 档的异色重叠面积均为 0、0、125.909、48.919 平方米，第 2 档超出原约 107.9 平方米的标准。

前后两组垂直发射单元的底板被甲板顶高，原来离得较远的舱盖没有跟着移动。远景坐标取整后，盖板与底板落到同一高度。第 3 档另有一处舰桥侧窗间距恰为 3 厘米，受浮点舍入影响漏检。现在 `SeaHullBake.Fight.cs` 在量化步长达到 3 厘米时扩大候选范围，用底板移动后的间距决定舱盖是否也需要外移。成品的测量方法保持不变。

原始模型按 [2000 年代](naval-m0.md) 和 [2020 年代](naval-m2.md) 交接中的流程生成后，只需重烘这两个包。

```powershell
dotnet build bench/Bench.csproj -c Release
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench SeaHullBake shots/inspect/naval00/raw ua_bur q=9
dotnet $bench SeaHullBake shots/inspect/naval20/raw ya_bur q=9
dotnet $bench seahulltest layers ua_bur ya_bur
dotnet $bench seahulltest skin
```

重烘后两船四档的测量值均为 0 平方米。两船各档三角数仍为 43,268、17,917、8,523、6,371。逐顶点对照，第 0、1 档完全不变，第 2 档只移动舱盖的 1,152 个顶点，第 3 档还移动了桥窗的 20 个顶点。索引、贴图坐标、法线、颜色、其他部件和船体资料均未变。

`seahulltest skin` 保留三国加入前的 125 型样本，固定加查两个年代的伯克 I 型，并全查三国 13 型和中世纪新增 14 型。伯克两船各档上限收紧到 0.5 平方米，低于一个垂发舱盖的面积。
