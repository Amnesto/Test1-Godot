// 本机用：烘 spec.json 里的新兵种。放进网页版复制件的 js 目录，在页面里 (await import('/js/_ia_bake.js')).go() ，之后看 st()
// 和 tools 里原来的 _bake.js 一样，只多两件事：甲色按定义里的 paint 换；头、手、脚、兵器这些零件的规则按母本兵种的名字走
import {DYE} from './dye.js';import * as B from './_bake.js';
const spec=await(await fetch('/js/_ia_spec.json?'+Date.now())).json();
for(const k in spec.kinds)if(spec.kinds[k].paint)DYE[k]=spec.kinds[k].paint.map(g=>({k:[],...g}));
B.AS(Object.fromEntries(Object.entries(spec.kinds).map(([k,v])=>[k,v.as])));
export const go=(...only)=>B.go(only.length?only:Object.keys(spec.kinds),4),st=B.st,S=B.S;
