# Translating the game text

The source code and data stay in Chinese. English lives in `data/lang/en/*.json`, one `"中文": "English"` pair per line, and is swapped in at the moment text reaches the screen (`sim/Text/Lang.cs`). Text that has no entry stays Chinese, so nothing breaks while a translation is missing.

## Finding and adding missing text

Run from the repository root:

```powershell
dotnet run --project tools/lang -c Release -- check                 # what is still untranslated
dotnet run --project tools/lang -c Release -- missing todo.tsv      # id <Tab> where <Tab> Chinese
dotnet run --project tools/lang -c Release -- merge todo.tsv done.tsv ui.json   # done.tsv: id <Tab> English
dotnet run --project tools/lang -c Release -- try en "第28团 1营"     # see what one string turns into
```

## Rules for an entry

1. **Start with a lower-case letter** unless the first word is a proper noun. The game capitalises the start of a label or sentence by itself. `线列步兵` → `line infantry`, `老近卫掷弹兵` → `Old Guard grenadiers`. Sentences after the first one inside an entry get their own capital.
2. **No final full stop.** The game puts it back when the Chinese had one.
3. `{0}`, `{1}` … are the changing parts (numbers, names, other phrases). Keep every one; the order may change. `{0|man|men}` picks the first word when part 0 is 1, otherwise the last. `{0:th}` writes an ordinal: 1st, 2nd, 3rd. `{0:the}` puts "the" in front of ordinary words but not in front of names. A table that starts with `"#": "1"` only accepts numbers in its slots.
4. Write `\n` for a line break, exactly where the Chinese has it.
5. No Chinese characters and no Cyrillic in the English. `БТР-60ПБ` → `BTR-60PB`, `Т-34/85` → `T-34/85`, `ЗиС-3` → `ZiS-3`, `米格-21` → `MiG-21`, `苏-25` → `Su-25`, `图-16` → `Tu-16`, `歼-10A` → `J-10A`, `轰-6` → `H-6`, `直-9` → `Z-9`, `强-5` → `Q-5`.
6. Keep it short. Labels, buttons and card names have little room: two or three words. Tips should be no longer than the Chinese reads.
7. Plain, direct English. British spelling (armour, calibre, manoeuvre, grey). Keep the dry, matter-of-fact tone; do not embellish and do not add facts.
8. Quotation marks around nicknames: `“喷火”战斗机` → `Spitfire fighter`, without quotes when it is the usual name; NATO reporting names and ship names also without quotes. Use curly quotes “ ” only where a word is really being quoted.
9. Historical people and places take their usual English form: 腓特烈 Frederick, 汉尼拔 Hannibal, 库图佐夫 Kutuzov, 大西庇阿 Scipio Africanus, 托勒密 Ptolemy. Chinese names in pinyin without tone marks, surname first: 卫青 Wei Qing, 岳飞 Yue Fei. Japanese names surname first: 武田信玄 Takeda Shingen. Mongol, Korean and Vietnamese names in their common English form.
10. When one Chinese word needs two translations, the source adds an invisible `\u200b` to one of them, and the entry has it too: `战车` is the ancient chariot, `战车\u200b` the modern vehicle; `横队` is a line of infantry, `横队\u200b` ships in line abreast.
11. Naval pages turn “British Army” into “British fleet” by themselves (`SeaShop.Fleet`).

## Terms

