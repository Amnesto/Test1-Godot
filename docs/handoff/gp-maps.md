# 城邦与战国的六张新陆战地图

原有六场的序号不变。新图从 `m131` 起，沿用 1.2 公里见方的古代战场。下表的攻守和必带兵种用于按当年双方开战，自由配兵仍按玩家选择。地形参考战役背景设计，村舍、道路、阵地、河宽和树木位置均为游戏设定。

| 编号 | 场景 | 双方和玩法 | 史料依据 |
| --- | --- | --- | --- |
| m131 | 斯法克特里亚，前 425 年 | 雅典登陆军攻打斯巴达守军。岛西是海，东侧石脊遮住视线。北峰旧垒由四段矮墙围成。双方不带骑兵，雅典带投枪兵和弓手。 | [修昔底德《伯罗奔尼撒战争史》第四卷](https://classics.mit.edu/Thucydides/pelopwar.4.fourth.html) |
| m132 | 留克特拉，前 371 年 | 两道缓冈之间可以铺开战线。底比斯联军带两支圣队和骑兵，斯巴达联军带两支斯巴达重步兵。左翼集中兵力的选择留给玩家。 | [留克特拉的两军布阵和战斗经过](https://www.historyofwar.org/articles/battles_leuctra.html) |
| m133 | 桂陵，前 353 年 | 齐军截击南返的魏军。兵车能在西侧的田野展开，河边浅沟和桑林适合掩护侧翼。 | [《中国国防报》桂陵之战](https://www.mod.gov.cn/gfbw/gfjy_index/js_214151/4925037.html) |
| m134 | 马陵，前 341 年 | 魏军前锋走山道攻北口，齐军伏兵带两队弩手。山脊和树林分割视野，东坡还有小路。两边都不带战车。 | [《史记·孙子吴起列传》](https://ctext.org/shiji/sun-zi-wu-qi-lie-zhuan/zhs) |
| m135 | 印度河渡口，前 305 年，假想推演 | 孔雀王朝军带战象和弓手。塞琉古一世的东征军由马其顿军代演。西边的大河不可涉水，支汊留三处浅滩。具体会战、渡口与兵力是假设。 | [《伊朗百科全书》印度与塞琉古王朝的关系](https://www.iranicaonline.org/articles/india-iv-relations/) |
| m136 | 蕲南，前 224 年 | 取王翦出营追击项燕这一段。秦楚沿河交战，中间有一座桥，两侧另有浅滩。 | [《史记·白起王翦列传》](https://zh.wikisource.org/zh-hans/史記/卷073) |

本次仅增加地图、将领、军队预设与战况说明。围魏救赵、减灶诱敌等战役背景写在说明里，玩家开场即指挥部队。史实年份取游戏所用纪年，不确定的古战场位置未标具体坐标。

## 生成和验证

地图包已随游戏入库。单独修改编制或战况只需更新 [maps.json](../../tools/gp/maps.json) 下的 `fame` 并执行 `newnat data`。修改地形则按以下次序重烘。需要本机只读的原地图项目与 `_land.js`、Node.js 24 和已编译的 Bench。脚本在内存中调用地图逻辑，直接把 496×496 的 RGBA 预览写入 `.view`，不需要浏览器。

```powershell
$bench = 'bench/bin/Release/net10.0/Bench.dll'
$work = 'shots/inspect/gp/map-work'
node tools/gp/maps.mjs ../Test1-main/game/js ../tools/web-helpers/js/_land.js $work
if ($LASTEXITCODE) { throw '地图生成失败' }
foreach ($id in 131..136) {
    dotnet $bench land $work data 9 $id
    if ($LASTEXITCODE) { throw "地图 $id 打包失败" }
}
dotnet $bench newnat data tools/gp/spec.json data
dotnet $bench gpmapsTest
```

每张地图的规则包和画面包分别是 `data/land/mNNN.land` 和 `data/land/mNNN.view`。`land` 的最后一个参数限制输出的地图编号。注册表由 `newnat data` 更新。若还需在本机跑 `landtest data`，把临时目录 `probe` 中六张新图的对照数据放进本机 `data/local/probe`。对照文件不随源码或成品分发。

实测六张新图共 3,600 个地形采样点，高度、地形码、水面和涉水判断全部符合。2,400 条视线中有 9 条与网页参考结果不同，古代地图沿用项目原有的视线差异容许规则。重烘后六套地图、画面和本机采样文件的哈希均一致。`gpmapsTest` 检查六张图的登记、攻守目标、地物、预览及五种配兵方案，每方每种方案 12 个种子，共 720 次。另在 Godot 中逐张以双方自由编队预演 84 秒并截图核对。
