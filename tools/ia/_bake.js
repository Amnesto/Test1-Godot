// 只在本机用，不发布：把网页版载入时现算的成品（改染后的贴图、鬃毛、精细网格）原样导出来，给 Godot 版用
//   const B=await import('/js/_bake.js');B.go(names)  之后看 B.S
import * as T from 'three';
import {Loader,geo} from './gfx.js';import {tidy,heroOf} from './hires.js';import {hair} from './mane.js';import {want,wipe,KS} from './kit.js';import {KIND} from './data.js';import {GUNS} from './guns.js';import {nag} from './v_team.js';import {DYE} from './dye.js';
const TYPES={fr_line:'inf',br_line:'inf',br_rifle:'inf',fr_art:'inf',br_art:'inf',fr_cuir:'cav',br_grey:'cav',br_roy:'cav',fr_gen:'cav',br_gen:'cav',fr_gun:'gun',br_gun:'gun'};
const BG={elt:2.2,elj:2.1,chs:1.75,chq:1.75,chc:1.7,che:1.7,chm:1.7,chh:1.72,cht:1.72,chn:1.8};
const CV=s=>s==='cav'||s==='lan'||s==='hbw'||s==='hjv'||s==='hgn';
const GUN=new Set([...GUNS]),GN=k=>GUN.has(k)||/^lm_/.test(k);
const setOf=k=>TYPES[k]||(nag(k)?'drv':/^lm_/.test(k)?(/^lm_(fr|pr|au|gb|ep|ru|re|rn)$|1$/.test(k)?'lim':'gun'):0)||(/^(w[abdfiruw]|x[bfduirjc]|v[abrcn]|z[abrc])_/.test(k)?'wwi':0)||(GN(k)?'gun':0)||KIND[k]?.set||(KIND[k]?.cls==='cav'||KIND[k]?.cls==='gen'?'cav':'inf');
export const S={n:0,of:0,bytes:0,err:[],t0:0,t1:0,list:[]};
const TY={Float32Array:'f4',Int8Array:'i1',Uint8Array:'u1',Uint8ClampedArray:'u1',Uint16Array:'u2',Int16Array:'i2',Uint32Array:'u4'};
class Pack{constructor(){this.p=[];this.o=0}add(a){const u=a instanceof Uint8Array?a:new Uint8Array(a.buffer,a.byteOffset,a.byteLength),o=this.o;this.p.push(u);this.o+=u.length;const r=(4-this.o%4)%4;if(r){this.p.push(new Uint8Array(r));this.o+=r}return[o,a.length,TY[a.constructor.name]]}
 blob(h){const j=new TextEncoder().encode(JSON.stringify(h)),r=(4-j.length%4)%4,l=new Uint32Array([j.length+r]);return new Blob([l,j,new Uint8Array(r).fill(32),...this.p])}}
const tier=(P,g,name)=>{const at={};for(const k in g.attributes){const a=g.attributes[k];at[k]=[...P.add(a.array),a.itemSize,a.normalized?1:0]}const i=g.index;return{name,at,ix:P.add(i.array),ud:g.userData||{}}};
const web=async t=>{const im=t.image,c=document.createElement('canvas');c.width=im.width;c.height=im.height;c.getContext('2d').drawImage(im,0,0);const b=await new Promise(r=>c.toBlob(r,'image/webp',.95));return new Uint8Array(await b.arrayBuffer())};
const L=new Loader();let BASE={},KITN={},PRE={};export const AS=(o,n,p)=>{BASE=o;KITN=n;PRE=p};
export async function one(k,kit=true){const base=BASE[k]||k,u=await L.unit(k),set=setOf(base),_=PRE[k]?.(u),a={meta:u.m,buf:u.b,c:u.c,n:u.n,set,cav:CV(set)||nag(k),big:!!BG[set],gun:GN(k)},P=new Pack,h={k,...(base!==k?{as:base}:{}),set,cav:a.cav?1:0,big:a.big?1:0,gun:a.gun?1:0,view:BG[set]||0,meta:{...u.m,lods:undefined},tiers:[]};
 const g=u.m.lods.map((e,l)=>{let g=geo(a.buf,e,true);if(!(a.gun||a.big))g=tidy(g);return a.cav&&l<2?hair(g,l):g});
 if(a.gun)h.tiers.push(tier(P,heroOf(a.buf,u.m.lods[0],()=>geo(a.buf,u.m.lods[0],true),2),'k0'));
 else if(kit)for(const t of[1,0]){let q=null;const t0=performance.now();while(!(q=want(KITN[k]||base,a,t))){if(performance.now()-t0>60000)throw new Error('精细网格超时');await new Promise(r=>setTimeout(r,15))}h.tiers.push(tier(P,q,'k'+t))}
 g.forEach((g,l)=>h.tiers.push(tier(P,g,'l'+l)));wipe(a);
 if(u.c){h.size=[u.c.image.width,u.c.image.height];if(DYE[k]||DYE[k.slice(0,2)]||!(u.c.image instanceof HTMLImageElement))h.dyed=P.add(await web(u.c))}
 const b=P.blob(h),r=await fetch('/__save/bake/'+k+'.bin',{method:'PUT',body:b});if(!r.ok)throw new Error('保存 '+r.status);u.c?.dispose();u.n?.dispose();S.bytes+=b.size;S.list.push([k,b.size,...h.tiers.map(t=>t.ix[1]/3|0)])}
export function go(ks,par=6,kit=true){S.n=0;S.of=ks.length;S.bytes=0;S.err=[];S.list=[];S.t0=performance.now();S.t1=0;const q=[...ks];Promise.all(Array.from({length:par},async()=>{for(let k;k=q.shift();){try{await one(k,kit)}catch(e){S.err.push(k+': '+(e.message||e))}S.n++}})).then(()=>S.t1=performance.now());return S.of}
export const st=()=>({n:S.n,of:S.of,mb:Math.round(S.bytes/1e6),s:Math.round(((S.t1||performance.now())-S.t0)/1000),err:S.err.slice(0,8),kit:KS.log.slice(-4)});
