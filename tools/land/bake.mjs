// 共用离线地形导出器。原游戏资源只读，临时文件只写入 out/land。
import fs from 'node:fs';
import path from 'node:path';
import {registerHooks} from 'node:module';

export async function bakeMaps(web, helper, out, first, maps, prepare) {
  if (!out || !helper || !web) throw Error('请指定原游戏 js 目录、本机 _land.js 和临时输出目录');
  const read = f => fs.readFileSync(f, 'utf8');
  const target = path.resolve(out, 'land');
  const names = Object.keys(maps);
  const valid = new Set(names.map((_,i) => 'land/m' + String(first+i).padStart(3,'0') + '.bin'));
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
    if (!valid.has(name)) throw Error('地图编号错误 ' + name);
    fs.writeFileSync(path.join(target,path.basename(name)), new Uint8Array(await blob.arrayBuffer()));
  };
  const {LMAP} = await import('gp:maps0.js');
  const {bake} = await import('gp:_land.js');
  if (prepare) await prepare(await import('gp:land.js'),await import('gp:sim.js'));
  Object.assign(LMAP, maps);
  for (const [i,name] of names.entries()) {
    const n = first+i, result = await bake(name, n);
    console.log('m'+n, name, '房屋', result.hs, '树', result.T, '近景三角形', result.i0, '远景三角形', result.i1);
    if (!result.i0 || !result.i1) throw Error('缺少地物 ' + name);
  }
}
