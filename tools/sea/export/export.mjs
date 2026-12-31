// 海战资料导出：网页版的船型、国家、海图 → data/sea/db.json maps.json text.json。
// 用法（PowerShell，只在这一次调用里设环境变量）：
//   $env:ELECTRON_RUN_AS_NODE='1'; & "$env:LOCALAPPDATA\Programs\Microsoft VS Code\Code.exe" tools\sea\export\export.mjs data\sea | Out-String; Remove-Item Env:ELECTRON_RUN_AS_NODE
// 只读网页版；真实的炮、弹、甲、排水量不在这里，在 phys/sea/*.json。网页版的武器表（web）只留着对账
import { readFileSync, writeFileSync, mkdirSync } from 'node:fs';
import { imp } from './web.mjs';
const [F, N, G, A, D, U, L, S, P, H, M0] = await Promise.all(['nv_fleet', 'nv_nat', 'nv_guns', 'nv_arm7', 'nv_data', 'nv_num', 'data', 'nv_scen', 'nv_air', 'hours', 'nv_maps0'].map(imp));
const out = process.argv[2] || 'data/sea'; mkdirSync(out, { recursive: true });
const notes = [], NAMES = 56;
const clean = (v, p, up = []) => {
  if (typeof v === 'function') { notes.push('函数 ' + p); return undefined; }
  if (typeof v === 'number') { if (!Number.isFinite(v)) { notes.push('不是数 ' + p); return null; } return v === 0 ? 0 : +v.toPrecision(12); }
  if (v === null || typeof v !== 'object') return v;
  if (up.includes(v)) { notes.push('循环 ' + p); return null; }
  const u = [...up, v];
  if (v instanceof Map || v instanceof Set) { notes.push('集合 ' + p); return [...v].map((x, i) => clean(x, p + i, u)); }
  if (ArrayBuffer.isView(v)) return Array.from(v);
  if (Array.isArray(v)) return Array.from(v, (x, i) => { const q = clean(x, p + '[' + i + ']', u); return q === undefined ? null : q; });
  const o = {}; for (const k of Object.keys(v)) { const q = clean(v[k], p + '.' + k, u); if (q !== undefined) o[k] = q; } return o;
};
// ---------- 船型 ----------
const SKIP = new Set(['mg', 'th_', 'en', 'en0', 'key', 'nmf', 't']);
const natOf = {}; for (const n in F.LIST) for (const k of F.LIST[n]) (natOf[k] ??= []).push(n);
const eras = Object.keys(N.EV), pools = {}; for (const e of eras) pools[e] = Object.fromEntries(L.nats(e).map(n => [n, F.pool(n, e)]).filter(q => q[1].length));
const erOf = {}; for (const e of eras) for (const n in pools[e]) for (const k of pools[e][n]) { const s = erOf[k] ??= []; if (!s.includes(e)) s.push(e); }
const SHIP = {}, text = {};
for (const k in F.ALL) {
  const c = F.ALL[k], o = { nats: natOf[k] || [], eras: erOf[k] || (natOf[k] ? [] : ['nap']) };
  for (const q of Object.keys(c)) if (!SKIP.has(q)) { const x = clean(c[q], k + '.' + q); if (x !== undefined) o[q] = x; }
  if (typeof c.nmf === 'function') o.nmfL = Array.from({ length: NAMES }, (_, i) => c.nmf(i));
  if (c.cost != null) o.unit = F.unit(k);
  o.chk = { groups: c.mg.length, barrels: c.mg.reduce((a, g) => a + g.nb, 0) };
  if (natOf[k]) { const s = F.arms(c, natOf[k][0]); if (s) o.armsT = s; }
  if (c.cw) { o.kitT = A.kit(c); o.num = (c.nm || []).map(z => U.numOf({ c, cls: k, zh: z.split('|')[0] })); }
  SHIP[k] = o; if (c.t) text['ship.' + k] = c.t;
}
const TR = { ...clean(D.TRAF, 'TRAF'), ships: clean(D.TRAF.ships(), 'ships') };
const SEP = {}, RAD = {}; // 没有导出的常数，照 nv_scen.js 抄（docs/spec/naval/data.md 5.2）
eras.forEach(() => 0); const O = ['bz', 'ia', 'gp', 'rr', 're', 'em', 'hm', 'lm', 'dis', 'tyw', 'syw', 'nap', 'in', 'bx', 'ww', 'w2', 'c6', 'c8'];
[1000, 1000, 1100, 1100, 1100, 1100, 1150, 1200, 1500, 1900, 2200, 2300, 2700, 6200, 11000, 14000, 22000, 27000].forEach((v, i) => SEP[O[i]] = v); [2900, 2900, 3000, 3000, 3000, 3000, 3100, 3200, 3300, 3900, 4500, 4700, 5000, 9000, 17000, 20000, 30000, 36000].forEach((v, i) => RAD[O[i]] = v);
const db = { ver: 1, src: '网页版 nv_fleet.js 等合成以后的总表，tools/sea/export/export.mjs 导出；web 是网页版的武器表，只用来对账', order: O, SHIP, LIST: F.LIST, POOL: pools, ENS: F.ENS, PRE: { ...clean(F.PRE, 'PRE'), ww: { bal: [.56, .18, .10, .16], big: [.84, .06, .02, .08], lite: [.18, .30, .22, .30] }, w2: { bal: [.62, .20, .06, .12], big: [.86, .07, .01, .06], lite: [.14, .42, .16, .28] }, cw: { bal: [.50, .26, .12, .12], big: [.80, .13, .03, .04], lite: [.12, .40, .24, .24] } }, MAXU: F.MAXU, MAXN: F.MAXN, SEP, RAD,
  NAT: clean(N.NAT, 'NAT'), EV: clean(N.EV, 'EV'), PAINT: clean(D.PAINT, 'PAINT'), TRAF: TR, NOFLEET: clean(M0.NOFLEET, 'NOFLEET'),
  web: { GUN: clean(G.GUN, 'GUN'), SSM: clean(A.SSM, 'SSM'), SAM: clean(A.SAM, 'SAM'), CIW: clean(A.CIW, 'CIW'), ROC: clean(A.ROC, 'ROC'), RKT: clean(A.RKT, 'RKT'), HEL: clean(A.HEL, 'HEL'), AC: clean(P.AC, 'AC') } };
