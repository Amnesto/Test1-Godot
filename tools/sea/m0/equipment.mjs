// 数值是同类装备在本游戏中的估值。look 只指定绘制模型，交战、挂载与弹药按自己的键查询。
export function equipment(put) {
  const add = type => (key, base, name, patch) => put(type, key, base, {
    ...(['missile', 'air'].includes(type) && { look: base }), name, ...patch,
    src: '估，按 ' + base + ' 同类游戏参数调整，见 docs/handoff/naval-m0.md',
  });
  const missile = add('missile'), radar = add('sensor'), torp = add('torp'), air = add('air');
  missile('ram', 'wolf', 'RIM-116「滚体」近防导弹', { guide: 0, seek: 8, v: 720, r: 9, min: .35, m: 74, wh: [11, 4, 'hbx'], floor: 2, turn: 43, gap: 1.5, pk: .63, pkl: .76 });
  missile('essm', 'ssp', 'RIM-162「改进型海麻雀」', { r: 42, v: 1080, m: 280, floor: 3, ceil: 15000, turn: 41, burn: 13, pk: .69, pkl: .77, gap: 2 });
  missile('sm2b', 'sm2', 'SM-2MR「标准-2」IIIA 型', { r: 135, floor: 5, burn: 36, pk: .73, pkl: .69, gap: 3 });
  missile('ast30', 'sm2', '「紫菀」30', { guide: 0, seek: 18, r: 105, min: 3, m: 450, wh: [20, 9, 'hbx'], v: 1200, floor: 4, turn: 46, pk: .78, pkl: .74, gap: 2, surf_hit: 0 });
  missile('vlw', 'wolf', '垂直发射型「海狼」', { r: 10, min: .8, floor: 3, gap: 2, pkl: .69 });
  missile('yj83', 'yj8', '鹰击-83', { r: 125, m: 800, v: 308, cruise: 15, end: 5, seek: 18, reli: .86, decoy: .44 });
  missile('yj62', 'yj8', '鹰击-62', { r: 260, min: 12, m: 1240, hit: 850, dia: 540, wh: [300, 100, 'rdx', 'sap'], v: 280, cruise: 22, end: 7, hp: 1, seek: 22, reli: .83, decoy: .48, rcs: .19 });
  missile('hq9', 's300', '海红旗-9', { r: 115, floor: 12, guide: 0, seek: 18, pk: .68, pkl: .56, gap: 3 });
  missile('hq16', 'sm2', '海红旗-16', { r: 40, m: 650, v: 880, floor: 7, pk: .65, pkl: .59, gap: 3, surf_hit: 0 });
  missile('hq7', 'ssp', '海红旗-7', { r: 12, m: 85, wh: [14, 6, 'hbx'], guide: 2, v: 730, floor: 5, pk: .52, pkl: .49 });
  missile('aim120', 'aim7f', 'AIM-120C 中程空空导弹', { r: 80, m: 157, wh: [20, 9, 'hbx'], guide: 0, seek: 17, turn: 34, burn: 17, reli: .87, pk: .66, pkl: .56 });
  missile('r27', 'aim7f', 'R-27R 中程空空导弹', { r: 55, m: 253, turn: 29, reli: .77, pk: .54 });
  missile('r73', 'aim9l', 'R-73 格斗导弹', { r: 22, m: 105, turn: 42, pk: .68 });
  radar('spy1d', 'spy1', 'AN/SPY-1D 相控阵雷达', { ar: 365, bear: .16 });
  radar('sampson', 'spy1', '「桑普森」多功能雷达', { ar: 330, bear: .14, per: 1.5 });
  radar('t996', 't992', '996 型雷达', { r: 42, ar: 140, per: 3, air: 1 });
  radar('t2050', 'sqs53', '2050 型舰壳声呐', { r: 16, pas: 25 });
  radar('t346', 'spy1', '346 型雷达', { r: 43, ar: 270, bear: .24, per: 1.5 });
  radar('t382', 't992', '382 型雷达', { r: 42, ar: 190, per: 4, air: 1 });
  torp('b_spf', 'u21_48', '「旗鱼」重型鱼雷', { kn: 63, run: 32000, kn2: 40, run2: 51000, w: [300, 'hbx'], seek: 3700 });
  torp('c_yu6', 'u21_48', '鱼-6', { kn: 48, run: 28000, run2: 40000, w: [260, 'hbx'], seek: 2700, reli: .8 });
  torp('c_yu7', 'u_mk46', '鱼-7', { kn: 42, run: 10500, seek: 1250, reli: .8 });
  air('f18e', 'a18', 'F/A-18E「超级大黄蜂」', { look: 'f18e', len: 18.35, fold: 9.32, roles: [1], mx: 1035, m: 21, radar: 148, rcs: 4, fuel: 132, span: 13.6, bomb: undefined, aam: ['aim120', 4, 'aim9l', 2] });
  air('a18c', 'a18', 'F/A-18C「大黄蜂」攻击机', { radar: 110, fuel: 112 });
  air('f18s', 'a18', 'F/A-18C「大黄蜂」反舰型', { roles: [4], radar: 110, fuel: 110, bomb: undefined, asm: ['ahpn', 2] });
  air('f18f', 'a18', 'F/A-18F「超级大黄蜂」双座反舰型', { look: 'f18f', len: 18.35, fold: 9.32, crew: 2, roles: [4], mx: 1035, m: 22, radar: 148, fuel: 128, span: 13.6, bomb: undefined, asm: ['ahpn', 2] });
  air('sh60f', 'sh60', 'SH-60F「海鹰」反潜直升机', { radar: 48, dip: 9 });
  air('sha2', 'shr', '「海鹞」FA.2', { radar: 83, aam: ['aim120', 2, 'aim9l', 2] });
  air('gr7', 'shb', '「鹞」GR.7/9', { fuel: 95, night: 1, radar: 0, span: 9.25 });
  air('mer', 'skg', '「灰背隼」HM.1', { fuel: 310, m: 13.5, kt: 133, mx: 164, radar: 90, dip: 10, torp: 'b_sting', hp: 1.5 });
  const flanker = { look: 'su33', kt: 490, mx: 1190, st: 128, cl: 207, ce: 17000, tn: 19, fuel: 130, m: 25, span: 14.7, rcs: 13, crew: 1, radar: 116, gun: 'aa_30ad' };
  air('su33', 'f14', '苏-33 舰载战斗机', { ...flanker, aam: ['r27', 4, 'r73', 2] });
  air('su33b', 'a18', '苏-33 对海攻击型', { ...flanker, bomb: ['bm_fab250', 4], aam: ['r73', 2] });
  air('z9', 'lnx', '直-9C', { mx: 150, fuel: 170, torp: 'c_yu7', radar: 65, dip: 5, asm: undefined });
}
