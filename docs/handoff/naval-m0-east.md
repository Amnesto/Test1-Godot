# 2001–2010 年海战的俄中舰队

舰型与造型在 [east.mjs](../../tools/sea/m0/east.mjs)。俄中各九型，名称对应整个年代可选的代表舰。自动选舰按 [maps.mjs](../../tools/sea/m0/maps.mjs) 的舰型服役窗口过滤，未模拟逐艘舰的大修、调防、换名及入役月份。除成组采购的小艇外，舰名池会限制舰数。同型舰采用一套游戏数据。

## 俄罗斯

舰队范围参考 [瑞典国防研究院 2011 年评估的海军部分](https://sv-4.ptn.foi.se/rest-api/report/FOI-R--3474--SE#page=120) 和 [美国海军学会对俄海军的回顾](https://www.usni.org/magazines/proceedings/2012/march/renaissance-russian-navy)。无畏级、现代级等老舰保留原有的船体与主要装备，船名改用本年代代表舰。

| 舰型键 | 选取的状态 | 主要取舍 |
| --- | --- | --- |
| `ur_kuz` | 1143.5 型库兹涅佐夫号 | 单独绘制滑跃舰艏、斜角甲板、右舷舰岛和两部升降机。苏-33 分为制空和挂弹两组，配卡-27，游戏内固定搭载量按可用机数估计。 |
| `ur_kir` | 1144.2 型彼得大帝号 | 舰尾一座双联 130 毫米炮。以两种舰空导弹和通用速射炮近似不同批次的远近程防御设备。 |
| `ur_sla` | 1164 型莫斯科、乌斯季诺夫元帅、瓦良格 | 沿用现有 1164 型重型反舰弹模型与性能，未另外拆分各舰换弹时间。 |
| `ur_sov` | 956 型现代级 | 保留前后两座双联主炮。 |
| `ur_uda` | 1155 型无畏级 | 双机库、双直升机。校正舰尾圆形发射单元排列，使首尾合计八组。 |
| `ur_tar` | 1241.1М 型毒蜘蛛 III 级 | 小型导弹艇，沿用原有四弹配置。 |
| `ur_osc` | 949А 型奥斯卡 II 级 | 核动力巡航导弹潜艇。仅取本年代代表艇，不列库尔斯克号。 |
| `ur_vic` | 671РТМ 系列维克托 III 级 | 以既有攻击核潜艇模型代表仍服役的同系艇。 |
| `ur_kil` | 877 型基洛级 | 常规动力鱼雷艇型，沿用原有耐压壳估值。 |

航母轮廓、滑跃和舰载机参考 [库兹涅佐夫级概况](https://en.wikipedia.org/wiki/Kuznetsov-class_aircraft_carrier) 与 [库兹涅佐夫号舰历](https://en.wikipedia.org/wiki/Russian_aircraft_carrier_Admiral_Kuznetsov)。巡洋舰参考 [俄文化机构的彼得大帝号模型说明](https://ar.culture.ru/en/subject/model-tarkr-pyotr-velikiy)，潜艇参考 [NTI 俄潜艇型号汇总](https://www.nti.org/analysis/articles/russian-submarine-models/)。

## 中国

该年代包括早期进口舰、国产防空舰和常规潜艇。两艘 956E 仍保留后主炮，未套用后期 956EM 的配置。未加入到下个年代才入役的航母。舰型、批次和相对年代参考 [美国国会研究处 2010 年报告](https://www.everycrsreport.com/files/20101201_RL33153_687f44dc9b89fc6de4dc375a2fded19facdb6bc7.pdf#page=25)、[美国国防大学出版的中国海军研究](https://ndupress.ndu.edu/portals/68/documents/books/chinese-navy.pdf#page=144) 和 [美国海军学会的防空驱逐舰回顾](https://www.usni.org/magazines/proceedings/2021/june/air-defense-destroyers-plan)。

| 舰型键 | 选取的状态 | 主要取舍 |
| --- | --- | --- |
| `uc_052c` | 首批兰州、海口 | 四面雷达阵列、首六组尾两组圆形发射装置，每组六单元，共 48 枚。 |
| `uc_052b` | 广州、武汉 | 与 052C 的线型接近，采用单臂发射架、旋转雷达和四组反舰弹发射箱。 |
| `uc_054a` | 2010 年末以前六舰 | 32 个方形发射单元、单机库、单烟囱。游戏内全部计作防空弹。 |
| `uc_956` | 杭州、福州 | 引进的首批现代级，使用国内涂装。直升机采用卡-27 系列通用模型。 |
| `uc_051` | 051B 型深圳舰 | 大改装前的双机库、双联 100 毫米主炮、短程防空导弹与四座双联小炮。 |
| `uc_022` | 022 型双体导弹艇 | 两侧穿浪艏、蓝灰外板、倾斜驾驶室与舰尾双发射箱。碰撞与进水按公共船体包络计算，两片船体没有独立浮力。艇号为游戏顺序编号。 |
| `uc_039` | 宋级 | 采用后续艇的平滑围壳和围壳舵，未另做首艇的阶梯状围壳。 |
| `uc_091` | 汉级后期艇 | 取 403 至 405 艇。与宋级共用游戏内的国产重型鱼雷，按全期代表性配置处理。 |
| `uc_636` | 首批进口 636 型 | 两艘常规动力潜艇。仅装备鱼雷，未套用后续 636M 的导弹装载。 |

武汉和海口参加护航的舰历见 [国防部首批护航编队回忆](https://www.mod.gov.cn/gfbw/wzll/hj/4887519.html?big=fan)。另参考 [051B 型舰历](https://www.seaforces.org/marint/China-Navy-PLAN/Destroyers/Type-051B-Luhai-class-DDG.htm)、[054A 型舰名和交付时间](https://www.seaforces.org/marint/China-Navy-PLAN/Frigates/Type-054A-Jiangkai-II-class.htm)、[AFCEA 对双体导弹艇的介绍](https://www.afcea.org/signal-media/west-22/catamarans-glide-through-chinese-waters?hl=en-US) 和 [美中经济与安全评估委员会听证附件的常规潜艇名录](https://www.uscc.gov/sites/default/files/2023-04/April_13_2023_Hearing_Transcript.pdf#page=135)。

## 数值与检查

- 造型长度采用游戏水线长度。排水量、吃水、速度、人员、武器携量按公开概况和同类舰取代表值。防护、损伤、噪声、探测、反制、射击通道数和采购点数均为游戏估值。改动过的物理记录以「估」开头，沿用旧物理记录的舰艇保留原出处。
- 主炮、舰载近防炮和部分搜索设备复用现有模型。国产单管 100 与 76 毫米炮分别采用 `Xr10` 和 `Xr76a` 近似，舰艇速射近防炮复用 `a63`。各舰的传感器组合、火控性能与鱼雷批次均作简化。
- 052C 使用 [nv_iron10.js](../../tools/sea/bake/gen/nv_iron10.js) 的六联圆形发射单元。检查高低精度船体的顶点数值和造型标签时，052C 两处应为 36 和 12，054A 应为 32，库兹涅佐夫号为四组各 48。四型国产大舰的两侧鱼雷管均应各为三管。
- [deck.mjs](../../tools/sea/bake/deck.mjs) 从飞行甲板布局推导升降机、停机障碍、着舰带与滑跑线。库兹涅佐夫号使用一条游戏滑跑线，模型不绘制弹射挡焰板。舰岛两侧的升降平台与舰岛障碍范围互不重叠。
