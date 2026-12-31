// 在仓库根运行 node tools/sea/m0/build.mjs shots/inspect/naval00/raw
// 指定输出目录才会生成供 SeaHullBake 使用的中间文件。原有舰型和 web 基准保持不变。
import fs from 'node:fs';
import { gen } from '../bake/load.mjs';
import { west } from './west.mjs';
import { east } from './east.mjs';
import { maps } from './maps.mjs';
import { equipment } from './equipment.mjs';

const { ALL, arms, unit } = await gen('nv_fleet'), { HULL } = await gen('nv_hull');
const { groups } = await gen('nv_guns'), { PAINT } = await gen('nv_data');
const raw = f => fs.readFileSync(f, 'utf8').replaceAll('\r\n', '\n'), json = JSON.stringify, read = f => JSON.parse(raw(f));
const data = 'data/sea/', path = f => 'phys/sea/' + f + '.json';
const db = read(data + 'db.json'), charts = read(data + 'maps.json'), text = read(data + 'text.json');
const phys = Object.fromEntries(['ship','air','missile','sensor','torp'].map(k => [k, read(path(k))]));
const nations = {
  ua: ['za', '美国', 'us50', '大型航母的舰载机分担拦截、反舰和轰炸。巡洋舰与驱逐舰提供区域防空，潜艇可在外围单独行动。'],
  ub: ['zb', '英国', 'gbE', '轻型航母可搭载短距起降战机和反潜直升机。后期的舰队依靠新锐驱逐舰承担远程防空。'],
  ur: ['zr', '俄罗斯', 'ruE', '大型巡洋舰与巡航导弹潜艇携带重型反舰导弹。苏-33 可争夺制空权，航母本身也能对海齐射。'],
  uc: ['zc', '中国', 'cnP', '新一代驱逐舰首次提供区域防空。近海有导弹艇与常规潜艇可用，远海需要靠舰载直升机搜索。'],
};
if (!db.order.includes('m0')) db.order.push('m0');
db.SEP.m0 = 48000; db.RAD.m0 = 56000;
db.EV.m0 = { ...db.EV.c8, cw: 10, see: 48000 };
db.POOL.m0 = {};
for (const [nat, [base, name, flag, desc]] of Object.entries(nations)) {
  db.NAT[nat] = { ...db.NAT[base], name };
  db.ENS[nat] = flag; db.LIST[nat] = [];
  text['nat.' + nat + '.m0'] = desc;
}
const additions = { people: { m0: { ...read(path('people')).c8, src: '假想遭遇战，沿用冷战后期的士气及脱离战斗规则。' } } };
function put(type, key, base, patch) {
  const rows = phys[type].rows;
  if (!rows[base]) throw Error(type + '/' + base);
  const row = { ...structuredClone(rows[base]), ...patch };
  delete row.ok;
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
  if (!s || !p || !nations[nat] || keys.includes(id) || db.SHIP[id] && !db.SHIP[id].eras.includes('m0')) throw Error(id);
  Object.assign(s, { nats: [nat], eras: ['m0'], cw: 10 });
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
  db.SHIP[id] = s; db.LIST[nat].push(id);
  additions.ship ??= {};
  // 舰型脚本可能刻意去掉原型的鱼雷、声呐或航空设施。
  additions.ship[id] = phys.ship.rows[id] = p;
  keys.push(id);
}
west({ db, phys, add }); east({ db, phys, add });
for (const nat of Object.keys(nations)) {
  db.POOL.m0[nat] = db.LIST[nat].sort((a,b) => db.SHIP[b].unit - db.SHIP[a].unit);
}
maps({db, charts});
for (const m of charts.m0) text['map.m0.' + m.i] = m.tip;
const pairs = o => Object.entries(o).map(([k,v]) => json(k) + ':' + json(v)).join(',\n');
const files = {};
files[data + 'db.json'] = '{\n' + Object.entries(db).map(([k, v]) => json(k) + ':' +
  (['SHIP','NAT','EV','web'].includes(k) ? '{\n' + pairs(v) + '\n}' : json(v))).join(',\n') + '\n}\n';
files[data + 'maps.json'] = '{\n' + Object.entries(charts).map(([e, ms]) => json(e) + ':[\n' + ms.map(x=>json(x)).join(',\n') + '\n]').join(',\n') + '\n}\n';
files[data + 'text.json'] = '{\n' + pairs(text) + '\n}\n';
const ui = data + 'text_ui.json';
files[ui] = raw(ui).replace(/^ "HOME.m0": .*\n/m,'').replace(/( "HOME.c8": [^\n]+\n)/,'$1 "HOME.m0": "西太平洋",\n');
// 保持原始表里人工对齐的数字和空行，只更新追加的行。
for (const [type, rows] of Object.entries(additions)) {
  const f = path(type), tail = type === 'people' ? '\n}\n' : '\n}\n}\n';
  let doc = raw(f).trimEnd() + '\n';
  if (!doc.endsWith(tail)) throw Error(f + ' 格式');
  const old = doc.slice(0, -tail.length).split('\n').filter(line => !Object.hasOwn(rows, /^"([^"]+)":/.exec(line)?.[1]));
  files[f] = old.join('\n').replace(/,$/, '') + ',\n' + Object.entries(rows).map(([k,v]) => json(k)+': '+json(v)).join(',\n') + tail;
}
for (const doc of Object.values(files)) JSON.parse(doc);
if (JSON.parse(files[ui])['HOME.m0'] !== charts.m0[0].n) throw Error('海图默认值');
for (const [f,doc] of Object.entries(files)) if (doc !== raw(f)) fs.writeFileSync(f,doc);
console.log('m0', keys.length, '型舰，', charts.m0.length, '张海图');
const dir = process.argv[2];
if (dir) {
  const { dump } = await import('../bake/ship.mjs');
  for (const id of keys) {
    try { dump(id, dir + '/' + id + '.raw'); }
    catch (e) { console.error(id); throw e; }
  }
  fs.writeFileSync(dir + '/paint.json', json(PAINT));
}
