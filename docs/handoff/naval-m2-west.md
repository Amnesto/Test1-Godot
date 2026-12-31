# 2020 年代海战的美英舰艇

[舰型表和造型](../../tools/sea/m2/west.mjs)提供美国 8 型、英国 6 型。[装备表](../../tools/sea/m2/equipment.mjs)给出新增飞机、导弹和传感器的游戏参数。编队自动选舰使用[年份表](../../tools/sea/m2/maps.mjs)，手动可选本年代全部舰型。舰型与航空联队代表整个时期，不逐舰复原每一次换装、改名与调动。

## 航母

| 舰艇 | 游戏配置 | 资料依据 |
|---|---|---|
| 福特级 CVN-78 | 右舷后部缩小的舰岛、四条弹射轨道、三部舷侧升降机、三道拦阻索。固定翼战机全为 F-35C，分制空 20 架、轰炸 24 架、反舰 8 架，另有 MH-60R 6 架。 | [美国海军两代航母对照和甲板设备图，第 24–26 页](https://www.airpac.navy.mil/Portals/53/Documents/DVBrief2025.pdf?ver=ahvNuxhqczopfTYSE-6gUQ%3D%3D#page=24)、[舰载机升降机与弹药升降机的区别](https://www.navy.mil/DesktopModules/ArticleCS/Print.aspx?Article=2238781&ModuleId=685&PortalId=1)、[2022 年首次部署](https://www.navy.mil/Press-Office/News-Stories/article/3179931/gerald-r-ford-carrier-strike-group-departs-for-first-deployment/) |
| 伊丽莎白女王级 R08、R09 | 右舷双舰岛、两部舷侧升降机、舰艏滑跃坡。制空和攻击各 12 架 F-35B，另有“灰背隼”8 架。 | [英国海军舰级说明](https://www.royalnavy.mod.uk/equipment/ships/queen-elizabeth-class)、[2021 年 F-35B 部署](https://www.royalnavy.mod.uk/news/2021/june/22/210622-hms-queen-elizabeth-op-shader) |

福特级的全 F-35C 编成按游戏要求设定，机数、任务比例和反舰挂载均为假想。美军仅在本年代使用这一级航母。旧年代尼米兹级仍按自己的编制出动。游戏不单列舰载固定翼预警机、电子战机、运输机和专用加油任务。福特级的弹射轨道使用通用弹射规则，雷达用美军现有相控阵探测模型近似。英舰的滑跃起飞线和垂直起降点由同一套飞行甲板代码管理。

## 其他舰艇

- 美舰保留提康德罗加级和伯克 I、IIA 型。伯克 III 型配 SPY-6，按[首舰“杰克·卢卡斯”号](https://cnrnw.cnic.navy.mil/Portals/82/CNRNW/Documents/USS%20Jack%20H_%20Lucas%20Fact%20Sheet%20-%20May2025.pdf?ver=5X-oxgtBFuFyVQI_Qf499Q%3D%3D#page=1)在 2023 年开始进入自动编队。各批次使用不同防空弹配置，实际舰队中的逐舰装填情况不在模拟范围内。
- [独立级濒海战斗舰](https://www.history.navy.mil/research/histories/ship-histories/danfs/m/mobile-v--lcs-26-.html)用三体外形和宽艉甲板表现。浮力与碰撞使用一个包络。57 毫米炮用已有同口径 `Xr57` 单管代用，反舰箱和近防发射架借用现有几何。游戏只提供一种水面作战任务配置。
- 英舰包括 [45 型驱逐舰](https://www.royalnavy.mod.uk/equipment/ships/daring-class)、[23 型护卫舰](https://www.royalnavy.mod.uk/organisation/units-and-squadrons/type-23/hms-kent)和 [NSM 改装型](https://www.royalnavy.mod.uk/news/2024/december/17/20241217-naval-strike-missile-hms-portland)。改装型从 2024 年开始自动配属。两批 23 型共用 CAMM 和 997 型雷达。45 型防空弹仍以“紫菀”30 代表混装。
- 水下作战由美方[洛杉矶级与弗吉尼亚级](https://www.navy.mil/Resources/Fact-Files/Display-FactFiles/Article/2169558/attack-submarines-ssn/source/attack-submarines-ssn/)、英方[特拉法尔加级末艇](https://www.royalnavy.mod.uk/news/2024/december/12/20241212-triumphant-triumph-returns-home-ahead-of-decommissioning)和[机敏级](https://www.royalnavy.mod.uk/organisation/units-and-squadrons/astute-class/hms-anson)承担。弗吉尼亚级第三批艇艏以两处大直径盖板区分。对陆巡航导弹未计入海战火力。

## 核验

在内存中拼装 14 型舰的高低精度几何，检查所有顶点坐标为有限值、舰名与舷号数量一致、炮架在船界内、发射架及近防炮数量和配置相符。福特级三部升降机与伊丽莎白女王级两部升降机均位于舷侧，未与舰岛占位重叠。
