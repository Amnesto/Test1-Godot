# 罗马争霸水战与楚汉军旗

罗马争霸（`rr`）有六支舰队、27 种船、五张海图。西楚（`rc`）与汉（`rh`）各四种船，独立于春秋楚国、战国楚国及下一年代的汉朝（`ha`）。加入后全游戏共 694 种船、125 张海图（含通用图）。

## 敖仓河段

`rr_4` 以汉三年（前 204 年）荥阳争粮道为背景。[《史记·项羽本纪》](https://www.chinakongzi.org/content/2741_25240.html)记载汉军从敖仓取粮，[《史记·高祖本纪》](https://ctext.org/text.pl?if=gb&node=4935&remap=gb&show=parallel)记有项羽截断汉军甬道。楚军从下游出船截粮是游戏设想。海图设 `drill=1`，界面显示“假想推演”，用普通遭遇战规则结算。

| 舰队 | 选船 | 甲板战士 |
|---|---|---|
| 西楚 | 彭城楼船压阵，江东大翼载兵接舷，西楚冲舟和淮泗轻翼各两艘一组 | 江东子弟、楚戟士、楚弓手 |
| 汉 | 汉军弩楼船以船首床弩迎敌，关中护粮舟和河津连舫守侧翼，汉军巡河艇三艘一组 | 沛县剑盾兵、关中戟盾兵、汉军强弩手 |

双方桨手用 `rw_chn`。船体以项目内的楚、秦木船为原型，保留网格、武器、乘员、排水量、船板、航速和单船造价，另绘船漆。冲舟和巡河艇按组购买，均衡配舰在 24 组内能带齐各自四型。船名、识别旗、战术偏好和地图地形为游戏设定。

## 生成

在工程根目录运行，需 Windows、楷体和 System.Drawing。造船配置在 `tools/rr/sea.json`，与城邦和战国共用 `bench/SeaGp.cs` 的逐行写表和船包改色逻辑。更新时要同时纳入 `data/sea/ship/rc_*.prc`、`rh_*.prc` 和 `data/sea/tex/rcE.png`、`rhE.png`，本机的 Git 排除表会隐藏这些新文件。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench searr build
& .\tools\rr\sea-flags.ps1
dotnet $bench searr
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seahulltest
dotnet $bench seauitexttest
dotnet $bench seagp
dotnet $bench searun side=rc:rr,rh:rr map=rr_4 serial seed=1 min=120 limit=120
```

陆战旗为 512×448，背面字区中心 0.5、半宽 0.285。脚本在 `shots/inspect/rrsea` 做出两面新旗，调用 `searr flags` 写入 `shaders/flags.prc`。原有 91 面的图案逐字节核对，再写回。若本机另有旧 `data/tex/flags.prc`，运行时会优先读取它。海战旗为 768×448，按海旗着色器在横坐标 0.42 处居中字形，西楚为四齿飘带，汉为双齿飘带。

`searr` 检查两套旗、八型船的船包和挂旗位置、舰队差异、地图换边与默认配舰，实跑敖仓预设至 20 分钟结算，再以自选的楚汉八型船与罗马、汉朝打跨代四方混战。船体验证单独核对新船的 72,343 个原始精细档三角和 1 MiB 压缩预算，不改原有船包的基线。

## 本轮实测

* `searr` 种子 31，敖仓双方各 34 艘，模拟 1,200 秒，记录船身命中 902 次、接舷 149 次。跨代四方 14 艘打满 900 秒，两场均结算。
* 敖仓默认配舰，以 120 分钟为限，种子 1 到 8 全部结算。西楚胜 1 局、汉胜 2 局、平 5 局。平局多见双方均只剩很少战力，沿用本年代的撤退条件。八局样本不足以判断长期胜率。
* `seadatatest` 108,007 项、`seatest` 35,418 项、`seauitexttest` 150,610 项通过。`seahulltest` 362,658 项通过，八个新船包共 578,704 字节。`seagp` 七图与七方混战回归通过。
* 将新旧陆战旗包对比，91 张旧图和原有字区参数均未变。按两个着色器的背面翻字范围检查新旗，四张图的字形都在翻转区内。此处按贴图检查，未运行图形界面。
