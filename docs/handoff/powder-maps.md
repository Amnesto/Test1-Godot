# 火药时代七国的六处战场

沿用 m000 至 m146 的编号。从[三十年战争](../../tools/tyw/maps.json)、[七年战争](../../tools/syw/maps.json)、[拿破仑战争](../../tools/nap/maps.json)各增加两个实战片段。每个片段只选一段交锋，河岸、道路、村落和坡度按游戏视野与行军距离缩绘，南北指开局位置。主将代表相应部队或战区的指挥层。历史配兵用 `add` 设定最低队数、用 `no` 排除不在场的兵种。手选仍可用该国所有常规兵卡。

| 编号 | 年份和战场 | 南方 | 北方 | 目标 | 建筑母本和数量 |
|---|---|---|---|---|---|
| m147 | 1619 萨尔浒 | tm 明军西路 | tq 后金八旗 | 北攻萨尔浒山营地 | m133，24 |
| m148 | 1629 特尔恰纳 | pl 波兰立陶宛 | sw 瑞典 | 遭遇 | m054，12 |
| m149 | 1759 库讷斯多夫 | px 普鲁士 | sr 俄国 | 南攻俄军主高地 | m050，31 |
| m150 | 1762 维拉韦利亚 | ge 英葡突袭队 | ss 西班牙 | 南攻河岸炮位 | m100，17 |
| m151 | 1799 塔博尔山 | fr 法国 | no 奥斯曼 | 遭遇 | m015，14 |
| m152 | 1803 阿萨耶 | gb 东印度公司军 | ni 印度马拉塔联军 | 遭遇 | m135，22 |

## 史料与战场取舍

- **萨尔浒**取杜松分兵去吉林崖之后、努尔哈赤集中兵力攻明军山营的一段。南侧高地为守军营地，西侧深河留渡口。历史配兵剔除明军红夷大炮、后金红衣炮和成建制汉军鸟铳手。[黄朴民《萨尔浒之战》](https://www.aisixiang.com/data/117035.html)
- **特尔恰纳**取瑞军后卫被击破、距离村庄约七公里的追击战。科涅茨波尔斯基与古斯塔夫二世均亲自参战。历史配兵只取双方交锋的骑兵，帝国援骑并入联邦一侧。瑞军步兵和辎重另向什图姆撤退，村内初战的火枪和炮没有随队加入这一段。小丘、林缘和浅溪用来划分骑兵展开的路线。[波兰军事博物馆](https://muzeumwp.pl/timeline/bitwa-pod-trzciana/)及 [Histmag 对战斗阶段的考证](https://histmag.org/Lew-Polnocy-ucieka-przed-husaria-bitwa-pod-Trzciana-27-czerwca-1629-9646)
- **库讷斯多夫**取普军由俄军左翼向主阵地推进的一段。两处山脊之间留出谷地，池塘一带用湿地缩绘。萨尔特科夫统率俄军，奥地利援军未另列一方。[七年战争战场资料及战图](https://www.kronoskaf.com/syw/index.php?title=1759-08-12_-_Battle_of_Kunersdorf)
- **维拉韦利亚**从查尔斯·李率英葡军渡过塔霍河后开始，争夺两处高地间的炮位。英葡突袭队使用英军兵表，用雾天表现夜袭时的有限视野。阿兰达伯爵代表西班牙战区指挥层，炮位现场指挥官未单列。[英国第十六轻龙骑兵团史](https://upload.wikimedia.org/wikipedia/commons/7/7d/Historical_record_of_the_Sixteenth%2C_or%2C_The_Queen%27s_Regiment_of_Light_Dragoons%2C_Lancers_%28microform%29_-_containing_an_account_of_the_formation_of_the_regiment_in_1759_and_of_its_subsequent_services_to_%28IA_cihm_48350%29.pdf#page=35)和[葡萄牙边防史料](https://www.altotejo.org/acafa/docsn6/linha_talhadas_moradal_113_203.pdf#page=13)
- **塔博尔山**取克莱贝尔师在山下平原与大马士革援军接战的一段，山峰位于战场边缘。奥斯曼方由阿卜杜拉帕夏指挥。拿破仑后续援兵没有编进开局。[塔博尔山战役详述](https://www.napoleon-empire.org/batailles/mont-thabor.php)
- **阿萨耶**从韦尔斯利的部队渡河、波尔曼把马拉塔步兵转向后开始。旋转战场朝向，凯特纳河在西，保留渡口，朱阿河在东，按浅水处理。东印度公司一方用英军兵表概括英军和当地步兵。[南佛罗里达大学藏图](https://etc.usf.edu/maps/pages/10500/10542/10542.htm)和[萨卡尔战史](https://indike.org/pramana/ins.general.sarkar-1932.v4.c58)

## 重制与核对

在仓库根目录运行。已有成品包时可略过第一个循环，单独复查。重制会改写地图登记与游戏数据库，应与兵表更新串行操作。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
foreach ($era in 'tyw','syw','nap') {
    dotnet $bench rrmaps tools/$era/maps.json
    dotnet $bench newnat data tools/$era/spec.json data
}
dotnet $bench powdermapstest
dotnet $bench landtest data
foreach ($p in @{'tyw'='tm,tq,pl';'syw'='sr,ss';'nap'='no,ni'}.GetEnumerator()) {
    dotnet $bench pairtest "era=$($p.Key)" "nat=$($p.Value)" hist=1 n=2 seed=23 par=4
}
```

- [制图器](../../bench/RrMaps.cs)按最近的河岸统一切河床、清植被，渡口设在第一条河上。村落移动时清掉母本的湖泊，独立风车连同其地基保留原位。隔离重制 m138 至 m152 的 30 个 `.land` 和 `.view` 文件，SHA-256 逐一相同。
- [专项测试](../../bench/PowderMapsTest.cs)查河道深浅、渡口、地标、120 座建筑的中心和墙角、两档建筑网格、主将、攻守目标、手选兵卡与 720 次历史配兵。地图尚未登记时可先跑 `powdermapstest terrain`。六图没有网页版逐点样本，`landtest` 对它们运行同一套地形断言。
- [老式战术](../../sim/Ai/Chief.Old.cs)原先让纯骑兵不断退到自身前沿的后方。现在常规纯骑兵在遭遇战主动推进、尚未选中目标时，按原横向间隔接近敌阵。混编部队、攻守战、骑射、战象和战车仍走原战术。种子 23 的特尔恰纳首个骑兵伤亡发生在 77.7 秒，双方平均向前推进 185 和 146 米。专项检查双方都靠近并实际交战，胜负由模拟决定。
