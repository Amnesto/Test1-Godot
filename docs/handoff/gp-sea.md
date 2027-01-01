# 城邦与战国海战

保留原 `gk` 及其四种舰船的存档键，显示名改为雅典。六个新阵营增加 24 种船，连同原有马其顿、波斯、秦国，`gp` 共十方、40 种。战国楚、齐用 `gc`、`gq`，春秋 `cu`、`qi` 不变。

| 代号 | 舰队 | 船型数 | 玩法与取材 |
|---|---|---:|---|
| gk | 雅典 | 4 | 快速撞击，保留载兵舰与自由配舰用的火船 |
| gs | 斯巴达 | 4 | 伯罗奔尼撒盟军，偏接舷，有重载舰和侦察船 |
| gt | 底比斯 | 3 | 以三列桨舰护送载兵舰，桨手配合弱于雅典 |
| gc | 楚国 | 5 | 大翼、突冒和楼船协同，擅长夺船 |
| gv | 魏国 | 4 | 渡河船队推演，舫船载兵，轻舟护送 |
| gq | 齐国 | 4 | 河口船队推演，冲舟夹击，大舟提供弩手火力 |
| gm | 孔雀王朝 | 4 | 内河船队推演，战舟、弓手船、运兵船和轻舟 |

每种船从项目内相近船型继承船体、碰撞舱、装甲材质、桨手和航速。新船包重绘配色，舰队有独立技能、接舷与撞击偏好，船上战士引用同国陆战兵种。孔雀王朝借用早期地中海和西亚木船模型及 `rw_lev` 桨手。舰名、识别旗、船员数值和性能是游戏设定。斯巴达、底比斯、魏国和孔雀王朝各有新旗，雅典、楚、齐沿用已有图案。

## 海图与依据

* `gp_0` 萨拉米斯由雅典代表希腊盟军。`gp_1` 阿吉纽西改为雅典与斯巴达两支独立舰队，参见[色诺芬《希腊史》卷一第六章](https://scriptura.si/works/xenophon-hellenica/3/)。`gp_2` 提尔保留原设定。
* `gp_3` 江关改为秦对楚。[湖南省文史研究馆](https://css.hunan.gov.cn/css/tslm/hxws/wssy/201304/hxwhyj_10/201609/t20160905_3253466.html)记述司马错由蜀攻楚，楚军在江关截击是本图设想。
* `gp_4` 希俄斯近海依据[耶鲁大学古希腊史课程年表](https://oyc.yale.edu/sites/default/files/files/13twilightofthepolis_1.pdf#page=4)中伊巴密浓达率舰队进入爱琴海的记载，设想雅典出舰拦截。
* `gp_5` 黄河渡口假设齐魏两军争渡。舟战表现参照[中国社会科学网《水陆攻战纹铜鉴》](https://www.cssn.cn/kgxc/kgxc_bwzc/202210/t20221031_5557323.shtml)，器物图像不能确定各国具体船型。
* `gp_6` 印度河沙洲以[塞琉古一世远征印度](https://www.iranicaonline.org/articles/india-iv-relations/)为背景。按[穆克吉《旃陀罗笈多和他的时代》第十章](https://indike.org/pramana/ins.polity.mookerji-1943.c13)所述，孔雀王朝水军资料有限。河上交战属推演，对手借用马其顿船队，默认配舰排除四列、五列桨舰。

后四图有 `drill=1`，界面显示“假想推演”，可点“使用推演双方”。胜负由实际交战决定。

## 生成与验证

在仓库根目录执行。改船型、舰队或海图先改 `tools/gp/sea.json`，`bench/SeaGp.cs` 负责写入五个 JSON 文件和 24 个船包。重画四面旗需 Windows、System.Drawing 和楷体。新增船包和 PNG 在本机被 `.git/info/exclude` 忽略，发布时需明确纳入。

```powershell
dotnet build bench/Bench.csproj -c Release --no-restore
$bench = 'bench/bin/Release/net10.0/Bench.dll'
dotnet $bench seagp build
& .\tools\gp\sea-flags.ps1
dotnet $bench seagp
dotnet $bench seadatatest
dotnet $bench seahulltest
dotnet $bench seatest
dotnet $bench seauitexttest
dotnet $bench searun side=gm:gp,mk:gp map=gp_6 serial seed=44 min=46 limit=45
```

`seagp` 校验旗帜、配船、船型包和说明，逐图换边，七图各模拟 720 秒并要求发生船身命中、撞击或接舷，最后七方带齐 28 种船混战至结算。全局船包回归单列春秋吴、齐十种船和本次 24 种船，核对 312055 个原始精细档三角和 4 MiB 压缩预算，保留旧船包的独立基线。

真实界面自检参数为 `dev=SeaUiTest scene=gp out=截图目录`，依次点七个阵营、七张海图和配舰按钮，检查开战与时间推进，默认进入江关。加 `chart=gp_1` 改为进入阿吉纽西。截图为 `s_gp_0.png` 至 `s_gp_6.png` 及所选海图的 `_battle.png`。
