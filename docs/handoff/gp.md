# 城邦与战国

前 500 至前 221 年，年代键 `gp`。遭遇战和大乱斗共用 12 支陆军、71 张可购兵卡和 10 支舰队、40 型船。阵营的军队代表这一时期的不同阶段。进入遭遇战选具体战例，点“换成当年的双方”或“使用推演双方”，可按战例分队，逐国自由配兵。

| 阵营 | 编号 | 陆战特点 |
|---|---|---|
| 雅典 | gk | 公民重步兵守线，轻盾兵、弓手与骑兵机动 |
| 斯巴达 | gs | 斯巴达公民重步兵、拉栖代梦重步兵和盟军轻兵 |
| 底比斯 | gt | 圣队、维奥蒂亚重步兵与骑兵配合 |
| 楚国 | gc | 戟士、江汉长矛手、弓弩兵与兵车 |
| 魏国 | gv | 魏武卒分为剑盾、强弩两种，配长铍和戟士 |
| 齐国 | gq | 齐技击、东莱轻步兵、伏弩手和轻骑兵 |
| 孔雀王朝 | gm | 印度战象、长弓手、驷马战车和步骑兵 |

另有马其顿、波斯、秦、赵、匈奴，赵和匈奴只参加陆战。战国楚、齐和春秋的 `cu`、`qi` 分开。原希腊编号 `gk` 归雅典，旧 `gk_spa` 仍可供老数据和回归对照读取，退出配兵清单。新的斯巴达公民重步兵是 `gs_spa`。

## 战例与取材

- 普拉提亚由斯巴达带雅典援军，喀罗尼亚由雅典带底比斯援军。留克特拉可以直接对阵斯巴达。参考[留克特拉战役](https://www.historyofwar.org/articles/battles_leuctra.html)、[底比斯圣队](https://www.worldhistory.org/Sacred_Band_of_Thebes/)和[喀罗尼亚战役](https://www.livius.org/articles/battle/chaeronea-338-bce)。
- 魏武卒和齐技击的取材见[《荀子·议兵》](https://www.haoshuku.com/book/dabeb8/b08607/)，齐魏的两次交锋见[《史记·孙子吴起列传》](https://cn.jic.io/topic/shiji/065)。剑盾、强弩分卡和各队人数均为游戏编制。
- 孔雀王朝按[步、骑、车、象四兵](https://ignca.gov.in/Asi_data/14199.pdf#page=62)配置。印度河渡口是假想推演，马其顿部队代演塞琉古一世的军队。
- [陆战地形与战况](gp-maps.md)记录六张新图和各自史料。[兵模](gp-art.md)说明 44 种兵与将领的造型、纹样和基础模型复用。[海战](gp-sea.md)说明新增 24 型船、海图和推演范围。

## 修改与复测

在仓库根目录执行，先准备好 .NET 10 及项目依赖。已生成的数据随仓库分发，通常无需重做。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench newnat data tools/gp/spec.json data
dotnet $bench datatest
dotnet $bench physdbtest
dotnet $bench gpmapsTest
dotnet $bench setuptest gold maps mixed many rules war
dotnet $bench pairtest era=gp n=1 seed=23 par=10
```

- `tools/gp/spec.json` 的 `as` 选相近兵种作母本，`ph` 引用已有装备并设置人员能力。原有武器、装甲和弹道参数不变。`patchNat` 更新雅典，`mapsFile` 引入新图及战例，`keepOrder` 保留旧编号。界面按年份排列。
- [联军](teams.md)由战例的 `allies` 指定，每国使用独立的完整名单、将领和部署区。`add` 和 `no` 只用于历史回归。旧版网页配兵对照共 762 组，747 组保持原结果，9 组沿用春秋晋国的价格调整，6 组单独核对两场联军编成。
- 本轮 12 国两两换边共 132 场、12 张陆图各一次战例对战均分出胜负。这是一次固定种子的冒烟测试，不能据此推定长期胜率。六张新图检查了 720 次配兵，网页视线对照有 9/2400 条不同，见地图记录。七张海图和七方混战单独测试。
- 在 Godot 或导出程序的 `--` 后加 `dev=UiTest scene=gp real=1 noback=1 out=截图目录`，会依次点击本年代全部国家、战例，核对援军、切换及部署。默认进入印度河渡口，可加 `deploy=留克特拉`。海战用 `dev=SeaUiTest scene=gp real=1 noback=1 chart=gp_1 out=截图目录`。
