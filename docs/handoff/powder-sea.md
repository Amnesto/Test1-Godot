# 三十年战争、七年战争与拿破仑战争的七支舰队

本轮增加七支舰队、27 种船、三张海图，给原有阿索斯海战补齐奥斯曼一方。全游戏按年代统计有 131 支舰队、748 种船、131 张海图（含五张通用图）。

| 年代 | 本轮阵营 | 船型与战术 | 甲板战士 |
|---|---|---|---|
| 三十年战争 | 波兰立陶宛 `pl` | 盖伦接敌，武装商船补射，快帆船追击 | 火枪、长枪 |
| | 清朝含后金 `tq` | 登莱旧部战船护航，沙船和桨帆小船渡海 | 火枪、弓 |
| | 晚明 `tm` | 广船、福船为主力，巡洋船、蜈蚣船和火船配合 | 火枪、长枪 |
| 七年战争 | 俄国 `sr` | 波罗的海战列舰、巡航舰、桨帆炮船、划桨炮艇 | 线列兵、掷弹兵 |
| | 西班牙 `ss` | 大小两型战列舰，巡航舰和双桅船护航 | 线列兵、掷弹兵 |
| 拿破仑战争 | 奥斯曼 `no` | 80、74、64 炮舰列阵，巡航舰、斜帆船支援 | 禁卫军、新军 |
| | 印度（马拉塔）`ni` | 双桅炮船、桨帆战艇、炮艇沿岸活动 | 线列兵、火枪手 |

三十年战争现有 9 支舰队、30 型、4 图。七年战争有 6 支、22 型、4 图。拿破仑战争有 9 支、55 型、9 图。七年战争的水手和军官用 `sm_jack`、`sm_off`，其余五家用本国炮手。可登船的战士全部取本国陆战兵种。七年战争的 `sr`、`ss` 与拿破仑战争的 `ru`、`ep` 分开，特拉法加预设仍是英国对法国和西班牙。

## 海图与史料

