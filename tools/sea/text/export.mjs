// 把网页版海战界面的文字导成 data/sea/text_ui.json（键 → 一句话）。只读网页版。
// 用法：node export.mjs <网页版 game/js 目录> <输出文件>
// 长文不手抄：说明和引导直接叫网页版的函数，喂给它“什么船都有”的假战场，按标题认领每一段；和新规则对不上的句子由 fix.mjs 逐句换掉，原句找不到就报错。条件（什么船在场才出现哪段）写在 sim/Sea/Ui 里
import fs from 'node:fs';
import path from 'node:path';
import { pathToFileURL } from 'node:url';
import { FIX, ADD, DROP, NAME } from './fix.mjs';

const [dir, out] = process.argv.slice(2);
if (!dir || !out) { console.error('用法：node export.mjs <网页版 game/js 目录> <输出文件>'); process.exit(2); }
const src = f => fs.readFileSync(path.join(dir, f), 'utf8');
// 从源码里切出 const 名字={...} 或 [...]，按 JS 求值
function cut(text, name, env = {}) {
  const m = new RegExp(`(?:const |,|export const )${name}=([\\[{])`).exec(text); if (!m) throw Error('网页版里没有 ' + name);
  let i = m.index + m[0].length - 1, d = 0, q = ''; const a = i;
  for (; i < text.length; i++) { const c = text[i]; if (q) { if (c === '\\') i++; else if (c === q) q = ''; } else if (c === '\'' || c === '"' || c === '`') q = c; else if ('[{('.includes(c)) d++; else if (']})'.includes(c) && --d === 0) break; }
  return new Function(...Object.keys(env), 'return ' + text.slice(a, i + 1))(...Object.values(env));
}
const bb = s => s.replace(/<b>/g, '[b]').replace(/<\/b>/g, '[/b]').replace(/<[^>]+>/g, '');
const T = {}, put = (k, v) => { if (typeof v !== 'string' || !v) throw Error('空的：' + k); if (T[k] !== undefined && T[k] !== v) throw Error('重复：' + k); T[k] = bb(v); };

const ui = src('nv_ui.js'), SHOTS = cut(src('nv_sim.js'), 'SHOTS');
for (const n of ['ACT', 'FL', 'OFL', 'AL', 'ML']) for (const [k, v] of Object.entries(cut(ui, n))) put(`${n}.${k}`, v);
for (const n of ['SL', 'SM']) for (const [k, v] of Object.entries(cut(ui, n))) put(`${n}.${k === 'undefined' ? 'auto' : k}`, v);
put('HL.auto', '自动'); for (const [k, v] of Object.entries(SHOTS)) put('HL.' + k, v.name);
for (const [k, t] of cut(ui, 'ORD')) put('ORD.' + k, t); for (const [k, t] of cut(src('nv_wui.js'), 'WB')) put('WB.' + k, t);
cut(ui, 'TUT').forEach((q, i) => put(`TUT.${i}`, q.t[0]));
for (const [k, v] of Object.entries(cut(src('nv_maps0.js'), 'NOFLEET'))) put('NOFLEET.' + k, v);
for (const [k, v] of Object.entries(cut(src('nv_maps0.js'), 'HOME0'))) put('HOME.' + k, v);
{ const s = src('nv_set.js'), m = /HOME=\{\.\.\.HOME0,([^}]*)\}/.exec(s); for (const [k, v] of Object.entries(new Function(`return {${m[1]}}`)())) put('HOME.' + k, v); }
for (const [k, v] of Object.entries(cut(src('nv_wing.js'), 'NOPE'))) put('NOPE.' + k, v);
for (const [k, v] of Object.entries(cut(src('nv_scen.js'), 'FORM'))) for (const f of ['name', 'tip', 'old']) if (v[f]) put(`FORM.${k}.${f}`, v[f]);

