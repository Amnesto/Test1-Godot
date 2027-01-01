# 火药时代的七支陆军

三份兵表分别在[三十年战争](../../tools/tyw/spec.json)、[七年战争](../../tools/syw/spec.json)、[拿破仑战争](../../tools/nap/spec.json)。新增 54 张可购兵卡、7 个将领兵种。每家至少两名将领，特定对手或战例可指定人名。旧时代同名国家保留各自兵表。另见[六处战场](powder-maps.md)、[兵模](powder-art.md)和[海战](powder-sea.md)。

| 时代 | 国家 | 将领举例 | 可购兵卡 | 步骑炮预算百分比 | 一万经费均衡预设的步骑炮队数 |
|---|---|---|---:|---|---|
| tyw | pl 波兰立陶宛 | 科涅茨波尔斯基、霍德凯维奇 | 7 | 38／51／11 | 7／7／1 |
| tyw | tq 清朝（含后金） | 努尔哈赤、皇太极 | 6 | 42／48／10 | 7／6／1 |
| tyw | tm 明朝（晚明） | 袁崇焕、孙承宗 | 7 | 57／22／21 | 9／3／3 |
| syw | sr 俄国 | 萨尔特科夫、费尔莫尔 | 8 | 57／20／23 | 7／3／3 |
| syw | ss 西班牙 | 阿兰达伯爵、萨里亚侯爵 | 8 | 66／19／15 | 9／3／2 |
| nap | no 奥斯曼 | 杰扎尔帕夏、阿卜杜拉帕夏 | 9 | 55／26／19 | 9／4／2 |
| nap | ni 印度（马拉塔） | 波尔曼、马哈吉·辛迪亚 | 9 | 49／29／22 | 8／5／2 |

各项经费按整队购买，最后一列取种子 1 至 24 的均值，不计自动配发的将领。下马龙骑兵按步兵计。卡内人数、番号、服装、经费和命中训练参数为游戏取值，各战例默认可编辑全兵表。历史回归另按交战年份和所取片段限制部队。

## 兵器与依据

