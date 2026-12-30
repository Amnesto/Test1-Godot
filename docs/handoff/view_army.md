# 士兵、载具和特效画面复查

编号采用 [view_defects.md](view_defects.md) 中 `- **(` 的出现次序，从 1 起。本组共 13 项。改动限于画面，未动模拟、地图、兵种包或弹道。复查以本地 04e7b6a 为起点。

## 复查结果

图名相对本机的 `shots/handoff/troopreview/`，均为 JPG。图和镜头清单未纳入版本库。`before` 是第一批旧图，`review` 是 15 组复拍，`last` 补拍天气和近景，`final` 是最后改过浅壕和衣领后重拍的 7 组。

| 编号 | 处理 | 依据和复查 |
|---|---|---|
| 11 | 修正钢盔和胸甲映出大片蓝天。士兵材质的金属反射按粗糙度混入偏暖的灰色天光，保留太阳高光和原色。 | 马刺之战 `before/lips`、`review/lips` 同机位。盔顶矩形像素 x=540–751、y=3–110 的平均蓝减红由 19.36 降到 3.43，蓝减红大于 30 的像素从 16.8% 降到 0。另看 hm、lm 的 near 及八里桥 `review/rider`。 |
| 12 | 落叶方片的顶点跨度为 2，半宽改成 1.5–2.75 厘米，距眼睛 3–5 米淡入，直射光随云影变化。 | 对照网页版 `amb.js` 的单位平面。复查帕维亚 `last/pavia`、`last/teCamp`，以及奥斯特里茨、洛伊滕的 deploy 和 mid，未见遮住天空的大色块。 |
| 30 | 法军旗原本只纠正了中间的字。背面另翻转两侧 N 徽字，保留蓝白红顺序和镶边。 | 埃劳 `before/fr1` 的 N 反写，`review/fr1` 和 `review/fr2` 从正反两面读字，四角和中央均正常。 |
| 32 | 夜间在未布置营火的帐篷群旁补小火，42 米内已有营火就跳过。选空地，避开水、壕沟和建筑。持续灯按发光当前时刻生效，暂停也能看见。 | 马斯特里赫特 m051 有 5 座 tentb。22 时看 `before/fire` 与 `review/fire`，门前有小火、烟，地面和帐篷受暖光照亮。只复测了这处有原始报告的夜营。 |
| 34 | 将旧炮模型中已有的铜材质识别结果分给专用材质，降低磨亮表面的粗糙度，纹理暗处保留暗锈。现代炮钢材质不变。 | 埃劳 `before/bronze` 与 `review/bronze` 的炮管有连续窄高光，轮圈和炮架保持各自的色泽。另看利尼 `review/lgGun`、葛底斯堡 `review/gettyGun` 和 syw、nap 的 gear。 |
| 45 | 与 11 同源，复用了同一处反射修正。 | 马刺之战 `review/helm`、`review/troop` 看成排头盔，八里桥和利尼 `review/rider`、`review/lgHorse` 看骑兵胸甲。无需改天空、水面或非金属材质。 |
| 46 | 近景唇片材质号为 36，嘴角的窄三角形法线朝脸部曲面平滑过渡，减弱唇片的镜面反光。 | 马刺之战 `review/lips`、特拉蒙 `review/gaul`、阿拉曼 `final/mouth`。嘴角亮线减轻，保留唇缝。没有改原模型拓扑，某些角度缩小后仍能看到单像素亮点。 |
| 62 | 雨天默认由 `weather_fall` 绘制，`fx_fall` 是备用路径。两处都按相机深度限制雨丝的投影宽度和长度，2–4 米淡入，压窄后不补亮，雪花不变。 | 帕维亚 `before/rain`、`review/rain` 和 `review/close`，以及奥斯特里茨 `last/highRain`、帕斯尚尔 `last/mudRain` 和 `last/heavyRain`。高机位没有大白条。备用雨丝只核对了代码。 |
| 64 | 罗马 ri 旗未列入字区表，已补上；反向采样同时改正纹理梯度。 | 阿莱西亚 `before/ri1` 为反字，`review/ri1` 和 `review/ri2`、条顿堡森林 `review/forest1` 和 `review/forest2` 的 SPQR 正反可读。 |
| 67 | 基线中士兵、持械、旗、载具和实体弹丸已接 `shade.gdshaderinc`，直射光乘 `g_cloud`，雾用 `g_haze`。烟用 `g_cloud`、`g_fog`，材质环境光由经过天光校正的天空提供。本轮补上落叶云影。 | 核查 `soldier`、`held`、`flag`、`rig`、`fx_proj`、`fx_puff`，避免再乘一次云影。德浪河谷阴天 `final/closeUS`、`final/shadow`、`final/cmpTank` 和帕斯尚尔雨天 `last/heavyRain` 中，材质与周围阴影协调。未逐帧测量烟团穿过云影时的亮度。 |
| 68 | 按 `House/Field.cs` 的中线、壕底和踏板高度摆放近处活人，鞋尖离开板墙。按木板段中心识别土桥和炮击破坏。布阵首帧从地形取深度，暂停时镜头从远处切近也刷新落脚高度。 | 帕斯尚尔 `before/de2` 与 `final/de2`、凡尔登 `final/frtrench`、阿拉曼 `last/alaTrench` 与 `final/alaTrench`、索姆河 `last/s2` 与 `final/s2`。原先浅壕中悬空和半身陷在板里的士兵站到踏板上。未逐个检查壕沟交叉口、运动中每个姿势与倒地动作，手持长枪仍可能穿入护墙。 |
| 85 | 仅给 xb_des 启用卡其衫材质。肩袖放松、压低布面下的肌肉法线，门襟盖住过长的开口，收窄鼓起的短裤边缘。 | 阿拉曼 11 队 `before/shirt` 与 `final/shirt`、`final/collar`，12 队 `final/desert`。胸口不再有一串亮点。马刺之战和特拉蒙的其他服装与皮肤不走此分支。近看仍有原模型的肩部折角。 |
| 95 | 保留已有的逐匹待机相位，在普通骑兵马匹的毛皮区域增加稳定的毛色差别和部分额白。骑手、象、战车不用此调色。 | 八里桥 `before/rider` 与 `review/rider`，利尼 `review/lgHorse`、葛底斯堡 `review/gettyHorse`。同一排能区分深色、栗色、灰色个体，抬蹄和转头原本已有差别。马具仍按兵种统一。 |

## 复测方法

主工程统一编译后，用 `g.ps1` 逐组跑暂停机位，分辨率 1280×720，画质 2，视角 40°，每个机位等 65 帧。最后一轮 7 组全部退出码为 0，未报着色器错误。以下命令可不依赖清单复拍阿拉曼踏板。

```powershell
. D:\Claude\tools\env.ps1
& D:\Claude\tools\g.ps1 -Dir D:\Claude\Test1-Godot -Res 1280x720 'map=阿拉曼' 'side=xb:w2,xd:w2' pause 'cam=-136.7,2.93,210.18' 'look=-134,2.72,209.86' 'shot=D:\Claude\Test1-Godot\shots\ala_board.png'
```

另用 `cmp.ps1` 的 18 个年代、36 张并排图检查跨年代影响。战斗参考图与布阵图的士兵位置、战损和烟量不同，空镜头无法验证服装或武器细节，故另用以上实兵机位。帧时由全项目统一测量，本表不报告分模块 GPU 耗时。
