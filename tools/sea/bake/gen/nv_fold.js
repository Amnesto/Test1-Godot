// 舰载机折翼：把整架飞机的网格在铰链处切开，分成机身和左右外翼，外翼绕铰链转过去。涂装、标志跟着原来的位置走，不用另做模型
import {B,M,cache} from './w1_geo.js';import * as PL from './w1_pln.js';import {SIT,DIM} from './nv_pln.js';
const {sin,cos,min,max,abs,PI,atan2,sqrt}=Math;
// m 1 往后折，贴到机身两边、前缘朝下（格鲁曼、“管鸥”）；2 双翼整个往后转（“剑鱼”）；3 往上折，a 左右各折多少度（日本的左右交叠）。x 铰链离中线，y z 铰链位置，zc 从这往后是尾巴不切
export const FOLD={swf:{m:2,x:1.12,y:0,z:-.28,zc:-3,yc:-.74,c:'#5b6a4a'},ful:{m:1,x:2.12,y:-.20,z:.25,zc:-3,c:'#5b6a4a'},f4f:{m:1,x:1.78,y:.18,z:.15,zc:-3,c:'#6f7440'},f6f:{m:1,x:2.02,y:-.25,z:.15,zc:-3.4,c:'#6f7440'},tbf:{m:1,x:2.30,y:.02,z:.10,zc:-3.9,c:'#6f7440'},bar:{m:1,x:2.35,y:.62,z:.20,zc:-3.9,c:'#5b6a4a'},
 cor:{m:3,x:2.58,y:-.70,z:0,zc:-3,a:[112,112],c:'#6f7440'},b5n:{m:3,x:3.62,y:.02,z:0,zc:-3.2,a:[157,147],c:'#456b66'},a6m:{m:3,x:5.48,y:.16,z:0,zc:-3,a:[92,92],c:'#456b66'},d3a:{m:3,x:5.45,y:.02,z:0,zc:-3,a:[96,96],c:'#456b66'}};
const KE=['p','n','c','u','d'],W={p:3,n:4,c:4,u:4,d:4};
const pack=A=>{const n=A.p.length/3;return{p:new Float32Array(A.p),n:new Int8Array(A.n),c:new Float32Array(A.c),u:new Float32Array(A.u),d:new Float32Array(A.d),i:n>65535?new Uint32Array(A.i):new Uint16Array(A.i),nv:n}};
const push=(A,g)=>{const o=A.p.length/3;for(const k of KE)for(const v of g[k])A[k].push(v);for(const i of g.i)A.i.push(i+o)};
const memo_=cache();
// 三块：in 机身和内翼，ol 左外翼（+x），or 右外翼
function cut(k){const memo=memo_();if(memo[k])return memo[k];const g=PL.part(k+'/body'),F=FOLD[k],O=[0,1,2].map(()=>({p:[],n:[],c:[],u:[],d:[],i:[],mp:new Map})),rim=[[],[]];
 const get=i=>{const v={};for(const a of KE)v[a]=Array.from(g[a].subarray(i*W[a],i*W[a]+W[a]));v.i=i;return v},put=(q,v)=>{const A=O[q];if(v.i!=null){const h=A.mp.get(v.i);if(h!=null)return h}const n=A.p.length/3;for(const a of KE)for(const x of v[a])A[a].push(x);if(v.i!=null)A.mp.set(v.i,n);return n};
 const mixv=(a,b,t)=>{const v={i:null};for(const k of KE)v[k]=a[k].map((x,i)=>x+(b[k][i]-x)*t);return v};
 for(let t=0;t<g.i.length;t+=3){const V=[g.i[t],g.i[t+1],g.i[t+2]],X=V.map(i=>g.p[i*3]),Z=V.map(i=>g.p[i*3+2]),Y=V.map(i=>g.p[i*3+1]),s=max(...X)>F.x?1:min(...X)<-F.x?-1:0;if(!s||min(...Z)<F.zc||F.yc!=null&&min(...Y)<F.yc||max(...Z)>2.2){for(const i of V)O[0].i.push(put(0,get(i)));continue}
  const q=s>0?1:2,d=X.map(x=>x*s-F.x);if(min(...d)>=0){for(const i of V)O[q].i.push(put(q,get(i)));continue}const P=V.map(get),A=[],C=[],cr=[];for(let i=0;i<3;i++){const j=(i+1)%3;(d[i]>=0?A:C).push(P[i]);if(d[i]>=0!==d[j]>=0){const m=mixv(P[i],P[j],d[i]/(d[i]-d[j]));A.push(m);C.push(m);cr.push(m.p)}}if(cr.length===2)rim[q-1].push(cr[0],cr[1]);for(const[w,L]of[[q,A],[0,C]])for(let i=1;i+1<L.length;i++)O[w].i.push(put(w,L[0]),put(w,L[i]),put(w,L[i+1]))}
 // 切口：一片涂了防锈漆的翼肋
 rim.forEach((R,q)=>{if(R.length<3)return;for(const[y0,y1]of F.m===2?[[-.72,-.40],[1.6,2.1]]:[[-9,9]]){const Q=R.filter(p=>p[1]>y0&&p[1]<y1);if(Q.length<3)continue;const cy=(min(...Q.map(p=>p[1]))+max(...Q.map(p=>p[1])))/2,cz=(min(...Q.map(p=>p[2]))+max(...Q.map(p=>p[2])))/2,S=[];for(let i=0;i<20;i++){const a=(i+.5)/20*2*PI;let b=null,bd=0;for(const p of Q){const dy=(p[1]-cy)*5,dz=p[2]-cz,l=Math.hypot(dy,dz);let e=abs(atan2(dy,dz)-(a>PI?a-2*PI:a));e=min(e,2*PI-e);if(e<PI/20&&l>bd){bd=l;b=p}}if(b&&!S.includes(b))S.push(b)}if(S.length<3)continue;for(const w of[0,q+1]){const b=new B;b.poly(S.map(p=>[p[0]+(w?1:-1)*(q?-1:1)*.004,p[1],p[2]]),M.paint,F.c,[-1,-1]);push(O[w],b.out())}}});
 return memo[k]={in:pack(O[0]),ol:pack(O[1]),or:pack(O[2])}}