// ---- 说明和引导 ----
globalThis.matchMedia = () => ({ matches: false });
const { HOW, TUTS } = await import(pathToFileURL(path.join(dir, 'nv_txt.js')).href);
const K = { prop: 'oar', L: 40, crew: 100, mar: 40, bat: [], g: 1, ram: 1, fsh: 1, crv: 1, ho: 1, tor: 4, tb: 1, dd: 1, sub: 1, mas: 1, cv: {}, aaf: [1, 1, 1], ar: { b: 400 }, ssm: [['x', 1]], sam: [['x', 1, 1, 1]], ciw: [['x', 1]], chf: 1, hel: ['x', 1], roc: 1, rkt: [1] };
const ship = (c, side = 0) => ({ c: { ...K, ...c }, side, arch: 2, bat: [1], mt: [{ G: { pt: 'jet', old: 1 } }] });
const all = side => [ship({}, side), ship({ L: 12, bat: undefined }, side), ship({ prop: 'sail', ram: 0 }, side), ship({ prop: 'steam' }, side)];
const era = { old: [{ eff: '{eff}', near: '{near}' }, 1], gun: [{ eff: '{eff}', near: '{near}' }], ww: [{ ww: 1, nb: 1, eff: '{eff}', near: '{near}' }], w2: [{ ww: 1, w2: 1, nb: 1, eff: '{eff}', near: '{near}' }], c6: [{ ww: 1, nb: 1, cw: 6, eff: '{eff}', near: '{near}' }], c8: [{ ww: 1, nb: 1, cw: 8, eff: '{eff}', near: '{near}' }] };
const paras = h => [...h.matchAll(/<p[^>]*>(.*?)<\/p>/gs)].map(m => m[1]);
const have = {}; // 键 → 哪几个年代写着同一段
for (const [e, [E, old]] of Object.entries(era)) {
  // gun 这一档分两回叫：有装甲的场合不写接舷那段
  let last = ''; const runs = e === 'gun' ? [all(0), all(0).map(s => ({ ...s, c: { ...s.c, ar: 0 } }))] : [all(0)], seen = new Set();
  for (const ships of runs) for (const p of paras(HOW({}, 0, { ships, E, old }))) {
    if (seen.has(p)) continue; seen.add(p); const m = /^<b>(.*?)<\/b>/.exec(p); if (!m) { if (/快一倍/.test(p)) continue; if (!last) throw Error('没有标题的一段：' + p); have[last][e] += '\n' + p; continue; } // 没有标题的接在前一段后面
    const t = m[1].replace('：', ''), k = `how.${t}`; const h = have[k] ??= {}, x = p.slice(m[0].length); h[e] = h[e] && h[e] !== x ? h[e] + '\n' + x : x; last = k;
  }
}
for (const [k, v] of Object.entries(have)) { const vs = [...new Set(Object.values(v))]; if (vs.length === 1) put(k, vs[0]); else for (const x of vs) put(`${k}.${Object.keys(v).filter(e => v[e] === x)[0]}`, x); }
const seenT = new Map();
for (const [e, [E, old]] of Object.entries(era)) for (const s2 of [0, 1]) { // s2：我方没有防空导弹、没有大桨船时的另一种说法
  const mine = all(0).map(s => s2 ? { ...s, c: { ...s.c, sam: 0, L: Math.max(s.c.L, 30), ar: undefined } } : s);
  for (const q of TUTS({}, 0, { E, old, ships: [...mine, ...all(1)] })) if (!seenT.has(q.t[0])) seenT.set(q.t[0], 1);
}
[...seenT.keys()].forEach((t, i) => { if (i >= NAME.length) throw Error('引导多了一句：' + t); if (NAME[i]) put('tut.' + NAME[i], t); });

// ---- 特拉法加各舰当年的下场：战报里“史实”那一栏 ----
const { TRAF } = await import(pathToFileURL(path.join(dir, 'nv_data.js')).href);
for (const s of TRAF.ships()) if (s.fate) put(`fate.${s.side === 1 ? 'gb' : 'fr'}.${s.zh}`, s.fate);

// ---- 和新规则对不上的句子 ----
for (const k of DROP) { if (!(k in T)) throw Error('要去掉的没找到：' + k); delete T[k]; }
for (const [k, a, b] of FIX) { if (!(k in T)) throw Error('要改的没找到：' + k); if (!T[k].includes(a)) throw Error(`${k} 里没有这句：${a}\n现在是：${T[k]}`); T[k] = T[k].replace(a, b); }
for (const [k, v] of Object.entries(ADD)) { if (k in T) throw Error('已经有了：' + k); T[k] = v; }
for (const [k, v] of Object.entries(T)) if (process.argv[4] !== 'raw' && /快一倍|三倍|九十秒|触屏|单指|<|undefined|NaN/.test(v)) throw Error(`${k} 里还有不该有的话：${v}`);
fs.writeFileSync(out, JSON.stringify(T, null, 1).replace(/\r/g, '') + '\n');
console.log(`写了 ${Object.keys(T).length} 条到 ${out}`);
