// 单位沿用 phys/sea。能力、库存和机群挂载均按本作的交战尺度估算。
export function equipment(put) {
  const add = type => (key, base, name, patch) => put(type, key, base, {
    name, ...patch, src: '估，基于 ' + base + ' 的游戏估值，非实测，见 docs/handoff/naval-m2.md',
  });
  const m = add('missile'), r = add('sensor'), a = add('air');
  m('sm6', 'sm2b', '标准-6 远程防空导弹', { r: 225, guide: 0, seek: 24, turn: 32, burn: 44, pk: .79, pkl: .74 });
  m('nsm', 'hpn', '海军打击导弹 NSM', { look: 'hpn', r: 182, m: 410, hit: 310, wh: [125, 48, 'hbx', 'sap'], cruise: 12, end: 4, guide: 0, seek: 17, decoy: .27, rcs: .055 });
  m('camm', 'essm', 'CAMM「海上拦截者」', { r: 26, m: 99, wh: [12, 5, 'hbx'], guide: 0, seek: 12, min: 1, turn: 44, pk: .71, pkl: .72 });
  m('yj18', 'yj83', '鹰击-18 反舰导弹', { r: 290, m: 1600, hit: 720, wh: [260, 84, 'rdx', 'sap'], dia: 533, v: 330, end: 5, seek: 23, decoy: .4, hp: 1 });
  m('hq10', 'ram', '海红旗-10', { r: 9, seek: 7, pk: .59, pkl: .68 });
  m('oniks', 'mos', 'P-800「缟玛瑙」', { look: 'mos', r: 290, m: 3000, hit: 1600, dia: 670, v: 730, seek: 31, wh: [250, 85, 'rdx', 'sap'], decoy: .39, reli: .82 });
  m('kalibr', 'yj18', '3M-54「口径」反舰型', { look: 'tasm', v: 312, r: 230, seek: 20, wh: [200, 65, 'rdx', 'sap'], decoy: .43 });
  m('redut', 'hq16', '「堡垒」9M96 舰空导弹', { r: 80, guide: 0, seek: 15, floor: 5, m: 420, wh: [24, 10, 'hbx'], pk: .69, pkl: .63 });
  m('uran', 'hpn', 'Kh-35「天王星」', { look: 'hpn', r: 130, m: 620, hit: 452, wh: [145, 50, 'rdx', 'sap'], seek: 18, decoy: .46 });
  m('noor', 'yj83', '「努尔」反舰导弹', { r: 110, seek: 15, reli: .79, decoy: .51 });
  m('mehrab', 'sm1', '「梅赫拉布」舰空导弹', { look: 'sm1', r: 36, floor: 18, pk: .47, pkl: .39 });
  m('pl12', 'aim120', '霹雳-12 中距空空导弹', { r: 71, seek: 15, pk: .59, pkl: .46 });
  m('pl8', 'aim9l', '霹雳-8 近距空空导弹', { look: 'aim9l', r: 17, turn: 37 });
  m('yj83k', 'yj83', '鹰击-83K 空射型', { m: 610, hit: 460, r: 150 });
  m('jsm', 'nsm', '联合打击导弹 JSM', { look: 'ahpn', r: 200, m: 415, min: 6 });
  r('spy6', 'spy1d', 'AN/SPY-6 相控阵雷达', { r: 49, ar: 410, err: .0008, bear: .12 });
  r('artisan', 't996', '997 型多功能雷达', { r: 44, ar: 185, bear: .3, per: 2 });
  r('t346a', 't346', '346A 型相控阵雷达', { r: 46, ar: 325, bear: .2 });
  r('poliment', 't346', '「多面堡」相控阵雷达', { r: 44, ar: 285, bear: .23 });
  a('mh60r', 'sh60', 'MH-60R「海鹰」', { look: 'sh60', radar: 145, dip: 11, fuel: 250, crew: 3 });
  const c = { look: 'f35c', len: 15.7, fold: 9.25, jet: 1, mx: 1000, kt: 490, st: 130, cl: 171, tn: 18, ce: 15500, m: 24,
    span: 13.1, hp: 1.65, rcs: .2, radar: 185, fuel: 155, gun: undefined, aam: ['aim120', 2] };
  a('f35c', 'f18e', 'F-35C「闪电 II」制空型', { ...c, aam: ['aim120', 4] });
  a('f35cb', 'a18c', 'F-35C「闪电 II」攻击型', { ...c });
  a('f35cs', 'f18s', 'F-35C「闪电 II」反舰型', { ...c, asm: ['jsm', 2] });
  const b = { look: 'f35b', len: 15.6, fold: 10.7, vtol: 1, st: 32, span: 10.7, fuel: 118, m: 21, tn: 17, rcs: .23 };
  a('f35b', 'f35c', 'F-35B「闪电 II」制空型', b);
  a('f35bb', 'f35cb', 'F-35B「闪电 II」攻击型', { ...b, bomb: ['bm_mk83', 2] });
  const j = { look: 'j15', len: 21.19, fold: 8.19, radar: 141, rcs: 10, fuel: 132, aam: ['pl8', 2] };
  a('j15', 'su33', '歼-15「飞鲨」制空型', { ...j, aam: ['pl12', 4, 'pl8', 2] });
  a('j15b', 'su33b', '歼-15「飞鲨」攻击型', j);
  a('j15s', 'su33b', '歼-15「飞鲨」反舰型', { ...j, roles: [4], bomb: undefined, asm: ['yj83k', 2] });
}
