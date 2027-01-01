# 法国与伊拉克的陆战车辆、飞机和炮组

[制模工具](../../tools/modern/extra)从现有部件和新几何生成 34 个独立 `.prc` 包。法国车辆尺寸见[外形参数](../../tools/modern/extra/vehicle-spec.json)，长度按车身计算，炮管另建。机长和主翼翼展用于固定翼，直升机记录机身长与主旋翼直径。车型的武器、装甲、成员和弹药仍由陆战兵表管理。

## 外形取舍

| 兵表 | 车体包 | 画面识别点 |
|---|---|---|
| vf 法国 | amx13、amxvci、aml90、amx30 | AMX-13 的后置摆动炮塔和两只装弹鼓、VCI 的后门和机枪座、AML 的四轮底盘、AMX-30 的铸造炮塔和大探照灯 |
| zf 法国 | vab、amx10p、amx10rc、amx30b2、amxdca | VAB 的双风挡和侧窗、10P 的步兵舱、10RC 的三轴底盘、B2 的观瞄箱和同轴炮、DCA 的双管和雷达天线 |
| uf 法国 | leclerc，另沿用 vab、amx10p、amx10rc | 六对负重轮、炮塔侧面模块、后部弹舱、热护套和独立观瞄镜 |
| zi、uq 伊拉克 | t55iq、t62iq、t69iq、t72m1、b60iq、bmp1iq、bmp2iq、z4iq | 依旧有车型保留轮系和断带，改用沙色车身、土色斑块、后甲板捆扎包，去掉 69-II 母本的星徽。两期从这组车型中选用 |

法国履带车复用 FV432 的五对轮系或挑战者 2 的六对轮系，轮式车复用萨拉丁的单轮网格。车体、炮塔、轮距、车轴和武器另行装配。AMX-13 表现摆动炮塔的外形，游戏炮架仍由炮塔水平旋转、炮管独立俯仰。伊军出口型 T-72M1 用现有 T-72 的铸造炮塔近似。颜色选取典型战地涂装，未逐辆对应车号。

车体核对可查 [AMX-13](https://old.weaponsystems.net/weaponsystem/CC02%20-%20AMX-13.html)、[VCI](https://www.chars-francais.net/index.php/engins-blindes/engins-divers?catid=33&id=1983%3A1967-amx-13-vci&view=article)、[AML 90](https://www.arquus-defense.com/fr/panhard-aml-90)、[AMX-13 DCA](https://weaponsystems.net/system/61-EE03%20-%20AMX-13%20DCA)和 [AMX-10P 外形图](https://20thcenturyplatoons.com/manuals/AMX10PEurosatory/AMX10.pdf)。法国装甲兵协会提供 [AMX-30 B2](https://www.unabcc.org/app/download/8279529/AMX%2B30%2BB2%2BFiche%2BTechnique.pdf)、[10RC](https://www.unabcc.org/app/download/8279511/AMX%2B10RC%2BFiche%2BTechnique.pdf)及[勒克莱尔](https://www.unabcc.org/app/download/31421485/LECLERC.pdf)资料。

## 飞机和机徽

- `mir3`、`mir2k`、`mir2kd` 为无水平尾翼的三角翼，2000D 改为串列双座。幻影 III 的不同挂载共用一副机体。`mirf1`、`mirf1iq` 改用上单翼和水平尾翼。`jag` 有双喷口、矩形进气口和机鼻测距窗。完整机体和受损机体按同一组截面生成，左右翼与机尾可单独脱落。[幻影 IIIE](https://aatlse.org/fr/appareils/mirage-iiie/)、[幻影 F1](https://www.dassault-aviation.com/fr/defense/soutien-militaire/avions-soutenus/mirage-f1/)、[幻影 2000](https://www.dassault-aviation.com/fr/defense/soutien-militaire/avions-soutenus/mirage-2000/)、[2000D](https://www.defense.gouv.fr/sites/default/files/ministere-armees/Fiche%20LPM%20-%20Mirage%202000D.pdf)、[美洲虎](https://www.escadrilles.org/avions/aeronefs-3/jaguar/)
- `alou3` 和 `puma` 用独立机身、舱窗、主尾桨和轮架。`gazhot` 沿用现有 SA 342，把原来的中国标志换成法国机徽，补充观瞄部件。轮架以固定状态表现。[云雀 III 适航资料](https://www.aviation.govt.nz/assets/aircraft/type-acceptance-reports/Aerospatiale_SE_3160.pdf#page=5)、[法国陆航博物馆的美洲豹](https://www.museehelico-alat.com/index.php/visite-virtuelle/puma-sa-330-ba)、[法国陆军的小羚羊](https://www.terre.defense.gouv.fr/alat/nos-helicopteres/gazelle)
- `mi8iq`、`mi24iq`、`m21iq`、`su25iq` 重绘现有苏制机体，保留舱门、起落架或断翼。伊军飞机用[绿色三角内的红色 ج 和白点](https://commons.wikimedia.org/wiki/File%3ARoundel_of_Iraq.svg)，由 [rig.gdshaderinc](../../shaders/rig.gdshaderinc) 的 102 号近似绘出。2003 年的航空兵卡表现库存装备，不能据此断言曾实际出击。
- 新翼面本体的 `rack` 同时用于生成左右炸弹挂架和[战斗时的显示位置](../../src/View/Rig/Air.cs)。其他飞机仍从原有共用表读取。开火、弹药消耗和损毁继续由原模拟处理。

## 班组武器

`gun_vf_aa52` 重做机匣、提把和弹箱，沿用原机枪架。`gun_vf_105` 加炮盾和前支撑臂，表现[1950 型三脚榴弹炮](https://artillerie.musee-armee.fr/comprendre-artillerie/artillerie-campagne/obusier-105-mm-modele-1950-tf-105-tf-50-1)。`gun_zf_trf` 增加辅助动力组、控制台、装填机构和炮口制退器。模型沿用母本的耳轴和炮口距离以兼容炮组动作。[炮架上限](../../sim/Squad/Squad.GunElevation.cs)分别按 [105 毫米炮的 70°](https://www.irsem.fr/storage/file_manager_files/2025/03/ouvrage-tauzin-tome-9-armenent-gros-calibre.pdf#page=177)和 [TRF1 的 66°](https://weaponsystems.net/system/727-155mm%20TR-F1)处理。

## 复核

PowerShell 7 下在仓库根目录运行。模型包已随项目提供，默认只读检查。修改兵表后先写入 `data/db/game.json`，再用 `-Write` 重制。可加 `-Group fr`、`iq`、`air` 或 `guns` 单独处理，也可用 `-Out` 指定已有的空目录。

```powershell
& ./tools/modern/extra/vehicles.ps1
dotnet build bench/Bench.csproj -c Release --no-restore
dotnet bench/bin/Release/net10.0/Bench.dll howitzertest
```

[网格检查](../../tools/modern/extra/ExtraCheck.cs)覆盖包名、部件、顶点、法线、包围盒和旧国别标志，核对新车的轮数、炮塔轴、俯仰架与两档炮口，以及飞机的部件表、主尾桨半径、断翼、挂架数量和位置。首轮隔离重制 34 个包，逐个 SHA-256 与成品相同。五档运行时显示中的后三档仍由原版视图自动简化。
