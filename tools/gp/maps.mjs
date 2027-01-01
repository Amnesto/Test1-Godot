// 本机地图烘焙。只读原地图生成器，在内存中移除渲染部分，保留房屋几何、地形和小地图计算。
// node tools/gp/maps.mjs <原游戏 js 目录> <本机 _land.js> <临时输出目录>
import fs from 'node:fs';
import path from 'node:path';
import {registerHooks} from 'node:module';
const [web, helper, out] = process.argv.slice(2);
if (!out || !helper || !web) throw Error('请指定原游戏 js 目录、本机 _land.js 和临时输出目录');
const read = f => fs.readFileSync(f, 'utf8');
const {maps, fame} = JSON.parse(read(new URL('./maps.json', import.meta.url)));
const names = Object.keys(maps);
const target = path.resolve(out, 'land');
if (names.length !== 6 || names.some((name, i) => name !== fame[i].mapId)) throw Error('地图与名仗次序不符');
fs.mkdirSync(target, {recursive:true});

// 只加载地图需要的本地模块。_land 里发送给网页服务器的数据改为直接写入临时目录。
registerHooks({
  resolve(id, ctx, next) {
    if (ctx.parentURL?.startsWith('gp:') && /^\.\/\w+\.js$/.test(id))
      return {url:'gp:' + id.slice(2), shortCircuit:true};
    return next(id, ctx);
  },
  load(url, ctx, next) {
    if (!url.startsWith('gp:')) return next(url, ctx);
    const name = url.slice(3);
    let source = read(name === '_land.js' ? helper : path.join(web, name));
    if (name === 'house.js') {
      const end = source.indexOf('export const mats=');
      if (end < 0 || !source.includes('export {fire,LMK}')) throw Error('房屋模块版本不符');
      source = source.slice(0, end).replace(/import [^;]+from '(three|\.\/gfx\.js|\.\/terra\.js)';/g, '') + '\nexport {fire,LMK};';
    } else if (name === '_land.js') {
      // Godot 的 PLAN 可直接读取 RGBA，不需要浏览器画布或第三方图像库。
      source = source.replace(/const p=plan\(W,496\),cv=.*/, 'ch.PLAN=plan(W,496);')
        .replace(/export const put=async.*/, 'export const put=globalThis.writeMap;');
      if (source.includes('OffscreenCanvas') || source.includes('fetch(')) throw Error('地图导出器版本不符');
    }
    return {format:'module', source, shortCircuit:true};
  }
});
globalThis.writeMap = async (name, blob) => {
  if (!/^land\/m13[1-6]\.bin$/.test(name)) throw Error('地图编号错误 ' + name);
  fs.writeFileSync(path.join(target,path.basename(name)), new Uint8Array(await blob.arrayBuffer()));
};
const {LMAP} = await import('gp:maps0.js');
const {bake} = await import('gp:_land.js');
Object.assign(LMAP, maps);
for (const [i,name] of names.entries()) {
  const n = 131+i, result = await bake(name, n);
  console.log('m'+n, name, '房屋', result.hs, '树', result.T, '近景三角形', result.i0, '远景三角形', result.i1);
  if (!result.i0 || !result.i1) throw Error('缺少地物 ' + name);
}
