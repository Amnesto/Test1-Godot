# 现代陆战步兵与炮兵

`tools/modern/ground.ps1` 负责步兵、指挥组、架设武器和牵引火炮。2001–2010 年四国合计 40 张选兵卡，2020–2026 年六国合计 68 张，另有每国每时代各一支指挥组。班组按游戏中的任务选配。公开资料用于确认武器、服役时间与编制背景，不能据此推算具体部队的配发率、实战命中率或固定胜率。

## 美军两支队伍

- 2000 年代的游骑兵 `ua_ran` 按十年后期突击任务搭配。十人中六人用带抑制器的 M4A1，其中两支配 M203。另有一支 Mk 12、两挺 M249、一挺 M240B。迷彩作战服配头盔、上翻风镜、耳机、插板背心与弹袋。参考[陆军的 M4 配发记录](https://www.army.mil/article-amp/2471/army_positionm4_carbine_is_soldiers_battlefield_weapon_of_choice)、[2008–2009 财年武器预算中的抑制器项目](https://www.asafm.army.mil/Portals/72/Documents/BudgetMaterial/20082009/gta/ga-wtcv.pdf#page=102)及[陆军战斗头盔资料](https://www.army.mil/article/32850/advanced_army_combat_helmet)。全班步枪加装抑制器是本作选配，不能外推为全时期标配。
- 海军陆战队 `ua_mar` 由班长带三个四人组，配 M16A4、一支 Mk 12、三挺 M249 和三具 M203。外观用林地数码迷彩、棕色装具及战斗头盔。参见[战斗班手册](https://www.marines.mil/Portals/1/Publications/MCWP%203-11.2%20Marine%20Rifle%20Squad.pdf#page=17)及[2010 年装备资料](https://www.marines.mil/Portals/1/Publications/U.S.%20Marine%20Corps%20Concepts%20and%20Programs%202010_2.pdf#page=78)。
- 2020 年代的 `ya_ran` 换用折起的双筒夜视仪及配新弹种的消声 M4A1。`ya_mar` 采用带抑制器的 M27，全班保留三组和独立发射器。沿用十三人是便于比较两代火力的游戏取舍。陆战队的编制曾多次调整，参见[编制变动公告](https://www.marines.mil/News/Press-Releases/Press-Release-Display/Article/1516580/marines-announce-changes-to-ground-combat-element-aimed-at-improving-lethality/)和[抑制器配发公告](https://www.marines.mil/News/News-Display/Article/2459549/marine-corps-begins-widespread-fielding-of-suppressors/)。
- 步枪和机枪按实际持枪人区分声效、枪口火光。消声版采用单独的近远声源、较低音量和小股烟气，保留子弹掠过声。带 M203 的步枪发射榴弹时保留榴弹特效。同班未装抑制器的机枪仍有火光。未给整班额外隐蔽加成。

## 美军精确射手和双人狙击组

`tools/modern/us-infantry.ps1` 在原班组里安排一名精确射手。2000 年代游骑兵和海军陆战队使用 Mk 12，2020 年代这两个班与第 101 空中突击师的 `ya_ng` 使用 M110。五个班人数不变，各保留两具一次性 M72A3。双人狙击组在两个年代分别换装 M82A1、M107，观察手保留卡宾枪。反器材步枪采用既有 .50 穿甲弹物理，能否穿透取决于击中部位和防护。

## 2020 年代各国

下表计入 `tools/modern/fpv.ps1` 增加的六张 FPV 卡。携带架数和换机时间见[现代陆战与复测](modern20.md)。

| 选兵前缀 | 卡数 | 主要差异与资料 |
| --- | ---: | --- |
| 美国 `ya_` | 13 | 常规班用 M4A1、M249，参考 [M855A1 配发](https://www.army.mil/article/41283/army_begins_shipping_improved_5_56mm_cartridge)。空中突击班 `ya_ng` 单列 M7、M250，按本年代后期换装处理，参见[第 101 师试用](https://www.army.mil/article-amp/280826/101st_airborne_division_test_next_generation_squad_weapons)及[陆军定型公告](https://www.army.mil/article/285678/project_manager_soldier_lethality_announces_type_classification_approval_for_next_generation_squad_weapons_ngsw)。另有 M110 和 [M777A2](https://www.cpeae.army.mil/Project-Offices/PM-CAS/Organizations/Tactical-Artillery-Systems/Products/M777A2/)。 |
| 英国 `yb_` | 9 | 装甲步兵班采用 [L85A3](https://www.gov.uk/government/news/british-armys-rifle-set-for-multi-million-pound-upgrade)、[L129A1](https://soldier.army.mod.uk/media/ohohvvyw/soldier-apr-2010.pdf#page=65) 与 L7，伞兵班携带两挺通用机枪。 |
| 俄罗斯 `yr_` | 11 | [AK-12](https://odin.t2com.army.mil/WEG/Asset/d6ca9abe73ed0aa0e3439489f6286e51) 与 AK-74M 混装，空降、摩步、动员班保留不同配备。 |
| 中国 `yc_` | 12 | 按[191 式步枪](https://www.news.cn/mil/2023-12/18/c_1212316903.htm)、[精准射手型](https://www.news.cn/mil/2022-12/08/c_1211707835.htm)和[红缨-6](https://odin.t2com.army.mil/WEG/Asset/544eb8e0598967e4c9f7bca2ceedbaba)选型，后备班沿用 95 式。 |
| 乌克兰 `yk_` | 12 | 机械化班与国土防卫班保留 AK-74、AKM 等[苏式武器](https://asv.mil.gov.ua/sites/default/files/2026-12/zbroyarnya-2026-zbirnyk.pdf#page=157)。另设 [M4A1](https://www.armyrecognition.com/archives/archives-land-defense/land-defense-2022/m4a1-5-56mm-assault-rifles-donated-by-us-are-now-in-service-with-ukraine-army) 突击班、标枪、毒刺、M777 等[外援装备](https://media.defense.gov/2024/Oct/21/2003567968/-1/-1/0/UKRAINE-FACT-SHEET-PDA-68.PDF#page=1)。 |
| 伊朗 `yp_` | 11 | 采用 [G3 与 KL-7.62](https://www.salw.lv/materials/catalogues/en/1.machine-guns-automatic-and-semiauto.pdf#page=252) 两种步枪，另有 [MG3、RPG-7](https://salw-guide.bicc.de/pdf/countries/108/iran.std.en.pdf#page=2)、[图凡](https://odin.t2com.army.mil/WEG/Asset/Toophan_)、[米萨格-2](https://www.smallarmssurvey.org/sites/default/files/resources/SAS-SANA-Report-2024-MANPADS-MENA-region-EN.pdf#page=43)、D-30 和 107 毫米火箭炮。 |

## 取舍

- 夜视等级、插板覆盖、弹药系数和价格按游戏规则设定。后备役的防护随兵种变化。迷彩图案由程序生成，沿用原版骨架、皮肤和持枪动作，极近处部分手指、枪托与装具会相交。单独携带的榴弹发射器按班组既有弹药和动作结算。
- M7、M250 用独立的 6.8 毫米普通弹近似值。191 式沿用两种 5.8 毫米弹的游戏参数。红缨-6、米萨格-2 用同类红外制导近似，图凡采用早期陶式的规则。未据宣传值添加特殊穿透、抗干扰或必杀效果。
- 炮兵按照地图尺度压缩射程。M777 系列复用 M198 炮架和常规 155 毫米榴弹，MG3 及部分三脚架、迫击炮、防空筒复用同类外形及性能参数。

## 牵引榴弹炮仰角

`Squad.GunElevation.cs` 按炮架指定最大仰角，模型的耳轴和炮口长度用于确定实际发射位置。M198 与 M777 系列共用 1,275 密位（约 71.72°）的上限，参考[美国陆军 M777A2 规格](https://www.cpeae.army.mil/Project-Offices/PM-CAS/Organizations/Tactical-Artillery-Systems/Products/M777A2/)与[陆军火炮手册](https://rdl.train.army.mil/catalog-ws/view/100.ATSC/4BA86079-56B8-42E9-8F79-C340F08A9D39-1457034137314/tc3_09x81.pdf#page=178)。其余共用模型按炮型近似。仰角约束适用于实际弹道和画面。炮管随装填逐渐调到位，发射事件从炮口沿炮轴产生，身管独立后坐。

地图尺度下单独为牵引榴弹炮计算缩距射表。能直视瞄准点时优先使用低弧，有遮挡则尝试炮架容许的高弧。储存的炮弹参数和迫击炮射表保留原值。这里的飞行时间、仰角和落点属于游戏内结果。

`howitzertest` 核对模型坐标，检查实际发射与落地。阿拉曼地图种子 53，M198 和 M777A2 在 250 米约 23.4°，1,100 米通视约 24.5°、有遮挡约 64.8°。M252 迫击炮在 250 米仍可约 80.1°。用 `dev=ModernShow k=ya_155 d=1100 x=-750 out=直视.png` 和 `x=450` 复核两种仰角。

## 重建和验收

总表由 `tools/modern/build.ps1` 在原始数据上生成，基准目录需满足[建表脚本](../../tools/modern/build.ps1)开头的说明。外观资源在项目根目录用 PowerShell 7.5+ 和项目要求的 .NET 运行环境生成。

```powershell
Add-Type -Path sim/Io/UnitFile.cs,sim/Io/Pak.cs,sim/Io/MeshCodec.cs,tools/modern/ArmBake.cs,tools/modern/TroopBake.cs
[ModernArmBake]::Run("$PWD/data/proc")
[ModernTroopBake]::Run("$PWD/data")
```

`arm_m0.prc` 包含 20 种武器、各三档。人物资源分布在 `data/units` 和 `data/fine`，每套六档。每个目录均须包含 `ua_ran`、`ua_mar`、`ya_ran`、`ya_mar`、`ya_rif`、`yb_rif`、`yr_rif`、`yc_rif`、`yk_rif`、`yp_rif` 的 `.u` 文件。

Debug 启动时分别附上以下参数。第一项查枪口与消声器，第二项查声源，第三项检查两代美军外观。近景特效计数会随帧率和交火进程变化。

```text
dev=TipTest map=阿拉曼 kinds=ua_ran+ua_mar+ya_mar+ya_ran+ya_ng+ya_snp+yb_rif+ya_jav+yk_par+yk_rif|yc_hn6+yc_rec+yc_snp+yr_rif+yr_vdv+yr_igl+yc_rif+yr_snp+yp_rif+yp_rec d=135 t=0 secs=6
dev=SndTest clips=1
dev=TroopTest kinds=ua_ran,ua_mar,ya_ran,ya_mar n=4 gap=.74 clip=idle frame=1 cam=0,1.18,2.78 look=0,.99,0 yaw=0
```

六国混合回归一次覆盖 20 队、148 人。枪口定位核对 46,008 次，3,451 次可见火光均在画面枪口两厘米以内。21 串消声枪均无普通枪焰。其余 36 串应闪 137 次，实测 137 次。声音检查通过 374 段，抑制器近场音的连发间隔实测分别为 85 和 72 毫秒。枪口定位只检验画面挂点，模拟弹道仍按战斗系统计算。
