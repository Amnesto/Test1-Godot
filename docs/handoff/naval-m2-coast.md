# 2020 年代海战的乌克兰和伊朗

[舰船脚本](../../tools/sea/m2/coast.mjs)追加四型乌克兰舰艇和五型伊朗舰艇。按整个年代的代表配置制作，一种舰型在游戏中采用同一套参数。舰名池没有逐年增减。手选编队可以复现已经退出一线的舰船，也可将不同海域的船集中在同一片海面。推演不重建任何一场实际战斗。

## 乌克兰

- **萨海达奇内酋长号**沿用 1135 型舰体和轮机段，舰艏改成单装 100 毫米炮，舰艉设置机库、停机坪及两座近防炮。配一架卡-27，游戏内不带反舰导弹。自动编组按 2021 年旗舰状态处理。外形与配置参考[乌克兰造船业图册](https://progress.gov.ua/wp-content/uploads/2020/08/shipbuilding-and-marine-equipment-industry.pdf#page=20)和[舰历](https://en.wikipedia.org/wiki/Ukrainian_frigate_Hetman_Sahaidachny)。
- **岛级**统一按早期接收的巡逻艇加装 25 毫米双联炮的状态。不同批次的后续武器变更没有另列。参考[乌海军试训报道](https://militarnyi.com/uk/news/slov-yansk-vidpratsyuvav-elementy-eksperymentalnoyi-kursovoyi-zadachi/)。
- **毒蛇 M 型**采用低矮船体和艏艉各一座 30 毫米炮的布局。借用 AK-230 的外形和同口径炮弹，每座按一根身管结算。没有单独模拟步兵武器、榴弹发射器及反坦克导弹。参考[布恰号入列报道](https://www.navalnews.com/naval-news/2023/05/ukraine-commissions-gyurza-m-class-gunboat-bucha/)。
- **普里卢基号**按拆除原反舰弹发射筒后的火炮配置，保留舰艏 76 毫米炮和舰艉近防炮。船体使用常规快艇近似，没有单独模拟水翼。参考[修理记录](https://militarnyi.com/uk/news/zavershyvsya-dokovyj-remont-kateru-pryluky/)及[舰型简表](https://odin.t2com.army.mil/WEG/Asset/953c14f1ceaecd201f8933ede98fd4ee)。

## 伊朗

- **莫杰级**和**阿尔万德级**分别使用带直升机坪的舰艉和装有火炮的舰艉。莫杰级按四枚反舰导弹的早期配置，舰空弹共用通用单臂发射架造型。保留起降平台，未配常驻直升机。两型舰的舰炮、轻型鱼雷和部分传感器借用现有同类装备。参考[德纳号服役报道](https://www.navalnews.com/naval-news/2021/06/iranian-navy-commissions-a-new-minesweeper-and-a-light-frigate/)和[舰型识别资料](https://www.oni.navy.mil/Portals/12/Intel%20agencies/iran/Iran%20022217SP.pdf#page=35)。
- **西纳级**按 47 米级快艇布置舰桥、桅杆、反舰导弹与前后炮位。反舰导弹使用游戏的努尔型，发射筒共用现有造型。参考[卡曼和西纳级舰型表](https://www.globalsecurity.org/military/world/iran/kaman-specs.htm)。
- **塔里克级**沿用基洛级常规潜艇模型。**征服者级**缩短艇体并单独调整围壳、艇艏鱼雷管与潜航参数。两者使用同类重型鱼雷数据，征服者级没有另加潜射导弹。参考[塔里克号舰历](https://en.wikipedia.org/wiki/IRIS_Taregh)和[征服者号服役报道](https://www.navalnews.com/naval-news/2019/02/islamic-republic-of-iran-navy-commissions-600-tons-fateh-submarine/)。

脚本中的 L 是绘制船体所用的水线长度，艏艉外伸另计。舰型资料不详时，排水量、雷达和声呐、弹药存量、安静性、航速和分舱均采用游戏估值。费用不代表实际采购价格。自动编组受年代、地图和本国可用船数限制，近海巡逻艇队伍可能花不完预算。
