# 2020 年代海战的中俄舰队

[舰型及造型](../../tools/sea/m2/east.mjs)按中国 9 型、俄罗斯 8 型组织。年代覆盖多批舰船，舰名池包含该年代服役过的舰艇。年份限制以舰型为单位，同一型各舰的交付、维修、舰号更换和退役日期没有逐艘模拟。俄罗斯本年代的可选编队不含航母。两国的核潜艇只参与常规海战。

## 山东舰

中国航母采用 002 型山东舰，舷号 17。2019 年 12 月交付，参见[中国国防部的入列报道](https://eng.mod.gov.cn/xb/News_213114/TopStories/4856960.html)。舰岛和甲板布局参考 [CSIS 的山东舰介绍](https://chinapower.csis.org/china-aircraft-carrier-type-001a/)与[国防部发布的舰艇照片](https://eng.mod.gov.cn/xb/News_213114/TopStories/16394983.html)。

- 以本作库兹涅佐夫号的滑跃甲板规则为基础，重画甲板轮廓、双层指挥窗、舰岛天线、雷达和近防平台。前甲板没有俄罗斯重型反舰导弹舱盖。两部升降机分别在右舷舰岛前后。舰艏使用一条简化滑跑线，舰尾有斜角降落区。
- 本作固定编组为 16 架制空歼-15、8 架携弹攻击型、8 架挂反舰导弹型和 8 架反潜直升机。三种任务共用歼-15 机体。直升机以直-9 为代表，未单独模拟预警机编队。架数与任务分布是游戏设定。
- 近防系统分为三座近防炮和三座防空导弹架。不同公开资料对导弹架容量的标注不一，按 [CSIS 的表格](https://chinapower.csis.org/china-aircraft-carrier-type-001a/)采用每座 18 枚。炮座外形和火力沿用本作 30 毫米近防炮模型。

## 水面舰队与潜艇

| 舰型 | 在游戏中的表现 |
|---|---|
| 055、052D | 分别有 112 和 64 个通用发射单元。采用首批 052D 的较短飞行甲板。055 有双机库。每型划出 16 个反舰单元，其余用于防空，单独布置近程防空架。[Naval News 造舰报道](https://www.navalnews.com/naval-news/2020/08/shipyard-in-china-launched-the-25th-type-052d-and-8th-type-055-destroyers-for-plan/) |
| 054A、056A、022 | 054A 保留单机库，056A 有直升机甲板但没有常驻飞机。022 沿用双体造型，浮力和碰撞使用一个外包络。[056 型舰系列](https://www.navalnews.com/naval-news/2020/06/china-commissioned-its-ninth-type-056-corvette-so-far-in-2020/) |
| 093、039A、636 | 分别代表核动力和两支常规动力潜艇分队。水下航行与探测沿用现有规则，未单独模拟绝气推进。部分潜艇号为游戏编组标识。[美国海军战争学院有关中国潜艇编成的报告](https://www.govinfo.gov/content/pkg/GOVPUB-D208-PURL-gpo245980/pdf/GOVPUB-D208-PURL-gpo245980.pdf) |
| 1144.2、1164 | 保留上一年代两型重型水面舰的主体与武器布置。1164 型的舰名池只保留乌斯季诺夫元帅号和瓦良格号。 |
| 22350、20380 | 22350 采用早期通用垂发配置。20380 取首舰之后的防空导弹版。两型均可搭载卡-27。[22350 型](https://www.navalnews.com/naval-news/2020/05/severnaya-shipyard-launched-3rd-gorshkov-class-frigate-for-russian-navy/)及 [20380 型](https://www.navalnews.com/naval-news/2020/12/steregushchiy-class-corvette-aldar-tsydenzhapov-commissioned-with-russias-pacific-fleet/) |
| 21631 | 小型浅吃水导弹舰，带一座主炮和八个发射单元。游戏只装反舰型“口径”。[21631 系列](https://www.navalnews.com/naval-news/2024/06/russia-launches-final-buyan-m-class-corvette-fitted-with-kalibr-cruise-missiles/) |
| 885M、949A、636.3 | 分别采用“缟玛瑙”“花岗岩”和“口径”作为反舰导弹。885M 以喀山号为代表。潜艇导弹沿用现有水下发射模拟，未逐管还原发射机构。[885M 型](https://www.navalnews.com/naval-news/2020/12/russias-yasen-m-class-submarine-kazan-test-fires-oniks-missile/)与[俄新型潜艇交付记录](https://www.navalnews.com/naval-news/2022/01/russian-navy-commissioned-new-ssbn-ssgn-and-ssk-in-late-2021/) |

## 游戏估值与核验

舰炮沿用近似口径与射速的既有数据。055、052D、22350 的主炮使用单管 Xr13a，054A、056A 使用 Xr76a，20380、21631 使用 Xr10。两型俄制护卫舰以现有 SET-40 表现轻型反潜鱼雷。部分近防武器、天线和传感器沿用旧舰的模型或参数。声呐、电子战、结构参数和弹药效能含估值，核对舰型时不要把这些参数当作实舰性能资料。

在内存生成 17 型舰船的两档原始网格，检查顶点、炮座和武器位置，核对三型混装垂发的发射单元及弹数。山东舰两部升降机的行程均避开舰岛，六处近防武器的中心都位于飞行甲板轮廓外。起降、编队和海战结算另由整体验证覆盖。
