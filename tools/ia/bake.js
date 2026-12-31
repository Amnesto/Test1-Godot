// 本机用：烘 spec.json 里的新兵种和新地图。放进网页版复制件的 js 目录，在页面里 A=await import('/js/_ia_bake.js')，A.go() 烘兵、A.land(起始编号) 烘地图
// 和原来的 _bake.js 一样，只多三件事：甲色按 paint 换；零件的规则按母本兵种的名字走；tat 的兵四肢刺鳞纹
import {DYE} from './dye.js';import * as B from './_bake.js';
export const spec=await(await fetch('/js/_ia_spec.json?'+Date.now())).json();
const KS=Object.entries(spec.kinds),PRE={};for(const[k,v]of KS){if(v.paint)DYE[k]=v.paint.map(g=>({k:[],...g}));if(v.tat)PRE[k]=tat}
B.AS(Object.fromEntries(KS.map(([k,v])=>[k,v.as])),Object.fromEntries(KS.map(([k,v])=>[k,v.kit||v.as])),PRE);
// 断发文身：贴图上胳膊、腿两块里是皮肤的地方，画一层青黑的鳞纹，隔一段留白
function tat(u){const im=u.c.image,W=im.width,H=im.height,c=document.createElement('canvas');c.width=W;c.height=H;const g=c.getContext('2d');g.drawImage(im,0,0);
 for(const[x,y,w,h]of[[.492,0,.508,.292],[0,.36,.495,.285]]){const X=x*W|0,Y=y*H|0,d=g.getImageData(X,Y,w*W|0,h*H|0),p=d.data,s=W/1024*30;
  for(let j=0;j<d.height;j++)for(let i=0;i<d.width;i++){const o=(j*d.width+i)*4,r=p[o],G=p[o+1],b=p[o+2];if(r<90||r/(b+1)<1.35||r/(b+1)>2.6||G/(r+1)<.55||G/(r+1)>.86)continue;
   const band=Math.sin(j/d.height*Math.PI*7+.6);if(band<-.15)continue;const row=Math.floor(j/(s*.5)),ox=(row&1)*s*.5,qx=((i+ox)%s+s)%s/s-.5,qy=j/(s*.5)-row,e=Math.abs(Math.hypot(qx*2,qy*.95)-.92);
   const a=e<.13||Math.abs(band+.15)<.12?.62:0;if(!a)continue;p[o]=r+(38-r)*a;p[o+1]=G+(52-G)*a;p[o+2]=b+(62-b)*a}
  g.putImageData(d,X,Y)}
 u.c.image=c;u.c.needsUpdate=true}
export const go=(...only)=>B.go(only.length?only:Object.keys(spec.kinds),4),st=B.st,S=B.S;
export async function land(n0){const L=await import('./_land.js'),{LMAP}=await import('./maps0.js'),o=[];Object.assign(LMAP,spec.maps);for(const id in spec.maps)o.push(await L.bake(id,n0++));return o}
