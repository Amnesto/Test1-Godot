# 2000 年代海战

在“遭遇战”或“大乱斗”里切到海战，选“21 世纪初 · 2000 年代”。第一个场景是西太平洋。舰艇可手动混搭，按预设配舰会检查场景年份。跨年代混战仍支持 2 至 8 方。另有[2020 年代海战](naval-m2.md)。

## 舰队和海图

美英各 8 型，俄中各 9 型。加入本年代时累计 612 型舰船，含原有剧情舰型。四支舰队的舰历、模型取舍和参考资料见[美英舰队](naval-m0-west.md)和[俄中舰队](naval-m0-east.md)。

| 海图 | 年份 | 预设双方 |
|---|---|---|
| 西太平洋 | 2010 | 美国、中国 |
| 挪威北岸 | 2001 | 英国、俄罗斯 |
| 加勒比海 | 2003 | 美国、英国 |
| 东海浅滩 | 2005 | 中国、俄罗斯 |
| 白令海外缘 | 2007 | 美国、俄罗斯 |
| 南海环礁 | 2009 | 英国、中国 |

六场均为假想推演。开场距离以 48 公里为基准，随海图、队形和开战距离设置缩放。战场半径下限 56 公里，编队和岛屿会改变实际间距。按舰型和联队的使用年份筛选，未细分每艘船的服役月和调动记录。选择其他海军也能套用同一份年份表。

## 模型和交战

- 水面舰、潜艇、舰载机共用已有的海战侦察、制导、干扰、分舱和进水模拟。火力、防空和舰载机数量按舰型配置，不按胜负比调整伤害。未公开或无法核实的性能按同类游戏参数估算。射程、装填、发现距离和命中概率只能用于本游戏。
- 尼米兹级采用 2010 年初的机型组合。F/A-18E 巡逻制空，F/A-18C 投弹，双座 F/A-18F 发射反舰导弹。F-14 只随冷战版本的尼米兹级出场。英方轻型航母有两个时期的联队。库兹涅佐夫号的滑跃甲板在滑跑和离舰时按局部曲线计算高度、机身姿态和上升速度。苏-33 有独立的折翼模型。英方部分飞机和直升机、部分导弹共用近似外形，武器和飞行参数分别读取。022 型导弹艇的双体外观共用一个浮力和碰撞包络。
- 机型与装备资料参考[美国海军航空系统司令部](https://www.navair.navy.mil/node/6086)、[英国海军 45 型](https://www.royalnavy.mod.uk/equipment/ships/daring-class)、[灰背隼直升机](https://www.royalnavy.mod.uk/equipment/aircraft/merlin)和[苏-33 机型资料](https://www.militaryfactory.com/aircraft/detail.php?aircraft_id=196)。表中标有“估”的数值均为游戏设定。

## 再生成与测试

在仓库根目录使用 Node 24 和 .NET 10。原来的海战导出器只覆盖网页版已有的年代。重做老数据后再执行下列命令，分别给舰船与飞机使用空的临时目录，避免混入无关模型。

```powershell
dotnet build bench/Bench.csproj -c Release
node tools/sea/m0/build.mjs shots/inspect/naval00/raw
node tools/sea/bake/air.mjs shots/inspect/naval00/air su33
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench SeaHullBake shots/inspect/naval00/raw q=9 par=6
dotnet $bench SeaHullBake shots/inspect/naval00/air air su33 q=9
dotnet $bench seam0test
dotnet $bench seaairtest carrier wing surface sam ciws heli cmd
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seahulltest
dotnet $bench seauitexttest
```

`seam0test` 检查六张海图的开场、年份筛选、34 型同场、反舰与防空导弹、水下交战、限时结算和八方跨年代混战。`seaairtest wing` 从空甲板开始，检查末机升空、汇合、编队航渡、投弹和拉起。使用 Godot 参数 `dev=SeaUiTest scene=m0 noback out=截图目录` 可复测菜单、四国、海图缩略图、大乱斗和进入战场。