* `tyw_2` 奥利瓦（1627），波兰立陶宛对瑞典。[格但斯克国家海事博物馆](https://nmm.pl/2007/11/21/380-rocznica-bitwy-pod-oliwa/)记述瑞典旗舰被俘及太阳号沉没。预设排除瑞典的大型皇家战舰。沿用项目已有的大卫王号船体来表现波兰主力。
* `tyw_3` 料罗湾（1633），晚明对荷兰。[林逸帆《从明末荷兰侵扰交涉看中荷关系》](https://www.his.ntnu.edu.tw/publish03/downloadfile.php?issue_id=32&paper_id=196#page=17)记有十月早晨明军逼近荷船、登船与纵火。预设以荷兰武装商船和快艇代表公司船队，排除大型本土主力。火攻沿用游戏里已有的火船，未复原史料中的具体船型和船数。
* `syw_3` 哈瓦那港外（1762），西班牙对英国。[西班牙海军《海军史杂志》第 94 期](https://armada.defensa.gob.es/archivo/mardigitalrevistas/rhn/2006/200694.pdf#page=55)记载守军在港口自沉战舰并抽调人员守卫陆上阵地。这里假设西班牙舰队在封港前出击，已设 `drill=1`，界面标明假想推演。
* `nap_3` 阿索斯（1807），原有俄国一方保留，另一方补奥斯曼。按[俄文化门户关于阿索斯海战的记载](https://www.culture.ru/objects/2443/afonskoe-morskoe-srazhenie)，以战列舰对抗为主。自动配舰排除俄国双桅舰、划桨炮艇和奥斯曼斜帆快船。原图岸形、风浪和方向均未改动。

上述限制只影响自动选船，玩家可手选本国船表。科尔贝格海德的丹麦一方、什切青潟湖的瑞典一方不属于本轮，保留原设置。

清朝的依据是 [《清史稿》卷二三四](https://zh.wikisource.org/zh-hans/%E6%B8%85%E5%8F%B2%E7%A8%BF/%E5%8D%B7234)所记孔有德等人携船与火器归附，以及[朝鲜史料所记 1637 年清军组织船只、调朝鲜舟师攻皮岛](https://db.history.go.kr/common/compareViewer.do?levelId=jo_024_0010_0020_0200&type=diachronic)。这里表现汉军旧部与渡海船队，采用明式近海小船，未移入十九世纪清军轮船或火炮。七年战争俄国战列舰以游戏中 64 炮船体近似当时常见的 66 炮舰，参考[圣彼得堡北欧史研究文集](https://www.aroundspb.ru/uploads/history/sbornik_north_europe/sbornik_north_europe_2017.pdf#page=88)。马拉塔所依据的[马哈拉施特拉邦《康坎史》](https://gazetteers.maharashtra.gov.in/cultural.maharashtra.gov.in/english/gazetteer/Gazetteer%20of%20Bombay%20Presidency/history_of_the_konkan/section_9.pdf#page=11)记有维贾亚杜尔格的舰队与杜拉普家族至 1812 年的活动。用双桅帆船和浅吃水桨船近似当地两类船，未给马拉塔配远洋战列舰。

## 船模和旗帜

`tools/powder/sea.json` 列出每型船的母本、国名、名册、配漆、每组艘数和人员参数。船名混用历史舰名、地名与游戏拟名。船体、舱室、武器、航速、载员、吨位、造价都沿用已有模型的数值，舰队编制、舰名与具体舰型的对应、风浪和岸形是游戏取值。18 型使用顶点着色，9 型大型风帆舰沿用同型船网格，在运行时加载舷漆与船艉图。后者用 `sternBase` 指向共享的空白船尾，`livery` 选择相应的涂装，挂旗点在后桅。

旗面按游戏中的辨识需要简化。波兰立陶宛取[白鹰、骑士两种纹章](https://www.gov.pl/web/diplomacy/polands-day-of-the-flag)。明、清用朱红与金黄的汉字旗。俄国陆旗用双头鹰，海旗用[圣安德烈斜十字](https://www.prlib.ru/news/1980657)。西班牙取[十八世纪波旁海旗的白底](https://armada.defensa.gob.es/ArmadaPortal/page/Portal/ArmadaEspannola/conocenosespeciales/prefLang-es/02dia-de-las-fuerzas-armadas--07dia-de-las-fuerzas-armadas-2012--01conoce-a-la-armada--00historiade-la-armada--05origen-bandera-espanola-es)，加酒红斜十字和城堡。奥斯曼陆旗墨绿，海旗用[1793 年起的红底新月与八角星](https://makale.isam.org.tr/server/api/core/bitstreams/4447cb7a-e6e6-49fc-8e8c-be83392f3b73/content#page=4)。印度为藏红花色日纹，海旗分双尾。三面长方海旗整幅随布翻转，汉字和其余主图案按着色器的字区翻正。

## 复现

在项目根目录运行。制旗脚本使用 Windows、System.Drawing 和楷体。新增 27 个 `data/sea/ship/*.prc` 及 7 张 `data/sea/tex/*E.png` 可能被本机排除表隐藏。陆旗写入 `shaders/flags.prc`。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore -o shots/inspect/powdersea/check
$bench = 'shots/inspect/powdersea/check/Bench.dll'
dotnet $bench seapowder build
& .\tools\powder\sea-flags.ps1 -Bench $bench
dotnet $bench seapowder
dotnet $bench seamed
dotnet $bench seare
dotnet $bench searr
dotnet $bench seagp
dotnet $bench seadatatest
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench seahulltest
dotnet $bench searun side=tm:tyw,nd:tyw map=tyw_3 seed=31 serial min=120 limit=120
```

## 实测

* 种子 31，双方换边、三档配舰、后桅旗位与船艉涂装检查通过。20 分钟交战内，奥利瓦、料罗湾、哈瓦那港外、阿索斯双方合计命中船身 42、31、257、73 次。自由海战清对明、俄对普鲁士、印度对英国轻舰分别命中 27、37、29 次。手选全部 27 型船打七方混战，30 艘参战，900 秒结算。
* 另跑料罗湾 120 分钟，时间到时明军剩 12 艘、荷军 11 艘，按剩余战力判荷兰胜。只测一个种子，未用史实胜负强制决定推演结果。
* 古希腊与战国、楚汉、三国、中世纪四项旧回归通过。`seadatatest` 117,658 项、`seatest` 37,520 项、`seauitexttest` 160,230 项、`seahulltest` 385,429 项通过。船体保留旧抽样及伯克级强制检查，再全查本轮 27 型。新船单独跑四档重叠面 108 项，均通过。新包合计 5,327,421 字节，精细档原始三角 1,166,288。
* 原 102 面陆旗及翻字参数逐项核对未变，新增后 109 面。核对了七国陆旗与海旗的贴图。Windows 导出版三个年代的选国、换图、配舰预览与开战均通过界面测试。另在开发版单独回放特拉法加，确认英、英、法、西四支舰队仍可独立选船。
