# 历史战役

主菜单的“历史战役”是单独一页，从网页版移植，现在有两场。不经过遭遇战的配兵页：点哪一方就指挥哪一方，部队和船照当年的位置站好，停着开局，按空格开战，停着时也能先下命令。对手强弱在页眉里选。战报上可以“换一方指挥”，也可以回到这一页。

## 滑铁卢（1815 年 6 月 18 日，13:50 到 20:15）

- 法军 31 队，英荷联军 39 队，共 6,082 人，其中 21 队按钟点到场：兰伯特旅 15:20、内伊的骑兵 15:58、亚当旅 17:20、近卫军 18:45、普军 19:28。一局最多 16 分钟，左上角是当天的钟点。
- 法军要夺下拉海圣农庄和北侧十字路口，一起守住 80 秒，或者打垮联军。联军撑到天黑，或者打垮法军。
- 拉海圣守军的来复枪弹送不上来，每人还剩 7 发，打光了只能拼刺刀。
- 双方电脑指挥官照剧本行事：法军先放大炮群，戴尔隆的纵队分路上去，再是内伊的骑兵，最后是近卫军沿大路西侧上来；联军藏在反斜面，纵队上了棱线再开火；重骑兵专冲上了坡的纵队，冲完要退回来歇，有的团会冲过头，直奔大炮群。
- 番号、站位、钟点、胜负取自网页版的 `wat.js`。兵器、弹道、士气用本项目通用的一套，没有为这一仗另调物理数值。

| 位置 | 内容 |
|---|---|
| `sim/Story/Story.cs` | 剧本的共同接口：钟点、下一支援军、到场时间、胜负、战报上的一句话 |
| `sim/Story/Waterloo.cs` | 序列、站位、到场时间、农庄和路口的归属 |
| `sim/Ai/Chief.Waterloo.cs` | 照剧本行事的电脑指挥官 |
| `src/Ui/Hist.cs` | 历史战役这一页和两场的文字 |

没到场的部队是 `UState.Wait`，不在场上、不挨打。它们的炮仍然占着快照里的编号（`GSnap.Off` 为真时不画），所以画面代码按编号存的东西不会错位。

## 特拉法加（1805 年 10 月 21 日，11:45 到 17:00）

用海战原有的 `SeaSkirmish.Options.Scenario = "trafalgar"`：英国 27 艘战列舰对法西联合舰队 33 艘，连巡防舰 31 对 38，按当天的舰名、炮数和船员。最快可以放到 30 倍。战报里每条船后面写着当年的下场。

## 检查

```powershell
dotnet bench\bin\Release\net10.0\Bench.dll storytest            # 序列、站位、到场、胜负、重复跑结果一致
dotnet bench\bin\Release\net10.0\Bench.dll storytest war n=6    # 双方交给电脑打完，看战局像不像当年
& D:\Claude\tools\g.ps1 -Dir <工程> -Res 1600x900 dev=UiTest scene=hist real=1 me=1 noback=1 out=<已有的目录>          # 滑铁卢，从菜单走到战报再换一方
& D:\Claude\tools\g.ps1 -Dir <工程> -Res 1600x900 dev=UiTest scene=hist real=1 me=0 sea=1 noback=1 out=<已有的目录>    # 特拉法加
```

## 选择页的配图

两张图是游戏里拍的（3840×2160 拍，缩成 2560×1440），放在 `data/tex/card_wat.webp` 和 `data/tex/card_traf.webp`。模型改了想重拍，用下面两条，拍完把图复制过去：

```powershell
& D:\Claude\tools\g.ps1 -Dir <工程> dev=CardShot map=滑铁卢 story=waterloo hour=14 sky=Clear t=1 run=4 viewport=3840x2160 size=2560x1440 ext=webp out=<已有的目录> 'at=card_wat:2,13,-.6,5,36,1.5'
& D:\Claude\tools\g.ps1 -Dir <工程> dev=CardShot sea=nap_2 story=trafalgar t=300 run=4 viewport=3840x2160 size=2560x1440 ext=webp out=<已有的目录> 'at=card_traf:38,175,-1.1,4,32,24,12'
```
