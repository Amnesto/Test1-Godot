# 罗马帝国与三国陆战

年代键 `re`，前 133 至 280 年。从共和国晚期到帝国时期，罗马、高卢、安息、日耳曼、汉朝、匈奴沿用原编号。新增曹魏 `rw`、蜀汉 `rl`、东吴 `rd`。战国魏 `gv`、春秋吴 `gw` 和克里米亚战争的俄军 `rs` 仍然各自独立。三国包括东汉末年的前身，用一套兵表代表各自不同时期的军队。

| 军队 | 步兵 | 骑兵 | 均衡配兵的步、骑预算 |
| --- | --- | --- | --- |
| 曹魏 | 魏军戟盾兵、武卫刀盾兵、关中长矛兵、魏军强弩手、河北弓手 | 虎豹骑、并州骑射手 | 65%、35% |
| 蜀汉 | 白毦兵、汉中戟盾兵、巴西轻矛兵、蜀军强弩手、益州弓手、南中飞军 | 蜀军矛骑 | 88%、12% |
| 东吴 | 解烦兵、荆州戟士、丹阳轻矛兵、江东剑盾兵、江夏弓手、吴军弩手 | 吴军轻骑 | 91%、9% |

虎豹骑的记载见[《三国志·曹仁传》所附曹纯传](https://zh.wikisource.org/zh-hans/三國志/卷09)。陈到与白毦见[《太平御览》卷三百四十一引诸葛亮书](https://www.shidianguji.com/zh/book/SK1958/chapter/1kfmltlkm4z03)。南中飞军取材于[《华阳国志·南中志》](https://zh.wikisource.org/zh-hans/華陽國志/卷四)中诸葛亮南征后迁兵入蜀的记载。解烦左右两部见[《三国志·胡综传》](https://zh.wikisource.org/zh-hans/三國志/卷62)。各队人数、具体装备与作战分工均按游戏规模设计。例如给南中飞军配轻装和弩，表现先占山地的用法。

## 罗马军

- **军团骑兵** `ri_eq` 侧重侦察、护卫、追击，标准规模每卡 30 骑，花费 375。原**辅助骑兵** `ri_cav` 每卡 54 骑，花费 660，适合集中冲击。军团骑兵规模参照[芝加哥大学 The Roman Legion](https://penelope.uchicago.edu/~grout/encyclopaedia_Romana/britannia/wales/legio.html)对公元一世纪军团约 120 名骑兵及侦察、传令任务的说明，游戏将其拆成小队。两种骑兵的装备简化为同一套锁甲、小盾和骑矛，使用现有骑兵规则。
- **共和末年军团兵** `ri_mar` 使用独立模型，锁甲、长盾、重标枪和短剑沿用原物理表。罗马争霸的壮年兵 `ro_pri` 保持独立。禁卫军和叙利亚弓箭手仍用 `hamatF`，弓箭手仍用复合弓。
- 五个原战例保持编号与对阵。四个涉及罗马的旧战例，`no` 排除新军团骑兵只用于重现旧版配兵。遭遇战的七张罗马兵卡在这些地图均可手选。大乱斗也可同时购买两种骑兵。

## 兵模核对

| 兵种 | 在游戏中采用的装备 |
|---|---|
| 共和末年军团兵 | 以锁甲、铜盔、长盾区分于后来的环片甲兵，移除原壮年兵盔上的长羽，换成长盾羽翼纹。[共和国末期的装备说明](https://the-past.com/military-history/106/feature/great-commanders-julius-caesar/) |
| 帝国军团步兵 | 保留环片甲、铁盔、曲面长方盾、重标枪和短剑。现实中也使用锁甲。[英国遗产委员会的士兵装备资料](https://www.english-heritage.org.uk/siteassets/home/learn/teaching-resources/resources-library/hadrians_wall_teachers-kit-2022.pdf#page=13) |
| 禁卫军 | 原先的鳞甲纹理与锁甲防护组不一致。改用锁甲的颜色、法线和铁盔，保留原来的蓝盾、白衣和铜色装饰。这是游戏为识别部队采用的一种组合。 |
| 辅助步兵和辅助骑兵 | 保留锁甲和椭圆盾。辅助步兵改为铁色盔。[图拉真柱人物分类](https://arts.st-andrews.ac.uk/trajans-column/the-project/the-human-figure-types/)可见穿锁甲的辅助兵。 |
| 叙利亚弓手 | 保留长衣、锁甲、尖锥盔、复合弓，改铁色盔，左前臂加多道束带的皮护腕。[罗马军队博物馆的说明](https://romanarmymuseum.com/about/the-syrian-archers-on-hadrians-wall/)与图拉真柱弓手浮雕可供对照。 |
| 军团骑兵 | 单独兵卡和兵模，改用红地浅色双翼盾纹。复用辅助骑兵的骨架与骑乘动作。 |

游戏按兵种固定造型，覆盖不同年代的代表性装备。没有为同一兵种按战例换装，也没有将各地军队的衣色或军团盾纹定为史实。百夫长、军旗手没有单独售卖，器械队和行军辎重也没有单列。魏用蓝、蜀用绛、吴用绿，沿用已有步骑兵骨架与武器。虎豹骑的铁盔、白毦兵的浅色缨、解烦兵的暗红缨和各国盾纹都用于战场辨认。

在根目录使用 `& ./tools/gp/models.ps1 -GodotPath $GODOT -Only re` 生成这批 29 种兵模。可选 `rome` 只生成五种罗马兵模，或用 `kingdoms` 只生成三国 24 种。工具用 .NET 10 和本机 Godot 4.8 的 WebP 编解码，原始母本与改制后的游戏文件分开存放。

## 两张普通陆战地图

**夷陵，222 年，m140。** 刘备守蜀军前营，陆逊率吴军反攻。西有大江，东有山脊和林地，可沿岸或穿谷接近蜀营。取材于[《三国志·陆逊传》](https://zh.wikisource.org/zh-hans/三國志/卷58)。攻方预算加 12%。回归编成不带南征后才出现的南中飞军。

**街亭，228 年，m141。** 马谡守南山阵地，张郃率魏军自北向南进攻。谷底溪流可涉，西坡较缓。取材于[《三国志·张郃传》](https://zh.wikisource.org/zh-hans/三國志/卷17)和[《三国志·王平传》](https://zh.wikisource.org/zh-hans/三國志/卷43)。攻方预算加 10%。

两图沿用南北布阵和据点攻守。战役经过写入说明，未编排自动火攻、断水和撤退事件。地形取一段局部战场，具体道路、房屋、营垒、河道、树木及方位是游戏设定。各方都能在遭遇战自由配兵。

## 重制与复测

在仓库根目录运行。地图包随数据分发，通常无需重制。地形变化时先用 [RrMaps](../../bench/RrMaps.cs) 读取[地图定义](../../tools/re/maps.json)制图，再用 [NewNat](../../bench/NewNat.cs) 登记。后者也处理[兵表定义](../../tools/re/spec.json)中的旧国新兵装备和独立模型。旧国补兵走 `patchNat`，在 `tweak` 里写 `"model":null` 则移除原别名，解析表改用兵种自己的模型。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench rrmaps tools/re/maps.json
dotnet $bench newnat data tools/re/spec.json data
dotnet $bench remapsTest
dotnet $bench rrmapsTest
dotnet $bench datatest
dotnet $bench physdbtest
dotnet $bench setuptest gold open maps mixed
dotnet $bench pairtest era=re 'nat=rw,rl,rd,ri' n=1 seed=23 par=6
dotnet $bench pairtest era=re hist=1 'nat=rl,rd,rw' n=2 seed=23 par=4
```

- [三国与罗马专项](../../bench/ReMapsTest.cs)和楚汉专项各核对 480 次配兵。新图核对了预览、地基、建筑、河床、攻守和将领。手动组合罗马七张兵卡，四场旧战例都能部署。全库 1,426 个兵种、142 张地图、156 场战例没有断引用。物理表 106,840 项检查通过。战国、楚汉、罗马帝国三份定义重跑后数据一致，单独重制四张陆图的规则包和画面包也与原件一致。
- 本机 `landtest data` 的 138 张网页原图，82,800 点全部相符，55,200 条视线中 201 条不同，均在项目允许差异的旧地图范围内。四张原创地图无网页样本，另做地形实物检查。
- 固定种子 23，涉及魏、蜀、吴、罗马的同代换边对战 52 场全部结算。魏胜 13/16，蜀胜 3/16，吴胜 12/16，罗马胜 11/16。另用种子 23、24 按战例编成对战，夷陵双方各胜一场，街亭魏军两胜。样本量小，结果仅供复查。
