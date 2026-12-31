// node tools/sea/m0/build.mjs [临时目录 [舰型键...]]
import { generate } from '../bake/modern.mjs';
import { west } from './west.mjs';
import { east } from './east.mjs';
import { maps } from './maps.mjs';
import { equipment } from './equipment.mjs';

const nations = {
  ua: ['za', '美国', 'us50', '大型航母的舰载机分担拦截、反舰和轰炸。巡洋舰与驱逐舰提供区域防空，潜艇可在外围单独行动。'],
  ub: ['zb', '英国', 'gbE', '轻型航母可搭载短距起降战机和反潜直升机。后期的舰队依靠新锐驱逐舰承担远程防空。'],
  ur: ['zr', '俄罗斯', 'ruE', '大型巡洋舰与巡航导弹潜艇携带重型反舰导弹。苏-33 可争夺制空权，航母本身也能对海齐射。'],
  uc: ['zc', '中国', 'cnP', '新一代驱逐舰首次提供区域防空。近海有导弹艇与常规潜艇可用，远海需要靠舰载直升机搜索。'],
};

await generate({era: 'm0', cw: 10, sep: 48000, rad: 56000, nations, fleets: [west, east], maps, equipment, dir: process.argv[2]});