- **波兰立陶宛**。翼骑兵以半身板甲、无甲坐骑和长骑枪接敌，锁甲旗骑兵持短矛接应。[波兰军事博物馆](https://muzeumwp.pl/mwpedia/kopia-husarska-z-xvii-wieku/)记载骑枪常长 4.5 至 5 米。模型取 4.8 米，握点前 3.95 米。`kopiaC` 沿用 `lanceC` 的能量、受力和枪头参数，单独设触及距离。`phys/melee.json` 的 `fullReach` 只在这把骑枪上启用。`Form.Move` 在本次冲锋首击前按武器的 `Reach` 出手，`Form.Fight` 消耗首击后用马刀，接敌门槛恢复普通骑兵的 2.7 米。旧武器保留冲锋时的 3.4 米门槛，包括 `kontosC`。最终命中、格挡和伤害仍由原物理逻辑结算。这项检查追踪出手，不统计击杀或渲染时的武器姿态。纯骑遭遇战的行军 AI 修复见[战场说明](powder-maps.md)。
- **晚明**。鸟铳、三眼铳、佛郎机、红夷大炮分开。三眼铳可放三发，打空后以铁铳作锤。藤牌刀手接敌前掷一支标枪。[《明史》卷九十二](https://zh.wikisource.org/zh-hant/明史/卷92)记佛郎机用子铳换装。游戏用原有 `gfol` 的较短装填时间表现，不逐件模拟换子铳。红夷大炮采用同代西式长炮。
- **后金与清初**。[故宫博物院的大阅条目](https://www.dpm.org.cn/lemmas/239621.html)记有骑射、鸟枪、火炮等项目。八旗步弓手、弓骑和披甲骑兵共用 `bann` 护甲，步弓 `bow_qing`、骑弓 `bow_hq` 分开。汉军鸟铳手和炮手穿布衣。[LIANG Yong 的论文所引《清实录》](https://publikationen.uni-tuebingen.de/xmlui/bitstream/handle/10900/110639/The%20Wealth%20of%20a%20Rising%20Empire-LIANG%20Yong_HUV2.pdf?isAllowed=y&sequence=1#page=196)涉及天聪五年的铸炮。1619 年萨尔浒回归编成去掉双方西式大炮及后金汉军鸟铳手。
- **俄国与西班牙**。俄军可配线列兵、掷弹兵、四类骑兵和两类炮。[俄罗斯大百科全书](https://old.bigenc.ru/military_science/text/1976385)记载独角兽炮在 1757 至 1759 年间发展。`sr_ein` 沿用半普特独角兽炮 `gein`，常距弹药配比为 65% 爆炸弹、35% 实心弹，近距可换霰弹。[西班牙陆军的卢西塔尼亚团史](https://ejercito.defensa.gob.es/unidades/Madrid/bripacii/Historial/Historia_del_Lusitania_8.html?__locale=es)记载龙骑兵参加 1762 年葡萄牙战事。王家近卫和龙骑兵分别编队。
- **奥斯曼**。保留耶尼切里与塞利姆三世的[新军](https://islamansiklopedisi.org.tr/nizam-i-cedid)两条兵卡。两者均用燧发枪，前者拔刀，后者持刺刀并可结方阵。行省兵、阿尔巴尼亚散兵、埃及马穆鲁克等代表不同时点和地区可动员的部队。
- **印度**。取马拉塔诸侯的军队，欧训步兵和掷弹兵参照[马哈拉施特拉邦志所述辛迪亚军的欧式训练](https://www.gazetteers.maharashtra.gov.in/cultural.maharashtra.gov.in/english/gazetteer/History%20Part/History_III/chapter_5.pdf#page=13)，使用燧发枪、刺刀和布质军服。德干火绳枪手借用 `arq_c` 的火绳枪弹道。依[萨塔拉地方志](https://gazetteers.maharashtra.gov.in/Satara/english/SDGrevised/2%20HISTORY.pdf#page=34)区分配马与自备马的骑手，具体武器按游戏分工配置。

`NewNat` 的 `as` 给出模型母本。炮兵另以 `battery` 取得火炮、弹种、射表和牵引，物理表别名与 `GUNOVER`、`TW`、`resolved` 一并处理。明清西式大炮与波兰野战炮复用 `g17`，以 110 毫米、4.4 千克铁弹、393 米每秒、近距 90 粒霰弹近似同期炮类，未配爆炸弹。各军火炮口径、装填与霰弹数均为游戏模型，不代表某门实物的实测。

晚明鸟铳手每人约 4.96，经费接近嘉靖万历明军的 4.82。清初汉军鸟铳手每人约 4.66，原有八旗绿营兵表的鸟铳手约 4.54。晚明、清初西式炮队分别花费 735、695，同型西班牙野战炮花费 710，佛郎机维持 600。按同类定价和队伍配置复核，保留各军火器与骑兵差异。

## 重建与复测

先按[战场说明](powder-maps.md)准备 m147 至 m152。以下命令从仓库根目录执行。`newnat data` 为新增兵种补写物理条目，已有的 `phys/kinds.json` 条目需与兵表同步维护。另用隔离副本重跑生成和 `physdbtest fit`，核对 game、common、maps、fit、kinds、guns、melee 七份 JSON 的 SHA-256 均未变化。

```powershell
dotnet build bench/Bench.csproj -c Release
$bench = 'bench/bin/Release/net10.0/Bench.dll'
foreach ($era in 'tyw','syw','nap') { dotnet $bench newnat data tools/$era/spec.json data }
dotnet $bench physdbtest
dotnet $bench powdertest
dotnet $bench powdertest mixed
dotnet $bench powdermapstest
dotnet $bench pairtest era=tyw 'nat=pl,tq,tm' n=1 seed=23 par=6
dotnet $bench pairtest era=syw 'nat=sr,ss' n=1 seed=23 par=6
dotnet $bench pairtest era=nap 'nat=no,ni' n=1 seed=23 par=6
```

- 物理库 109707 项通过。七国各 5 个预设、24 个种子，共 840 次配兵通过，所有兵种均能入选，七军混战可用。
- 特尔恰纳种子 23，各两队主力骑兵，追踪至至少 10 名翼骑先后用枪和刀。纯骑兵在 124.8 秒时 45 人出枪、10 人随后换刀，两种出手最远分别为 3.926、2.664 米。各添一队火枪手后，162.7 秒时 47 人出枪、11 人随后换刀，最远 3.917、2.676 米。
- 开放对局按同代等经费交换双方，42、18、30 场均结束。波兰立陶宛 1／16，清朝 8／16，明朝 15／16，俄国 6／10，西班牙 5／10，奥斯曼与印度各 8／16。单种子样本受地图、预设和交战方式影响很大。例如同一波兰兵表在特尔恰纳追击战的两场历史回归中都取胜。胜率仅作观察，未按胜率调价。
