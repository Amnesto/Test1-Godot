# 天空、地面与水面复查

编号采用 [view_defects.md](view_defects.md) 中 `- **(` 的出现次序，从 1 起。共 28 项。从 04e7b6a 的画面开始复查，模拟、地图文件、兵种参数和网页代码都未改。

## 图像与复测方法

- 全部 18 个年代用 `cmp.ps1` 对照 `data/local/ref`。下表图名省去 .jpg，`cmp/` 指 `shots/cmp/`，其余相对本机 `shots/handoff/landreview/`。这些截图、机位文件、测量表和日志不入库。
- 独立补测共 38 次运行、99 幅原图，画质 2，均退出 0，日志未见 ERROR 或 WARNING。自选机位为 1280×720，`check/raw` 和 `confluence/raw` 沿用网页机位与 1576×808 分辨率。`extra/` 为最后四场，复查了沟槽、盐田和动态涉水。未覆盖所有画质、天气和战斗时刻。
- 编译后可在本机项目根目录先执行 `. D:\Claude\tools\env.ps1`，再用 `& .\shots\handoff\landreview\recheck.ps1 -Only m099,m089,tyw` 重拍冰湖、冰河和盐田。台州动态补测用 `map=m041`、`side=mi:dis,jn:dis`、`sky=Clear`、`t=29.65`、`gap=42` 和本目录 `crossing.json`，不带 pause。实际抓取时刻随帧率略有差异。
- `sky`、`review` 从左至右是网页、交接旧图、本次复拍。`falls` 中列是本次第一版。`final-patches.csv` 的旧图取自原画面工作区，同机位按步长 2 取像素，用 0.299 R + 0.587 G + 0.114 B 算亮度，只作同一区域的相对比较。

## 逐项记录

