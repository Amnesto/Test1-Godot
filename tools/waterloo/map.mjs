// 用本机原有的滑铁卢高程生成普通遭遇战地图。兵力、部署和战斗逻辑都由游戏处理。
import fs from 'node:fs';
import path from 'node:path';
import {bakeMaps} from '../land/bake.mjs';

const [web, helper, out] = process.argv.slice(2);
if (!web || !helper || !out) throw Error('请指定原游戏 js 目录、_land.js 及临时输出目录');
const asset = file => JSON.parse(fs.readFileSync(path.resolve(web,'../assets',file),'utf8'));
const meta = asset('world.json');
const buf = Buffer.from(asset('height.b64.json').join(''), 'base64');
if (meta.n !== 515 || meta.step !== 3 || meta.half !== 600 || buf.length !== 4*meta.n+2*meta.n**2)
  throw Error('高程文件或网格尺寸不符');
const [x,z] = meta.farm;
const maps = {
  滑铁卢: {
    st:'eu', hs:'eur', tr:['oak','ash','poplar'],
    t:'通向布鲁塞尔的大路从拉海圣农庄东墙外穿过，沿坡北上至十字路口。乌古蒙的树林在西，帕普洛特的院墙和果园在东。',
    ft:[
      [x,z,58.4,68.8,'farm','拉海圣农庄'],
      [-489,85,76,61,'farm','乌古蒙'],
      [486,-91,49,44,'farm','帕普洛特']
    ],
    pn:[17,-250,60,'十字路口'], ps:[49,300,85,'南坡炮位'],
    rd:[
      {p:meta.road.flat(),w:4.1,wob:-1,k:'pave'},
      {p:meta.ohain.flat(),w:2.6,wob:-1},
      [-495,-181,-468,-54,-489,42],
      [31,84,162,36,325,-26,488,-61,655,-72],
      [489,-264,466,-202,451,-124,444,-81,465,-61],
      [-40,37,-18,52,29,51]
    ],
    wl:[
      {k:'h',p:[-420,-200,-315,-217,-222,-231,-118,-245,-48,-254]},
      {k:'h',p:[45,-262,122,-269,208,-274,253,-276]},
      {k:'h',p:[298,-278,358,-280,423,-279]},
      {k:'h',p:[-125,-41,-127,2,-128,39,-62,40]},
      {k:'w',p:[-531,36,-522,-22,-415,-25,-401,45],H:1.5},
      {k:'w',p:[519,-127,553,-122,576,-112],H:1.35},
      {k:'h',p:[41,290,47,341,62,462]}
    ],
    wd:[[-484,213,110,81],[-572,101,31,60],[-391,73,41,75,'orch'],[-95,1,26,32,'orch'],
        [534,-158,46,35,'orch'],[405,-101,27,41,'grove'],[-393,-464,49,40],[458,454,66,44]],
    sb:[[-454,141,69,22],[-81,-53,32,8],[87,-70,24,16],[547,-206,41,19]],
    vl:[[-499,39,45,5],[538,-74,40,5],[391,-169,48,4],[126,485,57,5],[-94,-530,61,5]],
    lone:5, cr:[[0,1.3],[1,.85],[0,1.3],[6,.75],[2,.18]], fl:.93
  }
};
const fame = [{
  n:'滑铁卢', mapId:'滑铁卢', y:1815, nat:['fr','gb'], allies:[[],['pr']], g:['拿破仑','威灵顿公爵'],
  field:'farm', rule:'hold', att:'me', wx:'dull',
  brief:'法军从南侧进攻。英国与普鲁士分别配兵，开局同在北侧部署。'
}];
await bakeMaps(web, helper, out, 137, maps, ({Land, META}, {World}) => {
  if (meta.i0 !== META.i0 || meta.n !== META.n) throw Error('地形原点不符');
  const base = World.from(meta,buf.buffer.slice(buf.byteOffset,buf.byteOffset+buf.length));
  // 让通用生成器沿原高度放置地物。carve 仍会压平院落，避免院墙、房屋悬空。
  Land.prototype.base = (x,z) => base.y(x,z);
});
// newnat 复用原地图登记流程，保留当前年代介绍和之前的所有战例编号。
const game = JSON.parse(fs.readFileSync(new URL('../../data/db/game.json',import.meta.url),'utf8'));
const {yr,tip} = game.ERA.nap;
fs.writeFileSync(path.join(out,'waterloo.json'),JSON.stringify(
  {era:'nap',yr,tip,keepOrder:true,kinds:{},nations:{},maps,fame},null,2)+'\n');
