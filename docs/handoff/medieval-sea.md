# 中世纪的四支水军与六面陆旗

本轮增加拜占庭、金、镰仓日本和威尼斯四支水军，共 14 种船。突厥 `et` 和帖木儿帝国 `lt` 只参加陆战。海战沿用已有无海军国家的做法，国家列表里置灰，点击说明只收录陆军，不会自动配舰，也没有占位船或海旗。

| 年代 | 加入后舰队、船型、海图 | 新船和登船兵 |
|---|---|---|
| 中世纪早期 `em` | 7 支、25 型、5 图 | 拜占庭 `eb` 的德罗蒙、轻桨舰、运马船、巡舟。枪兵、斧兵、弓手 |
| 十字军与蒙古 `hm` | 6 支、22 型、4 图 | 金 `hj` 的护军船、运兵舫、前哨快舟。刀、枪、弩。镰仓日本 `hk` 的突击舟、弓手船、博多湾小舟。薙刀、枪、弓 |
| 百年战争 `lm` | 5 支、20 型、5 图 | 威尼斯 `lv` 的战斗桨帆船、轻桨船、快桨船、武装大帆船。长柄兵、披甲兵、弩手 |

全游戏现有 721 种船、124 支分年代统计的舰队、128 张海图（含五张通用图）。新船由项目中已有木船改漆，保留母本船体、舱室、武器、航速、排水量、载员与造价。桨手沿用 `rw_med` 和 `rw_chn`，登船兵取自本国陆军。`tools/medieval/sea.json` 列出了母本、船漆、名册、每组艘数和船员参数。具体编制、船名与各船性能是游戏取值，不能据此推算历史舰队规模。

## 海图和史料

* `em_1` 桅杆之战（655），阿拉伯对拜占庭。原图西侧空位补为拜占庭。[《Medieval Maritime Warfare》](https://api.pageplace.de/preview/DT0400.9781473856431_A24495573/preview-9781473856431_A24495573.pdf#page=31)记述君士坦斯二世在吕基亚海岸遇敌，双方近战。预设双方都用轻桨舰和快船，排除带火罐的两种大型舰和拜占庭运马船。自由配舰里的德罗蒙用投掷火罐表现纵火，未模拟喷管。两种火攻技术可参考 [Hoffmeyer 对拜占庭武备的研究](https://gladius.revistas.csic.es/index.php/gladius/article/download/171/172#page=19)。
* `hm_0` 采石矶（1161），宋对金。原图北岸补为金军。[《三朝北盟会编》卷二三八](https://zh.wikisource.org/zh-hans/%E4%B8%89%E6%9C%9D%E5%8C%97%E7%9B%9F%E6%9C%83%E7%B7%A8/%E5%8D%B7238)收录数种叙述，出江船数有异，说明只写杨林渡出船与宋军海鳅船迎战。以游戏中的宽舫代指金军渡船，宋军预设不带大海船和火船。
* 镰仓日本供自由配舰。参照[《蒙古袭来绘词》第二卷所画的登船战](https://www.mlit.go.jp/tagengo-db/R5-00740.html)，采用 13 至 16 米的小桨船，按突击、掩护、沿岸穿插分工。未套用战国时代的安宅船、火绳枪或大筒。原来的 663 年白江口不改用镰仓幕府。
* 新增 `lm_4` 加里波利（1416），威尼斯对奥斯曼。据 [Gullino《威尼斯史》海上边疆篇](https://www.treccani.it/enciclopedia/le-frontiere-navali_%28Storia-di-Venezia%29/)，洛雷丹率舰进入海峡，在港外交战并俘获多艘桨船。船型分类另参照[威尼斯军械库与造船厂史](https://www.treccani.it/enciclopedia/l-arsenale-di-venezia-e-i-cantieri-navali-della-marina_%28Il-Contributo-italiano-alla-storia-del-Pensiero%3A-Tecnica%29/)。海图以两岸夹住水道，西南是威尼斯，东北是奥斯曼。威尼斯预设只带桨船，奥斯曼使用本年代已有的桨船队。地形、风浪、时刻和武备均为游戏近似。1453 年君士坦丁堡图保持原样。

以上三张历史海图限制自动配舰，玩家手选仍可使用本国全船表。沿用遭遇战胜负条件，没有增加抢滩或护航判定。

## 旗帜

旗面是便于识别的游戏设计。拜占庭紫底十字台阶参考[君士坦斯二世金币](https://www.metmuseum.org/art/collection/search/462768)。突厥蓝底狼首取意于[《太平御览》所引旗纛金狼头](https://ctext.org/text.pl?if=gb&node=407477)。金用金赭底、深色“金”字。镰仓日本用靛蓝底三鳞纹，参照[京都大学所藏北条时宗船旗](https://kunishitei.bunka.go.jp/heritage/detail/201/10153)。帖木儿帝国用青底三环，参考[帖木儿印记](https://www.iias.asia/the-newsletter/article/commemorating-tamerlane-ideological-iconographical-approaches-timurid-museum)。威尼斯用红底六尾海旗和[正面展翼的圣马可狮](https://live.comune.venezia.it/it/2025/04/il-leone-di-san-marco)。

## 生成与回归

在工程根目录运行。图形脚本使用 Windows、System.Drawing 和楷体。船包在 `data/sea/ship`，海旗在 `data/sea/tex`，这两处的新文件会被本机 Git 排除表隐藏。陆旗写入 `shaders/flags.prc`，本机未发现优先级更高的 `data/tex/flags.prc`。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore -o shots/inspect/medsea/bin
$bench = 'shots/inspect/medsea/bin/Bench.dll'
dotnet $bench seamed build
& .\tools\medieval\sea-flags.ps1 -Bench $bench
dotnet $bench seamed
dotnet $bench seare
dotnet $bench searr
dotnet $bench seagp
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench seahulltest
```

`seamed` 检查陆海旗、每型船的挂旗点、无海军提示、换边、三档配舰和禁带船。种子 31，20 分钟时限，四场均接战并结算。下表计双方合计的船身命中和开始接舷次数，单种子不代表胜率。

| 海战 | 船身命中 | 开始接舷 |
|---|---:|---:|
| 桅杆之战 | 1,020 | 175 |
| 采石矶 | 1,318 | 186 |
| 加里波利 | 704 | 220 |
| 镰仓日本对元朝，自由海战 | 1,207 | 102 |

另用 14 型全部新船混战，四方 20 艘，900 秒结算。古希腊与战国、楚汉、三国专项回归通过。`seadatatest` 112,760 项、`seatest` 35,777 项、`seauitexttest` 155,483 项通过。船体专项另跑 `seahulltest` 369,946 项，以及新船四档重叠面 56 项，均通过。新船包合计 1,305,860 字节，精细档原始三角 151,048。

陆旗由 96 面增到 102 面，逐项比较原图及背面翻转参数均无变化。检查六面陆旗、四面海旗的贴图和背面翻转范围，主图案都在范围内。本专项未启动图形界面。