| 编号 | 原因与处理 | 复查依据和余项 |
|---|---|---|
| 8 | 原积水只看噪声和平坦程度，田垄顶也积水。降雨时改用与地形一致的垄沟相位，优先润湿低处、车辙和沟底，降低正视反光。 | 阿金库尔雨天 `alt/raw/rain_rows`、`alt/raw/rain_lane`。路面不再有大片雪白色高光。 |
| 9 | 水面单独做微波和斜视反光。网页的 cr 是旱作物清单，在海边低地调色板 hol 的水田范围内单独标记盐池，略提亮池底并排除稻苗。 | `banks`、`extra/tyw_mid`、`extra/salt.csv`。以 (640,247) 为中心取 11×11 像素，网页、旧版、新版平均亮度分别为 130.19、166.89、118.39。白镜面已消除，现版比网页稍暗。 |
| 10 | 原 ICE 图层仅保留最后一个冰湖。地面和植被加载时共用 `IceMask.Fill`，用地貌码 12 补齐结冰区并保留原岸线。冰层改蓝灰色，压低覆雪，近处加细裂纹。 | 埃劳有效冰格 603 增至 4456。西湖、东湖和全图见 `raw/ey_lake`、`raw/ey_east`、`raw/ey_high`。三湖可辨，湖心无草。 |
| 21 | 原地表在最外侧 26 米内切换。现从距中心 458 至 699 米按噪声过渡到同色田块，向外的边界道路按末段走势延长约 740 米。 | `raw/ey_high`、`raw/talas_high`、`cmp/rr_wide`。减轻四边直线，远景道路有终点。 |
| 23 | 山脊噪声在大数取小数前丢失精度。按网页 `gfx.js` 用双精度计算四层噪声，最后才转为网格坐标。 | `review` 的 `hm_mid` 右侧山脊恢复。 |
| 24 | 怛罗斯采用草原地色，单独给远景选用已有的高山雪顶。 | `raw/talas_south`、`raw/talas_north`、`raw/talas_high`。部分方向可见雪峰。 |
| 25 | 底图不再预先画两条车辙，近景车辙在 58 至 132 米间逐渐消失。 | `cmp/lm_mid`、`check/raw/tyw_near`、`check/raw/tyw_mid`。 |
| 26 | 田垄的几何和明暗共用弯曲相位，强度随地块变化，靠近田头逐步收低。 | `check/raw/hm_mid`、`check/raw/syw_mid`、`alt/raw/rain_rows`。田内仍保留耕作方向。 |
| 33 | 沼泽地图的宽深沟渠仅在中心三米加深湿泥色，单独编码，保留两侧和普通壕沟的翻土层次。 | `banks` 左列初版、右列复拍。新奥尔良 `extra/canal`、`extra/canal_over` 有湿泥，帕斯尚尔 `extra/pas_trench` 保持原色。未新增水体或改变通行。 |
| 50 | 画质 2 及以上减小太阳阴影模糊与法线偏移，沿用现有阴影图大小。 | `sky`、`check/raw/ia_house`。墙面梯影恢复轮廓，横档仍较网页柔和。 |
| 51 | 同第 23 项。核对正弦、余弦方向与网页相符，修正噪声后远山回到对应方位。 | `sky` 左侧的 `gp_deploy` 山体重新出现，另看 `cmp/re_house`、`cmp/rr_mid`。 |
| 52 | 远景河道在低分辨率底图上过窄，水色被岸石盖住。现在烘入较宽蓝灰带，并用独立遮罩恢复水色。 | 马拉松 `confluence/raw/gp_mid`、`confluence/raw/gp_near`、`raw/mar_bank`，左上坡可见连续河道。 |
| 53 | 浅水正俯视时反射很弱。最小水色覆盖随距离增强，岸边仍渐隐，近处保留河床。 | `raw/mar_high`、`raw/mar_stream`、`alt/raw/pas_river`、`alt/raw/ful_river`。浅溪和土路可区分。 |
| 54 | 沿地表网格在泥面上方约 9 厘米绘制田水，按湿田边界裁切。稻作地图保留稀疏秧苗。近景对可见且移动的涉水人马分批触发涟漪。 | 台州花街 `raw/rice_over` 可见田水和秧苗。开战约 30 秒的 `extra/samurai` 可见步兵水线和倒影。`extra/riders2` 的马蹄受秧苗遮挡，`extra/riders3` 被骑兵挡住，未确认每次落蹄的水纹。 |
| 57 | 植被部分随降雪增加草叶覆雪，同时压低、疏减草丛与麦茬。 | 帕维亚雪天同机位对比 `raw/snow` 与复拍 `snow2/snow`，再看 `snow2/snow_high`。近处冬草已变灰白。 |
| 63 | 植被部分提亮草根，阴影加入地平线方向的环境光，缓解阴影下枯草发黑发蓝。 | `alt/raw/pla`、`alt/raw/tel`、`alt/raw/sac_high`。萨克塞瓦曼贴墙机位受遮挡，未用作近景证明。 |
| 71 | 屏幕倒影改用稳定射线，交点细分五次，按深度误差、长度与画面边缘淡出。远岸柔化反射和波纹，削弱浅滩白沫。 | `alt/raw/ful_river`、`alt/raw/ful_bridge`、`alt/raw/pas_cross`、`alt/raw/blq_bridge`。桥洞和岸树倒影成片。屏幕外物体仍无法映出，未逐帧测闪烁。 |
| 73 | 铺装覆盖阈值按网页从 0.20–0.48 恢复至 0.35–0.65，露出磨损处的泥土。 | `check/raw/c8_deploy`、`check/raw/c6_wide`、`cmp/w2_wide`。 |
| 74 | 同第 10 项。统一冰面与禁长草的范围。 | 珍宝岛有效冰格从 2565 增至 13478。`raw/dam_ice`、`raw/dam_bank`、`raw/dam_over` 可见四段冰面围住岛。 |
| 75 | 近处坡度超过约 35 度时，从两个立面补采土层纹理并压低旧法线，13 至 38 米淡出。 | `alt/raw/ala_bank`、`alt/raw/pas_trench`、`alt/raw/ful_bridge`。拉伸减轻，陡岸几何折面仍在。 |
| 76 | 常规积水受降雨限制，水田与湿地单独处理。水洼保留细波和泥色，粗糙度从正视的 0.49 过渡到斜视的 0.29。 | `alt/raw/ala_road`、`alt/raw/ala_lane`、`cmp/w2_mid` 对照 `alt/raw/rain_lane_high`。干燥沙地未见白色水洼。 |
| 78 | 提升近处裸土、碎石、踩踏区和铺装的细节明暗及法线强度，34 米外停止增强。 | `review`、`check/raw/ww_near`、`check/raw/c6_near`。下表列同区域亮度离散程度。柏林地面仍偏暗，差距尚存。 |
| 79 | 顶点位移、凹陷法线和辙痕着色共用随位置变化的间距、宽度与深浅，沿路自然中断。 | `confluence/raw/in_mid`、`alt/raw/ala_lane`、`alt/raw/rain_lane`。 |
| 80 | 同第 50 项。相机升高时收紧级联阴影的最远范围，保留原画质所需最低距离。 | `review`、`check/raw/c6_wide` 废墟投影可辨部分窗洞，`cmp/w2_wide` 楼房边缘也更清楚。 |
| 89 | 路边和岸边地色混入干土色，配合植被部分缩窄无草带。 | `alt/raw/ful_bridge`、`alt/raw/ful_lane`、`alt/raw/blq_bridge`。 |
| 90 | 沙漠近景改用当地沙砾材质和法线，压低颜色饱和度，避免混入草地的紫绿斑点。 | 阿拉曼 `raw/sand`、`raw/sand_high`、`alt/raw/ala_bank`。 |
| 91 | 同第 23 项。恢复远山轮廓和方向，未对镜头做单独补偿。 | `cmp/in_deploy` 左侧山脉和 `sky` 的 `c8_mid`。 |
| 94 | 翻开的弹坑按挖掘遮罩减去积雪和冰面裂纹，保留挖出的土。 | 珍宝岛 (−100,−110) 附近 `alt/raw/dam_crater` 和 `alt/raw/dam_crater2`，坑壁未见原有白色圆斑。 |

## 第 78 项的局部亮度标准差

| 图名 | 左上角与宽高 | 网页 | 交接旧图 | 本次 |
|---|---|---:|---:|---:|
| ww_gear | (0,530) 530×198 | 20.37 | 16.15 | 20.55 |
| ww_near | (150,585) 330×140 | 16.50 | 12.62 | 14.74 |
| c6_near | (1100,585) 250×135 | 24.89 | 16.65 | 18.14 |

另在 `bx_mid` 发现支流交汇处的水面悬在沟上。仅在浅河表面明显离开河床时收窄覆盖，深河和湖海沿用原逻辑。见 `falls` 和 `confluence/raw/bx_mid`。河床原有高坎仍保留。