export const piece=(k,w)=>FOLD[k].sep?PL.part(k+'_'+w+'/body'):cut(k)[w];
// 外翼折到 f（0 展开 1 折好）时的位置：s 1 左 -1 右
const rot=(x,y,z,a)=>{const c=cos(a),s=sin(a),t=1-c;return[t*x*x+c,t*x*y-s*z,t*x*z+s*y,t*x*y+s*z,t*y*y+c,t*y*z-s*x,t*x*z-s*y,t*y*z+s*x,t*z*z+c]},H=1/sqrt(3);
export function hinge(k,f,s){const F=FOLD[k],R=F.m===1?rot(H,H,-H,2*PI/3*f):F.m===2?rot(0,1,0,PI/2*f):F.m===4?rot(0,1,0,F.a[0]*PI/180*f):rot(0,0,1,F.a[s>0?0:1]*PI/180*f),p=[F.x,F.y,F.z],o=[];for(let i=0;i<3;i++){const m=i===0?s:1;o.push(R[i*3]*m*s,R[i*3+1]*m,R[i*3+2]*m,(p[i]-R[i*3]*p[0]-R[i*3+1]*p[1]-R[i*3+2]*p[2])*m)}return o}
// 折好以后远看的轮廓
export function farF(k,far,c){if(FOLD[k].m===4)return far;const F=FOLD[k],S=DIM[k][0]/2-F.x,b=new B,o={riv:0},g=far;for(let i=0;i<1;i++){b.mir(b=>{if(F.m===1)b.box([F.x+.12,F.y+.3,F.z-S/2],[.3,2.0,S],M.paint,c,o);else if(F.m===2)for(const y of[1.85,-.5])b.box([F.x+.3,y,F.z-S/2],[1.8,.2,S],M.paint,c,o);else{const a=F.a[0]*PI/180;b.box([F.x+cos(a)*S/2,F.y+sin(a)*S/2,.1],[S,.2,1.9],M.paint,c,{riv:0,r:[0,0,a]})}})}const A={p:[],n:[],c:[],u:[],d:[],i:[]};push(A,g);push(A,b.out());return pack(A)}
