# 七国兵模和选兵复测

沿用[陆战兵表](powder.md)的装备和骨架。七国共 54 张可购兵卡与 7 个将领兵种，每个模型有六档网格。[海战](powder-sea.md)的登船兵也使用这些兵模。分级简化时尽量保留头饰、轮廓、兵器与骑手姿态，近景增加饰边、盔片、羽轴和衣褶。衣色、盔饰、单位编号和枪炮外形有游戏化取舍，按兵种固定，不按战役换装。

## 哪些地方改了

- **波兰立陶宛**。翼骑兵使用钢盔、护鼻、分节后颈甲与单羽翼。盔形参考[大都会艺术博物馆的波兰盔](https://www.metmuseum.org/art/collection/search/27090)。单翼取材于[波兰国家银行的骑兵史介绍](https://nbp.pl/wp-content/uploads/2022/11/2009_01___husarz_XVII_wiek_en.pdf#page=2)中对战斗装饰的说明。游戏中统一加翼便于辨认。枪全长 4.8 米，握点前 3.95 米，后 0.85 米，参考[波兰军事博物馆藏骑枪](https://muzeumwp.pl/mwpedia/kopia-husarska-z-xvii-wieku/)。换用无甲坐骑时同时替换马匹网格、鞍具及图集右半边的底色和法线，骑手骨架不变。
- **明朝和清朝**。晚明保留战袄、藤牌与骑兵武装，火铳兵用宽檐铁笠。后金和清初的披甲兵换成带护颈的盔和随上臂活动的披膊，调整号衣、甲钉和旗色，火器兵与炮手另用轻装。形制参考[故宫博物院对清早期武备的研究](https://www.dpm.org.cn/Uploads/File/2020/03/26/u5e7c1fae7a18e.pdf)。选兵仍以“清朝”归类，萨尔浒战例显示“后金八旗”。
- **俄国和西班牙**。俄国步兵用绿衣红饰，掷弹兵用高帽。西班牙步兵用浅色上衣，掷弹兵用黑色毛帽，近卫军用蓝衣。兵模从七年战争时期的三角帽、胸甲、龙骑和炮手骨架派生。造型参考[俄国步兵军服图录](https://www.kronoskaf.com/syw/index.php?title=Uglitskiy_Infantry)及[西班牙 1762 年军服图录](https://lossoldaditosdeplomo.com/wp-content/uploads/2021/07/SOLDADOS-DE-ESPAN%CC%83A-JOSE-MARIA-BUENO_compressed.pdf#page=89)。
- **奥斯曼**。耶尼切里保留白垂帽，换燧发枪。新军用蓝软帽、红衣裤、带刺刀的燧发枪，参照 [Shaw 对塞利姆三世新军的研究](https://psi424.cankaya.edu.tr/uploads/files/Shaw%2C%20The%20Nizam-i%20Cedid%20Army%20under%20Sultan%20Selim%20III%2C%201789-1807%20%281965-1966%29.pdf#page=13)中的早期编制。阿尔巴尼亚散兵增加褶裙，参照[格林尼治皇家博物馆藏持枪人物素描](https://www.rmg.co.uk/collections/objects/rmgc-object-133458)。
- **印度**。取[阿萨耶一战](https://collection.nam.ac.uk/detail.php?acc=1971-02-33-550-3)的马拉塔联军为代表。欧训步兵与掷弹兵使用带刺刀的燧发枪，地方火枪手使用火绳枪。骑兵、炮手和步兵戴多层包头巾，配色随兵种变化。没有用一种制服代表整个南亚的所有军队。

羽翼、披膊、头巾和褶裙按现有骨骼驱动，没有单独的布料动力学和碰撞体。大幅度转身、骑乘和倒地时，饰物可能局部穿插。炮手以本军服饰出场，炮身、弹药和马队来自兵表指定的同类炮。

## 实机结果

Windows 导出版实跑三个时代的陆战和海战。七国逐个选取并购买全部兵卡，切换地图、换成历史双方，再由选兵界面进入部署和战斗。开发版首次跑拿破仑战争时有一次未选中埃及马穆鲁克，单独复测和最终导出版都成功选中。未定位偶发漏点的原因。另在展示场景中检查七国模型、翼骑兵侧面及阿尔巴尼亚散兵行进。

## 重建和检查

从仓库根目录执行。兵模只使用项目现有模型和本机的 .NET 与 Godot。

```powershell
foreach ($era in 'tyw','syw','nap') { & ./tools/gp/models.ps1 -GodotPath $GODOT -Only $era }
dotnet build bench/Bench.csproj -c Release
dotnet bench/bin/Release/net10.0/Bench.dll medievalarttest powder
```

读回全部 61 个兵种和 366 档网格，检查动作组、骨骼、索引、单翼、长枪及有无刺刀。没有通条的炮手占用通用步兵动作的前 22 根骨骼。

在游戏参数分隔符 `--` 后加入以下参数。选兵和配舰检查把 `scene` 分别改成 `tyw`、`syw`、`nap`，截图目录须可写。另用 `scene=traf` 单独检查特拉法加的四支舰队。

```text
dev=UiTest scene=tyw real noback out=shots
dev=SeaUiTest scene=tyw real noback out=shots
dev=TroopScene play=row map=新奥尔良 at=-100,0 gap=200 ks=pl_hus yaw=0.1 seq=0.5@-3.8,2.85,2.1@0,1.94,0 out=shots/hussar
```
