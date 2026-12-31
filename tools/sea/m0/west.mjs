// 2001–2010 年美英舰队。舰身沿用 c8 的本地坐标，z 正方向朝舰首。
// 舰历、简化项、估值口径见 docs/handoff/naval-m0-west.md。
export function west({ db, add }) {
  const roster = (s, p, name, cost, crew, names, numbers, tip) => {
    s.name = name;
    s.cost = cost;
    s.n = s.crew = crew;
    s.nm = names;
    s.num = numbers ? numbers.map(String) : names.map(() => null);
    if (s.nm.length !== s.num.length) throw new Error(name + ' 舷号数量不符');
    delete s.nmfL;
    s.tip = tip;
    delete p.ok;
    p.src = '估，' + name + '，公开概况及游戏取舍见 docs/handoff/naval-m0-west.md';
  };
  const hull = (s, p, L, B, dr, fb, H, t, kt, ext, aft, sheer) => {
    Object.assign(s, { L, B, dr, fb, H, h: fb * .5, vk: kt });
    Object.assign(p, { t, dr, kt });
    Object.assign(s.hu, {
      shF: sheer, stem: [[-2.5, -1.4], [0, 0], [fb, ext]], strn: [[-2.5, -1.6], [0, 0], [fb, aft]],
    });
  };
  const mast = (s, z, base) => {
    const y = s.fb + base;
    s.ms = [{ i: 0, z, H: s.H - 1, lo: 1, r: .16, ns: 0, rt: 0, sh: .75, y0: y, dk0: y, st: 0 }];
    s.nm3 = [1, 2];
  };
  const asroc = (s, p, rounds) => {
    s.roc = ['asroc', rounds];
    p.as = [['asroc46', 1, rounds, 1]];
    // 母型有只画底座的 t3。按两舷各一座还原鱼雷管，避免烘焙时漏管。
    const tubes = s.lay.find(row => row[0] === 't3');
    if (tubes && tubes[5] === 0) tubes[5] = p.tp[1] / 2;
  };
  const ukGun = (s, z) => {
    s.mt = structuredClone(db.SHIP.zb_shf.mt);
    s.mt[0].p = [[z, 0]];
  };
  const ukTorp = (s, p, n) => {
    s.tta = ['sting', n];
    p.tp = ['b_sting', n, 12, 480];
  };
  const block = (z, h, layers) => [['blk', z, h, layers, {}], ['grf', z, h, layers, {}]];

  add('ua_nim', 'za_nim', (s, p) => {
    roster(s, p, '尼米兹级核动力航空母舰（2010 年）', 1580, 5500, [
      '尼米兹|Nimitz', '艾森豪威尔|Dwight D. Eisenhower', '卡尔·文森|Carl Vinson',
      '西奥多·罗斯福|Theodore Roosevelt', '亚伯拉罕·林肯|Abraham Lincoln',
      '乔治·华盛顿|George Washington', '约翰·斯坦尼斯|John C. Stennis', '哈里·杜鲁门|Harry S. Truman',
    ], [68, 69, 70, 71, 72, 73, 74, 75],
    '按尼米兹号 2010 年初的第 11 舰载机联队编成。F/A-18E 巡逻制空，F/A-18C 负责轰炸，双座 F/A-18F 挂载反舰导弹。');
    s.cv = { f: ['f18e', 12], d: ['a18c', 22], t: ['f18f', 12], dp: 1 };
    s.hel = ['sh60f', 7];
    s.ciw = [['phx', 2]];
    s.sam = [['ssp', 3, 24, 3], ['ram', 2, 42, 2]];
    // 先列出三座海麻雀，余下的两个近防位让给滚体导弹。
    s.lay = s.lay.filter(q => !(q[0] === 'ci' && q[2] === 4.2));
    s.lay.push(['bx', 'ssp', -142.6, 30.2, 90, 4.2]);
    s.lay.push(['dom', -48.5, -32, 26.5, .95, '#d5d7d8', { one: 1 }]);
    s.chf = 8;
    p.mar = 220;
  });
  add('ua_tic', 'za_tic', (s, p) => {
    roster(s, p, '提康德罗加级导弹巡洋舰（垂发型）', 800, 360, [
      '邦克山|Bunker Hill', '莫比尔湾|Mobile Bay', '安提坦|Antietam', '莱特湾|Leyte Gulf',
      '圣哈辛托|San Jacinto', '尚普兰湖|Lake Champlain', '菲律宾海|Philippine Sea', '普林斯顿|Princeton',
    ], [52, 53, 54, 55, 56, 57, 58, 59],
    '从“邦克山”号起，舰首和舰尾的双臂发射架换成了两组 Mk 41。前后各保留一门 127 毫米舰炮，舰尾仍有“鱼叉”发射箱。');
    s.sam = [['sm2b', 2, 80, 16]];
    s.lay = s.lay.flatMap(row => {
      if (row[0] === 'ml') return [row[2] > 0
        ? ['vl', 41.6, 49, 3.7, 8, 8, 0, 2.5] : ['vl', -53.1, -46.6, 3.7, 8, 8, 0, 2.5]];
      return row[1] === 'asroc_via' ? [] : [row];
    });
    asroc(s, p, 12);
    p.t = 9800;
    p.kt = s.vk = 32;
  });

  // 同一船体的两批伯克。IIA 舰艉双机库之间留出抬高的发射区，早期型只有起降甲板。
  function burke(s, p, hangar) {
    hull(s, p, 143.3, 18.3, 6.3, 5.6, 45, hangar ? 9300 : 8300, 31, hangar ? 10.2 : 8.2, 1.8, 1.9);
    Object.assign(s.hu, { b1: .32, tr1: .85 });
    delete s.rd;
    mast(s, 10, 28.8);
    s.mt = [{ ...s.mt[0], p: [[52, 0]] }];
    // Racks 按顺序分配垂发区。一型两组发射区都用标准弹，IIA 将前组分给改进型海麻雀。
    s.sam = hangar ? [['essm', 1, 24, 4], ['sm2b', 1, 56, 12]] : [['sm2b', 2, 60, 12]];
    s.chf = 8;
    s.son = 1.35;
    s.ciw = [['phx', hangar ? 1 : 2]];
    if (hangar) {
      delete s.ssm;
      s.hel = ['sh60', 2];
    } else {
      delete s.hel;
    }
    p.se = ['spy1d', 'sps67', 'spg62', 'sqs53', 'esm32'];
    p.mar = 15;
    asroc(s, p, 8);
    s.lay = [
      ['vl', 38, 42, 3.6, 8, 4, 0, null],
      ['utw', 0, 5.2, [3, 32, 8.2], [3.5, 31, 7.5], { r: 2 }],
      ['utw', 5.2, 12.2, [7, 29, 7.5], [7.8, 28.2, 6.7], { r: 2.2 }],
      ['spy', 28.63, 2.65, 8.8, 1.85, 0, .11], ['spy', 7.32, 2.65, 8.8, 1.85, 180, .11],
      ['blk', 20, 12.2, [[6.95, 6.2, 8.4, 2.55, 1, 1.4], [4.5, 5.4, 4.6, 1.5]]],
      ['ra', 'g62', 21, 16.25], ['dom', 16.4, 5.4, 14.75, .88],
      ['lm', 10, 12.2, 28.8, 2.3, .7, { pf: [[.42, 2.9, 2], [.72, 2, 1.6], [1, 1.6, 1.6]] }],
      ['ra', 'nav', 10, 28.9, { ms: 0 }],
      ['utw', 0, 4.1, [-24, 3, 5.6], [-24, 3, 5.25]],
      ['ugtu', -1.3, 0, 4.1, 8.5, 4, 3.6, [2, 2]], ['ugtu', -16.3, 0, 4.1, 8.5, 4, 3.6, [2, 2]],
      ['o', -8.6, 6.9, 3.7, .4], ['t3', -18, 6.7, 80, 0, 3],
      ['utw', hangar ? 6.2 : 0, 9.6, [-30.5, -24, 6.9], [-30.4, -24.1, 5.7], { r: 1.2 }],
      ['blk', -25.8, 9.6, [[3.5, 1.55, 1.55, 2.4]]],
      ['ra', 'g62', -25.8, 12, { yw: 180 }], ['ra', 'g62', -29, 9.6, { yw: 180 }],
      ...(hangar ? [
        ['hg', -44.5, -24, 7.9, 6.2, 0, { n: 2 }],
        ['vl', -42.2, -34, 3.6, 8, 8, 0, 6.2], ['ci', 'phx', null, [[-32.2, 0, 6.2]]],
      ] : [
        ['vl', -42.2, -34, 3.6, 8, 8, 0, 0], ['bx', 'hpn', -8.5, 3, 70, 4.1, { us: 1 }],
        ['blk', -32, 0, [[1.8, 1.5, 1.5, 6.2]]],
        ['ci', 'phx', null, [[30.3, 0, 5.2], [-32, 0, 6.2]]],
      ]),
      ['hd', -68, -45, 7.5], ['ulr', 14, 22, 8.1, .4],
      ['uwh', [[7.1, 6.1, 5.2, 9], [-26, 5.2, 9.6, 7]]],
    ];
  }
  add('ua_bur', 'za_tic', (s, p) => {
    roster(s, p, '阿利·伯克级导弹驱逐舰（I 型）', 620, 330, [
      '阿利·伯克|Arleigh Burke', '巴里|Barry', '约翰·保罗·琼斯|John Paul Jones',
      '柯蒂斯·威尔伯|Curtis Wilbur', '斯托特|Stout', '约翰·麦凯恩|John S. McCain',
    ], [51, 52, 53, 54, 55, 56],
    '宽舰体上集中布置四面相控阵雷达，舰中装有两座四联装“鱼叉”。后甲板可供直升机起降，早期舰没有机库。');
    burke(s, p, false);
  });
  add('ua_b2a', 'za_tic', (s, p) => {
    roster(s, p, '阿利·伯克级导弹驱逐舰（IIA 型）', 695, 350, [
      '温斯顿·丘吉尔|Winston S. Churchill', '拉森|Lassen', '霍华德|Howard',
      '巴克利|Bulkeley', '麦坎贝尔|McCampbell', '肖普|Shoup',
    ], [81, 82, 83, 84, 85, 86],
    '加长的舰艉容纳两架“海鹰”，后部垂发区也随之抬高。本型取消了甲板上的“鱼叉”发射箱，防空弹药中加入改进型“海麻雀”。');
    burke(s, p, true);
  });

  add('ua_spr', 'za_spr', (s, p) => {
    roster(s, p, '斯普鲁恩斯级驱逐舰（垂发改装）', 325, 334, [
      '斯普鲁恩斯|Spruance', '库欣|Cushing', '弗莱彻|Fletcher', '奥布莱恩|O’Brien',
    ], [963, 985, 992, 975],
    '这批老舰在舰首改装垂直发射系统，同时保留两门舰炮和双机库。最后一艘现役舰“库欣”号于 2005 年退役。');
    s.lay = s.lay.map(row => row[1] === 'asroc' ? ['vl', 41, 48, 3.6, 8, 8, 0, 2.5] : row);
    asroc(s, p, 12);
    p.t = 8300;
  });
  add('ua_per', 'za_per', (s, p) => {
    roster(s, p, '佩里级护卫舰（长舰体后期型）', 180, 210, [
      '伦茨|Rentz', '尼古拉斯|Nicholas', '范德格里夫特|Vandegrift', '埃尔罗德|Elrod', '辛普森|Simpson',
    ], [46, 47, 48, 55, 56],
    '加长的舰尾供两架“海鹰”轮流起降。这里取拆除 Mk 13 发射架后的构型，仍可依靠直升机、轻型鱼雷和舰炮护航。');
    delete s.ssm;
    delete s.sam;
    s.hu.strn[2][1] = 6;
    s.lay = s.lay.filter(row => row[0] !== 'ml' && row[1] !== 'hpn_via');
    s.lay.find(row => row[0] === 'hd')[1] = -60;
    p.t = 4200;
  });
  function usSub(s, p, virginia) {
    delete s.ssm;
    s.qt = virginia ? .70 : .82;
    s.nk.bp = [.72, .4, 2.2, 1.4];
    const z = virginia ? 21.5 : 19.6;
    s.lay = [
      ['sl', z, virginia ? 5 : 3.9, 1.25, virginia ? 4.8 : 4.6,
        { bl: virginia ? .35 : 0, ms: [[.35, 2.4, .1], [.05, 3, .09], [-.3, 1.7, .14]] }],
      ['sh', z + 6, z + 12, 1, 6, .48, { rd: 1, dn: .08 }],
    ];
    p.tp = ['u21_48', 4, 26, 420];
  }
  add('ua_los', 'za_los', (s, p) => {
    roster(s, p, '洛杉矶级攻击核潜艇（688I）', 435, 133, [
      '圣胡安|San Juan', '帕萨迪纳|Pasadena', '奥尔巴尼|Albany', '托皮卡|Topeka',
      '迈阿密|Miami', '斯克兰顿|Scranton', '亚历山德里亚|Alexandria',
    ], null, '改进型将围壳舵移到艇首，围壳前方能看到两排筒盖。海战中使用 Mk 48 重型鱼雷。');
    usSub(s, p, false);
  });
  add('ua_vrg', 'za_los', (s, p) => {
    roster(s, p, '弗吉尼亚级攻击核潜艇（第一批）', 515, 134, [
      '弗吉尼亚|Virginia', '得克萨斯|Texas', '夏威夷|Hawaii', '北卡罗来纳|North Carolina',
    ], null, '首艇于 2004 年服役。加宽的艇体和前缘与艇背平滑衔接的围壳使它区别于“洛杉矶”级。');
    usSub(s, p, true);
    Object.assign(s, { L: 114.8, B: 10.4, dr: 9.2, fb: 1.2, vs: 30, son: 2.2 });
    Object.assign(s.nk, { rv: 5.2, b0: .68, n0: 2.6, ru: 8 });
    Object.assign(p, { t: 6950, ts: 7900, ks: 30 });
  });

  // 无敌级撤除“海标枪”后的加长飞行甲板。2006 年后不再编入海鹞截击分队。
  function invincible(s, p, ark) {
    delete s.sam;
    s.cv = ark ? { d: ['gr7', 12], dp: 1 } : { f: ['sha2', 6], d: ['gr7', 6], dp: 1 };
    s.hel = ['mer', ark ? 8 : 7];
    s.lay = s.lay.filter(row => row[0] !== 'ml' && row[1] !== 'g909');
    const deck = s.lay.find(row => row[0] === 'fd')[1];
    deck.P.at(-2)[1] = 12;
    deck.P.at(-1)[1] = 8;
    deck.ob = deck.ob.slice(0, 1);
    s.lay.push(['dom', 38, -14.4, 16.1, .95, '#d4d6d0', { one: 1 }]);
    if (ark) s.lay.push(['dom', -36.5, -14.4, 11.3, 1.1, '#d4d6d0', { one: 1 }]);
    p.se = ['t1022', 't996', 't2016', 'esmu'];
  }
  add('ub_inv', 'zb_inv', (s, p) => {
    roster(s, p, '无敌级轻型航空母舰（混编）', 660, 1050, [
      '无敌|Invincible', '卓越|Illustrious',
    ], ['R05', 'R06'],
    '拆除“海标枪”后，舰首滑跃跑道旁多了一块停机区。“海鹞”负责空中巡逻，“鹞”式攻击机与“灰背隼”直升机各自出动。');
    invincible(s, p, false);
  });
  add('ub_ark', 'zb_inv', (s, p) => {
    roster(s, p, '皇家方舟号轻型航空母舰（后期）', 570, 1050, ['皇家方舟|Ark Royal'], ['R07'],
    '“海鹞”退役后，皇家方舟号的固定翼机群改由“鹞”式攻击机组成，已无专用截击机。2010 年 11 月，最后一架“鹞”飞离该舰。');
    invincible(s, p, true);
  });
  add('ub_42', 'zb_shf', (s, p) => {
    roster(s, p, '42 型导弹驱逐舰（第三批）', 285, 287, [
      '曼彻斯特|Manchester', '格洛斯特|Gloucester', '爱丁堡|Edinburgh', '约克|York',
    ], ['D95', 'D96', 'D97', 'D98'],
    '第三批加长了舰首，舰炮与双臂“海标枪”发射架之间留出更大间隔。舰桥两舷加装“密集阵”近防炮。');
    hull(s, p, 134.5, 14.9, 4.5, 6.4, 36, 5350, 30, 5.3, 1.2, 1.8);
    ukGun(s, 51);
    ukTorp(s, p, 6);
    s.lay = s.lay.filter(row => row[0] !== 'aa');
    s.lay.find(row => row[0] === 'hd')[1] = -62;
    s.lay.splice(s.lay.findIndex(row => row[1] === 'g965'), 1, ['ra', 'r1022', 10, 12.4]);
    s.lay.push(['uplt', .4, 6, 2.7, 1.4, 1.7], ['ci', 'phx', null, [[.4, 6, 2.7]]]);
    s.ciw = [['phx', 2]];
    p.se = ['t1022', 't996', 't909', 't2016', 'esmu'];
  });
  add('ub_45', 'zb_shf', (s, p) => {
    roster(s, p, '45 型导弹驱逐舰（勇敢级）', 565, 190, ['勇敢|Daring', '不屈|Dauntless'], ['D32', 'D33'],
    '高塔顶端的球形雷达罩和后方的大型搜索雷达是本级的轮廓特征。此处表现年代末试射“海毒蛇”的早期构型，尚未安装“鱼叉”。');
    hull(s, p, 145, 21.2, 6, 6.8, 48, 8000, 30, 5.8, 1.6, 1.7);
    mast(s, 9, 34);
    ukGun(s, 50);
    delete s.tta;
    delete p.tp;
    s.sam = [['ast30', 1, 48, 12]];
    s.hel = ['mer', 1];
    s.chf = 8;
    s.ecm = .95;
    s.lay = [
      ['vl', 33, 40, 2.7, 6, 8, 0, null],
      ['utw', 0, 6.8, [-26, 30, 10.2], [-25, 28, 8.3], { r: 1.4 }],
      ['utw', 6.8, 10, [2, 28, 8.3], [3, 26, 7.6], { r: 1.4 }],
      ...block(21, 10, [[8.6, 5, 5.3, 2.5, 1, 1.2], [6, 5.2, 3, 1.4]]),
      ['gma', 10, 34, [2, 16, 5.8], [7.1, 10.9, 1.85], {
        bk: 26, yd: [[21, 7], [27, 4.6]], pf: [[18.1, 5.4, 5], [33.9, 2.3, 2.3]],
      }],
      ['dom', 9, 0, 34, 2.8], ['ra', 'nav', 14, 18.2],
      ['fs', -5.6, 0, 16, 4.4, 4.8, 6.8, { tp: .73, rk: -1.8 }],
      ['dom', -13, 5.1, 7.4, 1.45], ['glr', -16, -8, 9.6, 2.5],
      ['gma', 6.8, 21, [-24.5, -15.5, 3.6], [-22, -18, 1.9], { bk: 18, pf: [[21, 3.2, 2.5]] }],
      ['ra', 'r1022', -20, 21.1], ['hg', -45, -25, 8.8, 6.8],
      ['gwh', [[-33, 7.8, 6.8, 9], [22, 7.5, 12.5, 8]]], ['hd', -70, -45.3, 8.7],
    ];
    p.se = ['sampson', 't2016', 'esmu'];
    p.mar = 10;
  });

  add('ub_22', 'zb_brd', (s, p) => {
    roster(s, p, '22 型护卫舰（第三批）', 295, 250, [
      '康沃尔|Cornwall', '坎伯兰|Cumberland', '坎贝尔敦|Campbeltown', '查塔姆|Chatham',
    ], ['F99', 'F85', 'F86', 'F87'],
    '第三批舰装回 114 毫米舰炮，并改用“鱼叉”反舰导弹。舰桥前和机库顶各设一座可转向的“海狼”发射架。');
    hull(s, p, 142.5, 14.8, 4.9, 5.7, 36, 5300, 30, 4.4, 1.2, 1.3);
    ukGun(s, 51);
    ukTorp(s, p, 6);
    mast(s, -18.8, 18);
    s.rd[0][1] = .52;
    s.ssm = [['hpn', 8, 4]];
    s.ciw = [['phx', 1]];
    s.lay = s.lay.filter(row => row[0] !== 'bx');
    s.lay.find(row => row[0] === 'hd')[1] = -67;
    s.lay.push(['bx', 'hpn', 34.7, 3.1, 70, 2, { us: 1 }],
      ['blk', .6, 2, [[1.85, 1.95, 1.95, 3.2]]], ['ci', 'phx', null, [[.6, 0, 5.2]]]);
  });
  add('ub_23', 'zb_brd', (s, p) => {
    roster(s, p, '23 型护卫舰（公爵级）', 320, 185, [
      '阿盖尔|Argyll', '兰开斯特|Lancaster', '铁公爵|Iron Duke', '蒙茅斯|Monmouth',
      '威斯敏斯特|Westminster', '诺森伯兰|Northumberland', '里士满|Richmond', '萨默塞特|Somerset',
    ], ['F231', 'F229', 'F234', 'F235', 'F237', 'F238', 'F239', 'F82'],
    '舰炮之后的 32 个垂发单元装填“海狼”。较大的机库可收容一架“灰背隼”，与舰载声呐和轻型鱼雷共同承担反潜任务。');
    hull(s, p, 128, 16.1, 5.5, 5.7, 35, 4900, 28, 4, 1, 1.4);
    mast(s, 9, 20);
    ukGun(s, 46);
    ukTorp(s, p, 4);
    s.ssm = [['hpn', 8, 4]];
    s.sam = [['vlw', 1, 32, 2]];
    s.hel = ['mer', 1];
    s.son = 1.65;
    s.ecm = .7;
    delete s.rd;
    s.lay = [
      ['vl', 33, 37, 3.3, 8, 4, 0, null], ['bx', 'hpn', 27.5, 3.2, 70, null, { us: 1 }],
      ['utw', 0, 5.5, [2, 23, 7.3], [3, 22, 6.5], { r: 1.2 }],
      ...block(17.3, 5.5, [[6.7, 5, 5, 2.4, 1, .8], [3, 1.8, 1.8, 1.5]]),
      ['ra', 'r910', 17.3, 9.4],
      ['gma', 5.5, 20, [6.2, 11.8, 2.2], [8, 10, 1], {
        bk: 13.5, pf: [[12, 2, 2.4], [20, 2, 2]], yd: [[17.2, 4.5]],
      }],
      ['ra', 'r967', 9, 20.1], ['ra', 'nav', 11.1, 12.1],
      ...block(-6, 0, [[5.5, 7, 8, 2.8]]),
      ['gf', -6.5, 0, 12.1, 3.3, 4.2, 2.8, { cap: .7, tp: .85, rk: -1.3 }],
      ['o', -4, 6.65, 3.5, .4], ['glr', 6, 13, 7, 2.8],
      ['gma', 0, 17, [-18.8, -13, 1.85], [-17.1, -15, 1], { bk: 11, yd: [[13, 4.2], [16, 3.2]] }],
      ['t3', -18, 6.4, 30, 0, 2], ['hg', -40, -19.5, 6.65, 6.1],
      ...block(-24, 6.1, [[2.2, 2.1, 2.1, 1.5]]), ['ra', 'r910', -24, 7.6],
      ['gsc', [[-31, 4.6, 6.1, .95]]], ['glr', -38, -28, 7.2, 1],
      ['gwh', [[-21, 5.8, 6.1, 8], [14, 5.8, 7.9, 8]]], ['hd', -62, -40.3, 7],
    ];
    p.se = ['t996', 't910', 't2050', 't2031', 'esmu'];
  });
  add('ub_tra', 'zb_tra', (s, p) => {
    roster(s, p, '特拉法尔加级攻击核潜艇', 390, 130, [
      '特拉法尔加|Trafalgar', '湍流|Turbulent', '不倦|Tireless', '托贝|Torbay',
      '锐利|Trenchant', '才智|Talent', '凯旋|Triumph',
    ], null, '冷战时期建造的攻击核潜艇在新世纪继续服役。五具发射管改用“旗鱼”重型鱼雷。');
    delete s.ssm;
    s.qt = .84;
    p.tp = ['b_spf', 5, 25, 420];
  });
  add('ub_ast', 'zb_tra', (s, p) => {
    roster(s, p, '机敏级攻击核潜艇（首艇）', 510, 98, ['机敏|Astute'], null,
    '首艇“机敏”号于 2010 年入役，随后继续海试。更宽的艇身、较大的围壳和六具鱼雷发射管使它有别于前代。');
    delete s.ssm;
    Object.assign(s, { L: 97, B: 11.3, dr: 10, fb: 1.3, tor: 6, vs: 30, son: 2.1, qt: .69 });
    Object.assign(s.nk, { rv: 5.65, b0: .73, n0: 2.3, ru: 7.2 });
    s.lay = [['sl', 9, 5, 1.5, 5.5, { bl: .36, ms: [[.4, 2.2, .11], [.1, 3, .1], [-.25, 2, .15]] }]];
    Object.assign(p, { t: 7000, ts: 7400, ks: 30, tp: ['b_spf', 6, 36, 420] });
  });
}
