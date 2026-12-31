// 让 Node 把网页版的 .js 当模块读，three 换成替身
import {registerHooks} from 'node:module';
const stub=new URL('./three.mjs',import.meta.url).href;
registerHooks({resolve:(s,c,n)=>s==='three'?{url:stub,shortCircuit:true}:n(s,c),load:(u,c,n)=>u.endsWith('.js')?n(u,{...c,format:'module'}):n(u,c)});
export const gen=f=>import(new URL('./gen/'+f+'.js',import.meta.url).href);
export const from=(dir,f)=>import(new URL(f+'.js',dir).href);
