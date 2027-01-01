# 中世纪六国兵模与界面

模型生成器读 `tools/em/spec.json`、`tools/hm/spec.json` 和 `tools/lm/spec.json`。全军有 34 种可购部队和 6 名骑将。每种兵在 `data/units`、`data/fine` 中有六档网格。游戏仍然按兵种固定装备，配色和饰纹供战场辨认。兵种原型、装备组和战例见[陆战记录](medieval.md)，船队和旗帜见[水战记录](medieval-sea.md)。

| 军队 | 战场辨识 |
|---|---|
| 拜占庭 | 紫红袍、金色十字风筝盾。矛盾步兵沿用持矛骨架，短袖锁甲补了底色和法线。瓦兰吉近卫用锁甲与长斧，甲骑改用有马铠的持槊模型。 |
| 突厥 | 蓝袍、浅色菱纹圆盾。毡帽步射手与铁盔弓骑分开，骑将有毛皮盔缘。 |
| 金 | 赭色步阵、深色长盾，女真骑射手有金属盔，铁浮屠使用深色札甲和马面防护。 |
| 镰仓日本 | 改用层叠护颈、外翻吹返和大袖，移除后世日本兵模上的背旗、母衣与漆面面具，保留薙刀和步射和弓。 |
| 帖木儿帝国 | 青绿骑队，花形圆盾，亲卫和重骑有浅色绕盔缠带。 |
| 威尼斯 | 红金战袍与翼狮纹。将领马衣用金色竖带和菱纹，骑兵用红白盔饰。 |

## 取材及取舍

拜占庭甲骑的轮廓参考[中期拜占庭军备研究](https://digitalcollections.trentu.ca/_flysystem/fedora/2022-04/How_to_Forge_an_Empire_Arms_Production_in_the_Middle_Byzantine_Period.pdf#page=90)。镰仓盔甲的盔缘、护颈、袖板和系绳参考[大都会艺术博物馆的日本甲胄展](https://www.metmuseum.org/exhibitions/listings/2009/art-of-the-samurai/photo-gallery)。威尼斯战袍图案取材于[科雷尔博物馆对圣马可翼狮的说明](https://correr.visitmuve.it/wp-content/uploads/2013/09/VENEZIA-E-IL-MARE.pdf#page=29)。同一时代跨越多代人，图案、盔缨、袍色和具体搭配均有美术取舍。

骑射武士用日本骑手和鞍具，另从步弓手提取约 2.15 米的非对称和弓。握把在第 19 号骨，箭尾由步射第 22 号骨改绑骑射第 45 号骨，弦随拉弓手运动。共用原有的骑射、乘马和步战动画。札甲、弓弦和袖板没有单独的碰撞体，运动时可能局部穿插。远处依次简化衣纹、系带和饰件。

## 复测

在仓库根目录运行，`$GODOT` 指向本机 Godot 4.8 .NET 控制台程序。

```powershell
foreach ($era in 'em','hm','lm') { & ./tools/gp/models.ps1 -GodotPath $GODOT -Only $era }
dotnet build bench/Bench.csproj -c Release --no-restore
dotnet bench/bin/Release/net10.0/Bench.dll medievalarttest
```

`medievalarttest` 核对四十个模型的全部网格、索引、动作组、骨数、弓臂和箭尾。Godot 测试在游戏参数 `--` 后传入以下内容，`scene` 分别换成 `em`、`hm`、`lm`，`out` 使用已有可写目录。

```text
dev=UiTest scene=hm real noback out=shots
dev=SeaUiTest scene=hm real noback out=shots
dev=TroopScene play=row map=新奥尔良 at=-100,0 gap=200 ks=hk_ha,hk_ha,hk_ha clip=aim spacing=1.62 yaw=-.3 seq=.5@3.2,2.55,4.65@0,1.75,0 out=shots/archers
```

三个年代的图形界面均已实跑，逐国检查可选兵种，六国逐张购买，按战例换双方，再从选兵进入部署和战斗。水战检查四支新增舰队、两支仅陆战的军队和海图自动配舰。用兵模场景核对了每种新兵的正背面、骑射手持弓位置和将领外观。另在船模场景检查了两代伯克 I 型远景及四国水军代表船只。
