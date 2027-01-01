// node tools/gp/maps.mjs <原游戏 js 目录> <本机 _land.js> <临时输出目录>
import fs from 'node:fs';
import {bakeMaps} from '../land/bake.mjs';
const {maps, fame} = JSON.parse(fs.readFileSync(new URL('./maps.json', import.meta.url), 'utf8'));
const names = Object.keys(maps);
if (names.length !== 6 || names.some((name, i) => name !== fame[i].mapId)) throw Error('地图与名仗次序不符');
const [web, helper, out] = process.argv.slice(2);
await bakeMaps(web, helper, out, 131, maps);
