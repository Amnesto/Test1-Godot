import fs from 'node:fs';
import { gen } from './load.mjs';
const { ALL, arms, unit } = await gen('nv_fleet'), { HULL } = await gen('nv_hull');
const { groups, GUN } = await gen('nv_guns'), { PAINT } = await gen('nv_data');
const raw = f => fs.readFileSync(f, 'utf8').replaceAll('\r\n', '\n'), json = JSON.stringify, read = f => JSON.parse(raw(f));
const data = 'data/sea/', path = f => 'phys/sea/' + f + '.json';
export async function generate({era, cw, sep, rad, nations, fleets, maps, equipment, dir, append = false}) {
  const db = read(data + 'db.json'), charts = read(data + 'maps.json'), text = read(data + 'text.json');
  const phys = Object.fromEntries(['ship','air','missile','sensor','torp','gun'].map(k => [k, read(path(k))]));
  if (append) cw = db.EV[era].cw;
  else {
    if (!db.order.includes(era)) db.order.push(era);
    db.SEP[era] = sep; db.RAD[era] = rad;
    db.EV[era] = { ...db.EV.c8, cw, see: sep };
    db.POOL[era] = {};
  }
  for (const [nat, [base, name, flag, desc]] of Object.entries(nations)) {
    db.NAT[nat] = { ...db.NAT[base], name };
    db.ENS[nat] = flag; db.LIST[nat] = [];
    text['nat.' + nat + '.' + era] = desc;
  }
  const additions = append ? {} : { people: { [era]: { ...read(path('people')).c8, src: '假想遭遇战，沿用冷战后期的士气及脱离战斗规则。' } } };
  function put(type, key, base, patch) {
    const rows = phys[type].rows;
    if (!rows[base]) throw Error(type + '/' + base);
    const row = { ...structuredClone(rows[base]), ...patch };
    delete row.ok;
    if (type === 'gun') GUN[key] = { ...(GUN[base] ?? GUN.Xb40), n: row.name, cal: row.cal, len: row.len };
    (additions[type] ??= {})[key] = rows[key] = row;
  }
  equipment(put);

  function kit(s, p) {
    const summary = [], list = (field, type, label, idx, quant) => {
      for (const a of field || []) {
        const entry = phys[type].rows[a[0]];
        if (!entry) throw Error(s.name + ' ' + type + '/' + a[0]);
        summary.push(label + entry.name + ' ' + a[idx] + quant);
      }
    };
    list(s.ssm, 'missile', '反舰：', 1, ' 枚');
    list(s.sam, 'missile', '舰空：', 2, ' 枚');
    list([s.cv?.f, s.cv?.d, s.cv?.t, s.hel].filter(Boolean), 'air', '', 1, ' 架');
    if (p.tp) summary.push(phys.torp.rows[p.tp[0]].name + ' ' + p.tp[2] + ' 枚');
    if (s.roc) summary.push('反潜火箭 ' + s.roc[1] + ' 枚');
    if (s.ciw?.length) summary.push('近防炮 ' + s.ciw.reduce((a,c) => a + c[1], 0) + ' 座');
    if (s.chf) summary.push('箔条干扰弹');
    return summary.length ? summary.join('。') + '。' : '';
  }
  // 与 nv_fleet 的旧式防空火力栏同口径，实际作战使用各个炮座和导弹。
  function aa(s) {
    const dp = {Xu54:2.2,Xu45:1.9,Xu3:1.3,Xb45:1.3,Xb8:1.7,Xr13:.5,Xr13a:1.9,Xr10:1.7,Xr10s:.8,Xr76:1.2,Xr76a:1.5,Xr15:.1,Xc13:.4,Xc10:.35,Xc10s:.5};
    const mg = {Xu76:3.6,Xr57:2.2,Xr57q:2.6,Xr57d:2.4,Xc57:1.4,Xb40:1.6,Xr45:.8,Xr30:1.2,Xc37:.5,Xr25:.35,Xc25:.35,Xv14:.15};
    Object.assign(dp, {Xf10:1.7,Xf127:1.3});
    Object.assign(mg, {Xf57:2.2,Xi20:.25});
    const sum = m => (s.mt || []).reduce((v, g) => v + (m[g.g] || 0) * g.n * g.p.length * ((g.m ?? (g.p[0][1] > 0)) ? 2 : 1), 0);
    let medium = sum(mg), light = 0;
    for (const [t, q,, mounts, o] of s.lay || []) if (t === 'aa') for (const p of mounts) {
      const n = p[1] && !o?.one ? 2 : 1;
      if ([8,4,2].includes(q)) medium += n * ({8:3.2,4:4,2:1.6})[q];
      else light += n * (q === 3 ? 1.5 : 1);
    }
    return [sum(dp), medium, light];
  }

  const keys = [];
  function add(id, base, fn) {
    const nat = id.slice(0,2), s = structuredClone(db.SHIP[base]), p = structuredClone(phys.ship.rows[base]);
    if (!s || !p || !nations[nat] || keys.includes(id) || db.SHIP[id] && !db.SHIP[id].eras.includes(era)) throw Error(id);
    Object.assign(s, { nats: [nat], eras: [era], cw });
    fn(s, p);
    text['ship.' + id] = s.tip; delete s.tip;
    s.max = s.pack || s.nmfL ? 99 : s.nm?.length || 99;
    s.hp = Math.round(s.L * s.B * (s.hk || .62 + .2 * (s.d || 1)));
    s.aaf = aa(s);
    const c = ALL[id] = { ...s, key: id };
    HULL[id] = s.hu ?? HULL[base]; c.mg = groups(c);
    s.g = c.g = c.mg.reduce((a, g) => a + g.nb, 0);
    s.chk = {groups: c.mg.length, barrels: s.g};
    s.unit = unit(id);
    s.kitT = kit(s, p); s.armsT = arms(c, nations[nat][0]) || '';
    if (s.mt?.some(m => m.g === 'Xr13a' && m.n === 1)) s.armsT = s.armsT.replace('AK-130 双联 130 毫米自动炮', '130 毫米单管舰炮');
    db.SHIP[id] = s; db.LIST[nat].push(id);
    additions.ship ??= {};
    // 舰型脚本可能刻意去掉原型的鱼雷、声呐或航空设施。
    additions.ship[id] = phys.ship.rows[id] = p;
    keys.push(id);
  }
  for (const register of fleets) register({ db, phys, add });
  for (const nat of Object.keys(nations)) {
    db.POOL[era][nat] = db.LIST[nat].sort((a,b) => db.SHIP[b].unit - db.SHIP[a].unit);
  }
  maps({db, charts});
  for (const m of charts[era]) if (m.tip != null) text['map.' + era + '.' + m.i] = m.tip;
  const pairs = o => Object.entries(o).map(([k,v]) => json(k) + ':' + json(v)).join(',\n');
  const files = {};
  files[data + 'db.json'] = '{\n' + Object.entries(db).map(([k, v]) => json(k) + ':' +
    (['SHIP','NAT','EV','web'].includes(k) ? '{\n' + pairs(v) + '\n}' : json(v))).join(',\n') + '\n}\n';
  files[data + 'maps.json'] = '{\n' + Object.entries(charts).map(([e, ms]) => json(e) + ':[\n' + ms.map(x=>json(x)).join(',\n') + '\n]').join(',\n') + '\n}\n';
  files[data + 'text.json'] = '{\n' + pairs(text) + '\n}\n';
  const ui = data + 'text_ui.json';
  const home = 'HOME.' + era;
  if (!append) {
    const oldUI = raw(ui).split('\n').filter(line => !line.startsWith(' ' + json(home) + ':'));
    const index = oldUI.findIndex(line => line.startsWith(' "HOME.' + (era === 'm0' ? 'c8' : 'm0') + '":'));
    if (index < 0) throw Error('缺少上一年代的海图');
    oldUI.splice(index + 1, 0, ' ' + json(home) + ': ' + json(charts[era][0].n) + ',');
    files[ui] = oldUI.join('\n');
  }
  // 保持原始表里人工对齐的数字和空行，只更新追加的行。
  for (const [type, rows] of Object.entries(additions)) {
    const f = path(type), tail = type === 'people' ? '\n}\n' : '\n}\n}\n';
    let doc = raw(f).trimEnd() + '\n';
    if (!doc.endsWith(tail)) throw Error(f + ' 格式');
    const old = doc.slice(0, -tail.length).split('\n').filter(line => !Object.hasOwn(rows, /^"([^"]+)":/.exec(line)?.[1]));
    files[f] = old.join('\n').replace(/,$/, '') + ',\n' + Object.entries(rows).map(([k,v]) => json(k)+': '+json(v)).join(',\n') + tail;
  }
  for (const doc of Object.values(files)) JSON.parse(doc);
  if (!append && JSON.parse(files[ui])[home] !== charts[era][0].n) throw Error('海图默认值');
  for (const [f,doc] of Object.entries(files)) if (doc !== raw(f)) fs.writeFileSync(f,doc);
  console.log(era, keys.length, '型舰，', charts[era].length, '张海图');

  if (dir) {
    const { dump } = await import('./ship.mjs');
    for (const id of keys) {
      if (process.argv.length > 3 && !process.argv.slice(3).includes(id)) continue;
      try { dump(id, dir + '/' + id + '.raw'); }
      catch (e) { console.error(id); throw e; }
    }
    fs.writeFileSync(dir + '/paint.json', json(PAINT));
  }
}
