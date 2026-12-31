// 在 m0 表的基础上生成。可传入临时目录烘焙中间模型，后跟舰型键则只烘焙指定舰型。
import { generate } from '../bake/modern.mjs';
import { west } from './west.mjs';
import { east } from './east.mjs';
import { maps } from './maps.mjs';
import { equipment } from './equipment.mjs';
import { coast } from './coast.mjs';

const nations = {
  ya: ['ua', '美国', 'us50', '福特级搭载 F-35C，承担制空、投弹和对海攻击。防空舰可掩护编队，攻击核潜艇能独立搜索。'],
  yb: ['ub', '英国', 'gbE', '伊丽莎白女王级搭载 F-35B 和反潜直升机。45 型驱逐舰和 23 型护卫舰分别担任防空和反潜。'],
  yr: ['ur', '俄罗斯', 'ruE', '保留重型巡洋舰和巡航导弹核潜艇。新式护卫舰和小型导弹舰也能在远距离发起攻击。'],
  yc: ['uc', '中国', 'cnP', '山东舰搭载歼-15，055 型和 052D 型可为编队防空。近海还有护卫舰、导弹艇与常规潜艇。'],
  yk: ['uc', '乌克兰', 'ukr', '以黑海近岸巡逻和火炮交战为主。舰队规模较小，2021 年推演可自动配属当时的旗舰。'],
  yp: ['uc', '伊朗', 'irn', '水面舰队由轻型护卫舰与导弹艇组成，配备常规潜艇。狭窄海域和岛礁会影响交战距离。'],
};
await generate({era: 'm2', cw: 20, sep: 60000, rad: 70000, nations, fleets: [west,east,coast], maps, equipment, dir: process.argv[2]});
