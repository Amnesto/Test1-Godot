# 2001–2010 年陆战车辆

四国共 20 张车辆卡。选取年代后期的一组装备，旧车与当时已经交付的新车并列。剧本另设禁用清单，见 `tools/modern/scenarios.ps1`。不能把列表当作四国任一部队在十年中每一年都有的编制。

| 阵营 | 主战坦克 | 机械化步兵与侦察 | 近程防空 |
| --- | --- | --- | --- |
| 美国 | M1A2 SEP | M1126 史崔克、M2A3 | 复仇者 |
| 英国 | 挑战者 2 | FV432、武士、弯刀 | 风暴 HVM |
| 俄罗斯 | T-72B、T-80BV、T-90A | BTR-80、BMP-2 | 通古斯卡 |
| 中国 | 96 式、99 式 | 63C 式、86 式 | 95 式 |

## 资料和取舍

- 美军原有的运兵车卡改为 M1126“史崔克”。沿用选兵编号 `ua_113`，车型键为 `m1126`。八轮底盘，两名车组和九名步兵，遥控武器站搭载 M2 重机枪，步兵从车尾上下。2001 年谷地交锋不提供此车。改动只影响 2000 年代这一张卡，冷战原型仍可用。[美军装备手册](https://asc.army.mil/docs/wsh2/2007-wsh.pdf#page=244) · [车型识别图册](https://www.benning.army.mil/infantry/ARTB/RSLC/content/pdf/20240321%20Vehicle%20Identification%20Study%20Guide_Updated.pdf#page=46) · [美军在伊拉克的部署记录](https://www.armyupress.army.mil/Portals/7/combat-studies-institute/csi-books/OnPointII.pdf#page=352)

- 美军《装甲兵》[2001 年 9–10 月刊](https://www.benning.army.mil/Armor/eARMOR/content/issues/2001/SEP_OCT/ArmorSeptemberOctober2001web.pdf#page=44)记载了 M1A2 SEP 的早期列装。[美陆军 ODIN 的布雷德利条目](https://odin.t2com.army.mil/WEG/Asset/2653512fc2f2d3c71f23d1b4f54cb26f)区分了 M2A3 和缺少车长独立热像仪的 ODS SA。M2A3 按常规装甲配置处理，未附加全套反应装甲。[美陆军 1989 财年史](https://history.army.mil/portals/143/Images/Publications/catalog/101-21.pdf#page=229)可核对复仇者的轮式载车和八枚待发毒刺。
- 英军[挑战者 2 资料](https://www.army.mod.uk/learn-and-explore/equipment/combat-vehicles/challenger-2)列出四人车组和 120 毫米 L30A1 线膛炮。[星光系统](https://www.army.mod.uk/learn-and-explore/equipment/artillery-and-air-defence/starstreak-high-velocity-missile)列明车载型八枚待发，使用持续跟踪。模拟中将三枚飞镖并作一次命中，使用对空指令制导的持续跟踪判定。与实际的乘波制导有区别。
- [美军《装甲兵》2010 年 6–8 月刊](https://www.benning.army.mil/armor/eARMOR/content/issues/2010/JUN_AUG/ArmorJuneAugust2010web.pdf#page=49)同时提到 T-90A、热像器材采购和俄军旧弹仍在大量使用。这里的 T-90A 取带炮手热像仪的后期批次，旧 T-72B 和 T-80BV 仍保留原有夜视和火炮。未引入 T-72B3、T-90M、更新型长杆弹和主动拦截。
- [美陆军 ODIN 的 96 式条目](https://odin.t2com.army.mil/WEG/Asset/b5fb02473e4ecb7afe98d40264f66a3f)列出 1997 年列装、125 毫米炮和自动装弹机。[96A 条目](https://odin.t2com.army.mil/WEG/Asset/a294bc93731957f4fbdc3453631fe072)将热像和楔形附加装甲列为改进，游戏中的基础 96 式没有继承这些升级。[美方 2010 年中国军力报告](https://dod.defense.gov/Portals/1/Documents/pubs/2010_CMPR_Final.pdf#page=13)提到 99 式。选用早期构型，不套用后来的 99A。两种车都用同一档 125 毫米弹药。95 式按[美陆军 ODIN 的自行高炮资料](https://odin.t2com.army.mil/WEG/Asset/PGZ-95_%28Type_95%29_Chinese_25mm_Self-Propelled_Anti-Aircraft_Vehicle)处理，四门 25 毫米炮独立配置弹种，没有套用 30 毫米弹。

## 游戏模型的边界

资料能核对列装、外形、口径和部分设备。全车各面的防护等效值、弹芯细节、射控误差、越野速度等不具备同条件公开测试，脚本中这些数值均为按既有游戏弹种和装备档位推算的模拟参数。四国都只取一套典型配置，不按国籍加减系数。没有将宣传数据直接当作实测结果，也没有设定某一方的胜率。

- 正、侧、后防护分别录入，动能弹和破甲弹走既有两套防护判定。游戏用分区简化车体、炮塔、轮履和舱内结构，无法还原真实车体上每一小块复合装甲。新车型的外观附加模块没有逐块独立结算。主炮的名义穿深与游戏弹丸碰撞结果有区别。
- 通古斯卡和 95 式只用高炮防空。风暴和复仇者使用车载防空导弹，遵循通用的待发弹与停车补充规则。共享指挥系统、电子压制和自动拦截没有单独模拟。
- 本年代另烘 10 份车辆模型，含独立车身和遥控武器站的 M1126。M1A2 SEP、M2A3、挑战者 2 增加了观瞄设备、附加件和侧裙。T-90A 与中方两型借用现有六对负重轮底盘，炮塔、观瞄、装甲和涂装有区别。复仇者重画车体和发射架，风暴与 95 式沿用近似履带底盘并重做上装。外形用于战场识别，车身比例、轮系、车内布局和喷涂有简化。

## 复核

`Add-ModernVehicles` 由 `tools/modern/build.ps1` 调用，读取旧版基准生成车辆和武器数据。已经生成的模型包随工程提供。如需重建，使用 PowerShell 7.5 以上，在仓库根目录执行下面两行。它会重建本年代及 2020 年代的改型车模，可以通过 `-Destination` 指向已有空目录做对照。

```powershell
. ./tools/modern/vehicles.ps1
Write-ModernVehiclePacks
```

原有九份模型已分别解包检查索引范围和部件引用，再烘一次的每份文件都与首份一致。新增的 M1126 使用相同步骤验看了网格和挂点，并运行 `vehtest cargo`。九人机步班用时 6.6 秒上车，行驶 150 米后从后门全部下车，用时 3.4 秒。原有九辆改型车的固定机位启动参数如下。在 PowerShell 里要把含逗号的参数分别用单引号包住。

```text
dev=RigDrive map=m000 q=2 nomen=1 act=m1sep/us8:stop,ch2/gb8:stop,t90a/ru8:stop,ztz99/cn8:stop,m2a3/us8:stop,ztz96/cn8:stop,strmr/gb8:stop,aveng/us8:stop,pgz95/cn8:stop cols=3 h=.61 at=4 gap=10 cam=0,20,22 look=0,1,-8
```
