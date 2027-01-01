# 滑铁卢

拿破仑战争第 14 个战例，1815 年，地图编号 `m137`。战例选择法国对英国和普鲁士，按[联军规则](teams.md)补齐队伍。战例登记只列真实参战国键，保留手动配兵、换边和改攻守。法军默认从南面进攻，英军和普军分别部署在北侧。十字路口使用普通攻守规则。没有定时援军、指定兵卡、固定站位或脚本判胜。照当年番号、站位和钟点打的那一场在主菜单的[历史战役](history.md)里，两处共用这张地图。

## 地形

[地图生成脚本](../../tools/waterloo/map.mjs)读取原项目的 `world.json`、`height.b64.json`。高程网格为 515 × 515，战场中央 1.2 公里内每格 3 米。原项目 `wat.js` 只用于核对地名、农庄范围与十字路口坐标。布鲁塞尔大路和横过山脊的奥安路取原折线，拉海圣农庄中心在 (−22, −6)，北侧十字路口在 (17, −250)。院墙、农舍、树篱、庄稼、果园和林地按普通地图的地物规则重建，农庄地基有局部整平。为在可玩范围内保留两翼的接战位置，乌古蒙和帕普洛特向地图内侧压缩，建筑布局采用游戏设定。

## 重新生成

成品随仓库提供。需要改图时，在仓库根目录准备 Node.js 24、.NET 10、原项目和本机地图导出器。先烘地形，再登记战例。旧图编号保持原顺序。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
$work = 'shots/inspect/waterloo/map-work'
node tools/waterloo/map.mjs ../Test1-main/game/js ../tools/web-helpers/js/_land.js $work
if ($LASTEXITCODE) { throw '滑铁卢地形生成失败' }
dotnet $bench land $work data 9 137
if ($LASTEXITCODE) { throw '滑铁卢地图打包失败' }
dotnet $bench newnat data "$work/waterloo.json" data
if ($LASTEXITCODE) { throw '滑铁卢战例登记失败' }
dotnet $bench datatest
```

`newnat` 将 `data/db/game.json` 的 `FAME.nap` 与 `data/land/common.json`、`data/land/maps.json` 同步登记。新生成的地图包是 `data/land/m137.land`、`data/land/m137.view`。若需本机地形比对，把临时的 `probe/m137.json` 放在本机的 `data/local/probe` 目录，执行 `dotnet $bench landtest data`。对照数据不随发行版分发。

本轮两次烘焙后，地图、对照文件、登记文件的哈希分别相同。全库 138 张地图共 82,800 个点的地面高度、站立高度、地形码、水位与涉水判断全部符合。新图的 400 条视线有 2 条与网页地形生成器不同，沿用本项目普通旧式地图的视线容差。[离线导出器](../../tools/land/bake.mjs)也用于“城邦与战国”，六张旧图的原始地形文件重烘后逐字节相同。