// ---------- 海图 ----------
const wxK = { sun: 1, clear: .95, dull: .8, mist: .5 }, DAY = { sun: 26000, clear: 24000, dull: 16000, mist: 6000 }; // 白天能看多远：按天气的典型值（估：气象能见度）
// 任意年代都能用的几张开阔海面：没有陆地，水深足够所有的船和潜艇。跨年代对战默认用第一张（SeaDb.Maps[0]）
const OPEN = [
  { n: '开阔海面', base: 400, w: [300, 14], s: [1.2, 65, 285], ax: 90, T: 11, wx: 'clear', bio: 'north', tip: '没有陆地，水够深，中等风浪。哪个年代的船都能打，帆船有风，潜艇有地方躲。' },
  { n: '信风洋面', base: 4200, w: [70, 19], s: [2, 95, 75], ax: 90, T: 10, wx: 'sun', bio: 'trop', oc: 1, tip: '深蓝的大洋，稳定的信风，晴天，能看到地平线。小艇来不了这里。' },
  { n: '大风浪', base: 1500, w: [255, 34], s: [5, 165, 250], ax: 90, T: 13, wx: 'dull', bio: 'north', oc: 1, tip: '七到八级风，五米涌浪。低处的炮门打不开，桨船开不动，小船光顾着保命。' },
  { n: '无风海面', base: 150, w: [180, 3], s: [0.2, 30, 180], ax: 90, T: 9, wx: 'sun', bio: 'med', tip: '几乎没有风。帆船动不了，桨船和有机器的船说了算。' },
  { n: '薄雾', base: 120, w: [40, 7], s: [0.5, 45, 30], ax: 90, T: 8, wx: 'mist', vis: 5000, bio: 'north', tip: '白天只看得见五公里。没有雷达的船要靠近了才发现对方。' }
];
const maps = {}; let nm = 0; maps.open = OPEN.map((m, i) => { const { tip, ...o } = m; text[`map.open.${i}`] = tip; return { ...o, nat: ['', ''], at: 'noon', i }; });
for (const e of O) (S.MAPS[e] || []).forEach((m, i) => {
  const o = clean(m, e + '.' + m.n), t = H.when(m.n); o.at = t; o.i = i;
  // 网页版写在图上的 vis：夜战图写的是当晚能看多远，换算回同样天气的白天；白天的图（霾、雾、雨幕）原样留着
  if (m.vis != null) { const night = t === 'night' || m.T != null && (m.T < 5 || m.T > 20); o.visWeb = m.vis; if (night) { const wx = m.wx || 'clear', n = (['w2', 'c6', 'c8'].includes(e) ? 11000 : e === 'ww' ? 5200 : e === 'bx' ? 2700 : 1700) * (wxK[wx] || 1); o.vis = Math.round(DAY[wx] * Math.min(1.15, m.vis / n) / 100) * 100; } }
  o.tip = undefined; (maps[e] ??= []).push(o); if (m.tip) text[`map.${e}.${i}`] = m.tip; nm++;
});
// 国家的说明是给这一版新写的（nat.json），网页版没有
for (const [k, v] of Object.entries(JSON.parse(readFileSync(new URL('./nat.json', import.meta.url), 'utf8')))) { const [, n, e] = k.split('.'); if (!pools[e]?.[n]) notes.push('多余的国家说明 ' + k); text[k] = v; }
for (const e of O) for (const n in pools[e]) if (!text[`nat.${n}.${e}`]) notes.push('缺国家说明 ' + n + ' ' + e);
// ---------- 对账 ----------
const len = o => Object.keys(o).length, want = { SHIP: 578, NAT: 98, ENS: 96, PAINT: 13 }; for (const k in want) if (len(db[k]) !== want[k]) notes.push(`数量不对 ${k} ${len(db[k])} 应为 ${want[k]}`); if (len(db.web.GUN) !== 259) notes.push('GUN'); if (nm !== 101) notes.push('海图 ' + nm);
const sum = O.reduce((a, e) => a + Object.values(pools[e]).reduce((b, q) => b + q.length, 0), 0); if (TR.ships.length !== 69) notes.push('TRAF');
const put = (f, o) => { const s = JSON.stringify(o); writeFileSync(out + '/' + f, s + '\n'); console.log(f, (s.length / 1024 | 0) + ' KB'); };
// 每条船一行，改动看得清
const lines = o => { const r = []; for (const k in o) r.push(JSON.stringify(k) + ':' + (['SHIP', 'NAT', 'EV', 'web'].includes(k) ? '{\n' + Object.entries(o[k]).map(([a, b]) => JSON.stringify(a) + ':' + JSON.stringify(b)).join(',\n') + '\n}' : JSON.stringify(o[k]))); return '{\n' + r.join(',\n') + '\n}\n'; };
writeFileSync(out + '/db.json', lines(db)); console.log('db.json', (lines(db).length / 1024 | 0) + ' KB');
writeFileSync(out + '/maps.json', '{\n' + ['open', ...O].map(e => JSON.stringify(e) + ':[\n' + maps[e].map(m => JSON.stringify(m)).join(',\n') + '\n]').join(',\n') + '\n}\n');
const tl = Object.entries(text); console.log('可选', sum, '海图', nm, '文字', tl.length, '提醒', notes);
if (process.argv[3] !== 'notext') writeFileSync(out + '/text.json', '{\n' + tl.map(([k, v]) => JSON.stringify(k) + ':' + JSON.stringify(v)).join(',\n') + '\n}\n');