| Chinese | English | Chinese | English |
|---|---|---|---|
| 千年战阵 | Warfront | 遭遇战 | skirmish |
| 大乱斗 | free-for-all | 历史战役 | historical battles |
| 陆战 / 海战 | land / naval | 战例 | historical battle |
| 一方 / 各方 | side / sides | 敌军 / 友军 | enemy / friendly troops |
| 部队 / 一支部队 | unit / units | 兵种 | unit type |
| 士气 | morale | 压制 | suppression |
| 活力 / 体力 | stamina | 动摇 | wavering |
| 溃退 | routing / rout | 覆没 | wiped out |
| 侧翼 / 背后 | flank / rear | 冲锋 | charge |
| 白刃战 | melee | 接敌 | contact |
| 横队 / 纵队 / 方阵 | line / column / square | 散兵 | skirmish order |
| 盾墙 / 矛阵 | shield wall / spear wall | 方阵（希腊、马其顿） | phalanx |
| 放列 / 牵引 | deploy (guns) / limber | 据守 | garrison |
| 掩体 / 工事 | cover / field works | 阵地 | position |
| 据点 | objective | 布阵 | deployment |
| 资金 / 造价 | funds / cost | 配兵 | army list |
| 难度（简单 普通 困难） | easy / normal / hard | 电脑 | AI |
| 步兵 / 骑兵 / 炮兵 | infantry / cavalry / artillery | 将军 / 统帅 | general / commander |
| 战列步兵 / 线列步兵 | line infantry | 轻步兵 | light infantry |
| 掷弹兵 | grenadiers | 猎兵 | jägers (German, Austrian), chasseurs (French), rifles |
| 胸甲骑兵 | cuirassiers | 龙骑兵 | dragoons |
| 骠骑兵 | hussars | 枪骑兵 | lancers / uhlans |
| 近卫 | Guard (proper name), guards | 民兵 / 后备军 | militia / Landwehr |
| 重步兵（希腊） | hoplites | 具装骑兵 | cataphracts |
| 甲士 / 戟士 | armoured infantry / halberdiers (ji) | 弩手 | crossbowmen |
| 战象 / 战车（古代） | war elephants / chariots | 战车（近现代） | tank / vehicle |
| 步兵班 / 机枪组 | rifle squad / machine-gun team | 连部 | company HQ |
| 迫击炮 / 榴弹炮 | mortar / howitzer | 加农炮 / 野炮 | gun / field gun |
| 无后坐力炮 | recoilless rifle | 反坦克炮 | anti-tank gun |
| 主战坦克 | main battle tank | 步兵战车 | IFV |
| 装甲运兵车 | APC | 自行高炮 | SPAAG |
| 实心弹 / 霰弹 | round shot / canister | 榴霰弹 / 高爆弹 | shrapnel / HE |
| 穿甲弹 / 穿深 | AP / penetration | 毫米 / 磅炮 | mm / -pounder |
| 第{0}团 | {0:th} Regt | {0}营 | {0:th} Bn |
| {0}连 / {0}排 / {0}班 | {0:th} Coy / {0:th} Pl / {0:th} Sqd | 第{0}师 / 第{0}旅 | {0:th} Div / {0:th} Bde |
| {0}中队（骑兵、空军） | {0:th} Sqn | 第{0}军 / 集团军 | {0:th} Corps / {0:th} Army |
| {0}队（古代） | {0:th} Coy | 炮连 | battery (Bty) |
| 舰长 / 旗舰 | captain / flagship | 编队 | group |
| 舷侧 / 船头 / 船尾 | broadside / bow / stern | 左舷 / 右舷 | port / starboard |
| 纵列 / 战列 | line ahead / battle line | 接舷 / 跳帮 | board |
| 撞角 / 撞击 | ram | 桨手 | rowers |
| 桅 / 帆 / 帆缆 | mast / sail / rigging | 进水 / 倾斜 | flooding / list |
| 降旗 / 俘获 | strike colours / capture | 殉爆 | magazine explosion |
| 战列舰（帆） | ship of the line | 战列舰（蒸汽以后） | battleship |
| 巡航舰（帆） | frigate | 巡洋舰 / 驱逐舰 | cruiser / destroyer |
| 护卫舰（近现代） | frigate / escort | 导弹艇 | missile boat |
| 三列桨舰 / 五列桨舰 | trireme / quinquereme | 桨帆船 | galley |
| 鱼雷 / 深弹 | torpedo / depth charge | 声呐 / 雷达 | sonar / radar |
| 箔条 | chaff | 近防炮 | CIWS |
| 节 / 海里 | kn / nmi | 秒 / 分钟 / 小时 | s / min / h |
| 米 / 公里 / 公斤 / 吨 | m / km / kg / t | 人 / 门 / 艘 / 架 / 辆 | men / guns / ships / aircraft / vehicles |

Eras: 青铜时代 Bronze Age · 亚述与春秋 Assyria & Spring and Autumn · 城邦与战国 City-States & Warring States · 罗马争霸 Rise of Rome · 罗马帝国 Roman Empire · 中世纪早期 Early Middle Ages · 十字军与蒙古 Crusades & Mongols · 百年战争 Hundred Years’ War · 大航海 Age of Discovery · 三十年战争 Thirty Years’ War · 七年战争 Seven Years’ War · 拿破仑战争 Napoleonic Wars · 线膛枪时代 Age of Rifles · 帝国黄昏 Twilight of Empires · 一战 World War I · 二战 World War II · 冷战 Cold War.
