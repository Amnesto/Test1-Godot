# 2001–2010 年海战的美英舰艇

数据入口是 `tools/sea/m0/west.mjs`。从冷战末期舰体深拷贝，单独定义本年代的舰名、模型、装备和物理表。生成流程与其余舰艇共用 `tools/sea/m0/build.mjs`。六张海图的自动编组按 `maps.mjs` 所列的服役窗口筛选，手动选船允许跨年搭配。年份按舰型或联队计，随机抽到的具体舰名、舷号和装备没有逐月校对改装与调动记录。

## 美国

| 键 | 在游戏里的表现 | 核对依据 |
| --- | --- | --- |
| ua_nim | 尼米兹级，保留母型的弹射器与升降机。按尼米兹号 2010 年初的第 11 联队，F/A-18E、F/A-18C、F/A-18F 分别承担制空、轰炸和反舰。SH-60F 代表联队直升机，支援和运输机未单列。舰名池和自动配舰窗口按级别保留，采用统一的 2010 年配置。两处近防位换为滚体导弹，发射架共用海麻雀外形。 | [尼米兹号历次部署](https://www.navysite.de/cvn/cvn68deploy.htm)、[VFA-14 沿革](https://www.airpac.navy.mil/Organization/Strike-Fighter-Squadron-VFA-14/About-Us/History/)和[美国海军史料中的首次部署记录](https://www.history.navy.mil/content/history/nhhc/today-in-history/june-24.html) 和 [第 11 舰载机联队沿革](https://www.airpac.navy.mil/Organization/Carrier-Air-Wing-CVW-11/About-Us/History/) |
| ua_tic | 从 CG-52 起的提康德罗加级。拆除前后双臂发射架，换成前后垂发区。 | [美国海军巡洋舰资料](https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2169861/cruisers-cg/) 和 [Mk 41 概况](https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2167856/mk-41-vls/) |
| ua_bur、ua_b2a | 伯克 I 与 IIA 型。单门舰炮、前后垂发、四面雷达、双烟囱。早期型有“鱼叉”和起降区，IIA 的后垂发区抬高，改配双机库及两架“海鹰”。 | [美国海军 DDG-51 系列资料](https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2169871/destroyers-ddg-51/source/destroyers-ddg-51/) |
| ua_spr | 斯普鲁恩斯级晚期改装，舰首换成垂发区，保留双炮与机库。自动编组截至 2005 年。 | [美国海军舰史](https://www.history.navy.mil/research/histories/ship-histories/danfs/s/spruance.html) 和 [末舰退役报道](https://www.globalsecurity.org/military/library/news/2005/09/mil-050927-nns02.htm) |
| ua_per | 长舰体佩里级。采用拆除 Mk 13 后的护航构型，年代初期也共用这一版，舰炮与两架“海鹰”保留。 | [美国海军“埃尔罗德”号舰史](https://www.navsea.navy.mil/Portals/103/Documents/TeamShips/SEA21/InactiveShips/Historic/2015/ELROD-FFG55-FINAL-DOI.pdf?ver=mkd9m9TvbHv1Nne1kWa1bg%3D%3D#page=4) |
| ua_los、ua_vrg | 洛杉矶级 688I 和弗吉尼亚级第一批，后者从 2004 年起可自动编入。艇首水平舵、围壳与前甲板筒盖各有表现。 | [美国海军攻击核潜艇资料](https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2169558/attack-submarines-ssn/source/attack-submarines-ssn/) |

## 英国

| 键 | 在游戏里的表现 | 核对依据 |
| --- | --- | --- |
| ub_inv、ub_ark | 无敌级拆除“海标枪”后加宽舰首飞行甲板。2001–2006 年用“海鹞”FA.2 和“鹞”式混编。2007–2010 年用“皇家方舟”号的后期联队，保留攻击机和反潜直升机。 | [英国议会关于海军航空兵的答复](https://hansard.parliament.uk/lords/2004-11-01/debates/45d2fbbf-ff74-4d41-a154-aa616f293141/WrittenAnswers) 和 [最后一架“鹞”离舰](https://www.gov.uk/government/news/last-harrier-jet-launch-from-hms-ark-royal) |
| ub_42 | 42 型第三批，加长舰体，舰桥两舷设近防炮。 | [英国国防部的舰型记录](https://assets.publishing.service.gov.uk/media/5a80bcbce5274a2e8ab51dff/DSA_ship_recycling_report_Gloucester_Edinburgh_York_Web.pdf#page=5) 和 [皇家海军的近防炮沿革](https://www.royalnavy.mod.uk/news/2023/november/02/20231102-phalanx-gun-system-receives-18m-revamp) |
| ub_45 | 勇敢级，高塔球形雷达罩、后部搜索雷达、48 单元垂发和大机库。按 2009 年首舰入役开放，采用 2010 年试射时期的假想可战状态。 | [皇家海军“勇敢”号舰历](https://www.royalnavy.mod.uk/organisation/units-and-squadrons/destroyers/hms-daring) 和 [英国国防部试射报道](https://www.gov.uk/government/news/royal-navy-fires-sea-viper-from-type-45-destroyer) |
| ub_22、ub_23 | 22 型第三批保留两座可转向的箱式“海狼”发射架，23 型改为 32 单元垂发、大机库与单架“灰背隼”。 | [英国国防部“康沃尔”号舰历](https://www.gov.uk/government/news/crew-bids-farewell-to-hms-cornwall) 和 [皇家海军公爵级资料](https://www.royalnavy.mod.uk/equipment/ships/duke-class) |
| ub_tra、ub_ast | 特拉法尔加级与机敏级首艇。机敏号按 2010 年入役和试航开放，允许在假想遭遇战中提前投入战斗。 | [皇家海军“托贝”号舰历](https://www.royalnavy.mod.uk/news/2017/july/18/170718-submariners-celebrate-hms-torbay-s-proud-service) 和 [“机敏”号舰历](https://www.royalnavy.mod.uk/organisation/units-and-squadrons/astute-class/hms-astute) |

## 近似与检查

- 模型中的 L 按水线长度处理，首尾外伸另计。局部几何、吃水、分舱、舰员、航速、携弹分配、传感器性能、潜深、噪声、战斗部与装填参数中未能从公开概况核实的部分，采用同类舰艇数据和游戏估值。点数用于游戏采购。
- 垂发阵列画出规则网格，冷战末期舰艇的起重机占位未单独雕刻。美国多用途发射区只统计本游戏中能用的弹种。潜艇前甲板的筒盖是造型细节，未实现对陆巡航导弹任务。
- 美舰的反潜火箭沿用 `asroc46`。没有独立发射架时，`SeaHulls.Build.cs` 在分配防空弹后借用垂发区位置，并保留 `MountK.Rocket`，以便反潜系统正常扣弹。伯克 IIA 前后两组区域分别绑定改进型海麻雀和标准弹，避免后分配的弹种只能使用默认舷侧位置。
- 英舰的部分雷达、声呐和近防炮借用同类模型与规则，尤其是 22 型第三批的近防系统以已有的“密集阵”代替。45 型只用一种“紫菀”表现混装防空弹。舰载机沿用母型的飞行、折翼及甲板动作。
- 用 `geoFor` 和 `build` 在内存中检查两级网格坐标、导弹、飞机、传感器、鱼雷管、垂发区与近防炮关联。16 型均通过，水面舰合计 46 管鱼雷和 9 组垂发。正式模型包与对局验证见本年代总交接。
