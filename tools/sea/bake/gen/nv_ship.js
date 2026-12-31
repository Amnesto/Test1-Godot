// 风帆战列舰的造型：按各级舰的真实尺度（炮甲板长、船宽、桅高、帆桁长）算出船壳、桅帆、索具
// 局部坐标：+z 船头，+y 向上，+x 左舷，原点在水线中央。单位米
import * as T from 'three';
import {BQ} from './bevel.js';
import {sfit,truck,barrel,anchor,lattice} from './nv_sfit.js';
/* k：正在造的是不是近处那档精细模型（倒边、加圆、细零件） */export const SQ={k:0,at:lod=>SQ.k=lod===0&&BQ.bev?1:0};
const {sin,cos,min,max,abs,hypot,PI,sqrt,pow}=Math,cl=(x,a,b)=>x<a?a:x>b?b:x,mx=(a,b,t)=>a+(b-a)*t,ss=(a,b,x)=>{x=cl((x-a)/(b-a),0,1);return x*x*(3-2*x)};
export const K={PLATE:12,PAINT:13,PLANK:14,GEN:0,SIDE:1,DECK:2,MAST:3,STERN:4,IRON:5,LID:6,TRIM:7,INNER:8,NET:9,GLASS:10,GRATE:11};
const hex=h=>{const n=parseInt(h.slice(1),16);return[n>>16&255,n>>8&255,n&255].map(v=>v/255)};
// 会动的零件登记：k 类别（g 炮 b 舷侧炮 a 高射炮 c 近防炮 l 发射架 t 鱼雷管 x 固定的发射器 d 指挥仪 r 雷达 o 桨 s 螺旋桨 h 舵 m 桅 w 弹射器），key 名字，两档细节同名同号；p 支点；o 其余：yaw el 画的时候转了多少、抬了多少（弧度）
export const tag=(c,k,key,p,o)=>{const g=c.tg??={m:new Map,L:[]};let i=g.m.get(key);if(i===undefined){i=g.L.length+1;g.m.set(key,i);g.L.push({k,key,p,...o})}return i};
// 桅的部位：k 第几根（对 c.ms 的次序），i 老的三桅号，a 段，b 帆桁
export const ma=(k,i,a,b=0)=>Object.assign([min(i,2),a,b],{k});
// 收集顶点
export class Mesh{constructor(){this.P=[];this.N=[];this.C=[];this.S=[];this.M=[];this.I=[];this.c=[1,1,1];this.k=0;this.T=[];this.A=[];this.a=0;this.t=0;this.l=0;this.gt=0;this.cf=null;this.m=[3,0,0]}
 /* 老写法只改部位号：跟着把零件号换过去 */get m(){return this.m_}set m(v){this.m_=v;if(v[0]>=8){this.t=this.gt;this.l=v[1]?1:0}else if(v[0]===3){this.t=0;this.l=0}else if(v[0]<3){const k=v.k??v[0];this.t=tag(this.cf,'m','m'+k,null,{k_:k});this.l=0}}
 tg(i=0,l=0){this.t=i;this.l=l}
 get n(){return this.P.length/3}
 v(x,y,z,nx,ny,nz,s=0,t=0){const l=hypot(nx,ny,nz)||1;this.P.push(x,y,z);this.N.push(nx/l,ny/l,nz/l);this.C.push(...this.c,this.k/16);this.pv?this.S.push(...this.pv):this.S.push(s,t);this.M.push(...this.m);this.T.push(this.t*2+this.l);this.A.push(this.a);return this.n-1}
 set(c,k=0){this.c=typeof c==='string'?hex(c):c;this.k=k;return this}
 q(a,b,c,d){this.I.push(a,b,c,a,c,d)}
 // 四边形面，自动法线
 quad(a,b,c,d,uv){const u=[b[0]-a[0],b[1]-a[1],b[2]-a[2]],v=[d[0]-a[0],d[1]-a[1],d[2]-a[2]],n=[u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0]],q=uv||[[0,0],[1,0],[1,1],[0,1]],i=[a,b,c,d].map((p,j)=>this.v(...p,...n,...q[j]));this.q(...i)}
 // 长方体：中心、半尺寸、朝向 yaw（绕 y）、俯仰 pitch
 box(x,y,z,hx,hy,hz,yaw=0,pit=0){const cy=cos(yaw),sy=sin(yaw),cp=cos(pit),sp=sin(pit),f=(a,b,c)=>{const b1=b*cp-c*sp,c1=b*sp+c*cp;return[x+a*cy+c1*sy,y+b1,z-a*sy+c1*cy]};
  if(this.fine&&min(hx,hy,hz)>=.045){/* 倒边：六个面缩进一点，十二条棱、八个角各补一小片 */const e=min(min(hx,hy,hz)*.3,.045),h=[hx,hy,hz],o=f(0,0,0),V=(s,k)=>f(...h.map((v,i)=>s[i]*(i===k?v:v-e))),put=(L,s)=>{const n=f(...s),w=[0,1,2].map(j=>n[j]-o[j]),[a,b,c]=L,u=[b[0]-a[0],b[1]-a[1],b[2]-a[2]],v=[c[0]-a[0],c[1]-a[1],c[2]-a[2]];if((u[1]*v[2]-u[2]*v[1])*w[0]+(u[2]*v[0]-u[0]*v[2])*w[1]+(u[0]*v[1]-u[1]*v[0])*w[2]<0)L.reverse();if(L.length>3)this.quad(...L);else{const[p,q,r]=L,l=hypot(...w)||1,m=[w[0]/l,w[1]/l,w[2]/l],i=this.v(...p,...m);this.v(...q,...m);this.v(...r,...m);this.I.push(i,i+1,i+2)}};
   for(let k=0;k<3;k++){const i=(k+1)%3,j=(k+2)%3;for(const g of[1,-1]){const S=(p,q)=>{const s=[0,0,0];s[k]=g;s[i]=p;s[j]=q;return s},w=[0,0,0];w[k]=g;put([S(-1,-1),S(1,-1),S(1,1),S(-1,1)].map(s=>V(s,k)),w);for(const p of[1,-1]){const w=[0,0,0];w[k]=g;w[i]=p;const s0=[0,0,0],s1=[0,0,0];s0[k]=s1[k]=g;s0[i]=s1[i]=p;s0[j]=-1;s1[j]=1;put([V(s0,k),V(s1,k),V(s1,i),V(s0,i)],w)}}}
   for(const a of[1,-1])for(const b of[1,-1])for(const c of[1,-1]){const s=[a,b,c];put([V(s,0),V(s,1),V(s,2)],s)}return}
  const F=[[[-1,-1,1],[1,-1,1],[1,1,1],[-1,1,1]],[[1,-1,-1],[-1,-1,-1],[-1,1,-1],[1,1,-1]],[[1,-1,1],[1,-1,-1],[1,1,-1],[1,1,1]],[[-1,-1,-1],[-1,-1,1],[-1,1,1],[-1,1,-1]],[[-1,1,1],[1,1,1],[1,1,-1],[-1,1,-1]],[[-1,-1,-1],[1,-1,-1],[1,-1,1],[-1,-1,1]]];for(const s of F)this.quad(...s.map(p=>f(p[0]*hx,p[1]*hy,p[2]*hz)))}
 // 管子：点列与半径列
 tube(L,R,n=6,cap=true,mk=null){if(this.fine&&cap&&n>3)n=min(22,Math.ceil(n*1.7));const o=[],m=L.length;let up=[0,1,0];for(let i=0;i<m;i++){const a=L[max(0,i-1)],b=L[min(m-1,i+1)];let d=[b[0]-a[0],b[1]-a[1],b[2]-a[2]],l=hypot(...d)||1;d=d.map(v=>v/l);if(abs(d[1])>.9)up=[1,0,0];else if(!i)up=[0,1,0];let s=[up[1]*d[2]-up[2]*d[1],up[2]*d[0]-up[0]*d[2],up[0]*d[1]-up[1]*d[0]];l=hypot(...s)||1;s=s.map(v=>v/l);const t=[d[1]*s[2]-d[2]*s[1],d[2]*s[0]-d[0]*s[2],d[0]*s[1]-d[1]*s[0]],r=typeof R==='number'?R:R[i];if(mk)mk(i);o.push(this.n);for(let j=0;j<=n;j++){const q=j/n*2*PI,c=cos(q),w=sin(q),x=s[0]*c+t[0]*w,y=s[1]*c+t[1]*w,z=s[2]*c+t[2]*w;this.v(L[i][0]+x*r,L[i][1]+y*r,L[i][2]+z*r,x,y,z,j/n,L[i][1])}}
  for(let i=0;i<m-1;i++)for(let j=0;j<n;j++){const a=o[i]+j,b=o[i+1]+j;this.q(a,a+1,b+1,b)}
  if(cap)for(const e of[0,m-1]){const a=L[e],b=L[e?m-2:1],d=[a[0]-b[0],a[1]-b[1],a[2]-b[2]];const c=this.v(...a,...d),r0=this.n;for(let j=0;j<=n;j++){const k=(o[e]+j)*3;this.v(this.P[k],this.P[k+1],this.P[k+2],...d)}for(let j=0;j<n;j++)e?this.I.push(c,r0+j,r0+j+1):this.I.push(c,r0+j+1,r0+j)}}
 geo(){const g=new T.BufferGeometry,u8=a=>{const o=new Uint8Array(a.length);for(let i=0;i<a.length;i++)o[i]=cl(a[i],0,1)*255+.5;return o},i8=a=>{const o=new Int8Array(a.length/3*4);for(let i=0,j=0;i<a.length;i+=3,j+=4){o[j]=a[i]*127;o[j+1]=a[i+1]*127;o[j+2]=a[i+2]*127}return o};
  g.setAttribute('position',new T.BufferAttribute(new Float32Array(this.P),3));g.setAttribute('normal',new T.BufferAttribute(i8(this.N),4,true));g.setAttribute('color',new T.BufferAttribute(u8(this.C),4,true));g.setAttribute('aS',new T.BufferAttribute(new Float32Array(this.S),2));const m=new Uint8Array(this.M.length/3*4);for(let i=0,j=0;i<this.M.length;i+=3,j+=4){m[j]=this.M[i];m[j+1]=this.M[i+1];m[j+2]=this.M[i+2]}g.setAttribute('aM',new T.BufferAttribute(m,4));g.setAttribute('aT',new T.BufferAttribute(new Uint16Array(this.T),1));g.setAttribute('aA',new T.BufferAttribute(new Uint16Array(this.A),1));g.NF=new Float32Array(this.N);g.setIndex(this.n>65535?new T.BufferAttribute(new Uint32Array(this.I),1):new T.BufferAttribute(new Uint16Array(this.I),1));g.boundingSphere=new T.Sphere(new T.Vector3(0,20,0),60);return g}}
// ---------- 船型 ----------
// c：L 炮甲板长 B 宽 d 炮甲板层数 n 每层每舷炮门 h 下层炮门中心离水 dh 层高 tum 内倾 H 主桅顶离水 poop 有无艉楼甲板
export function form(c){const L2=c.L/2,B2=c.B/2,h=c.h,dh=c.dh,D=c.d,QU=h+(D-1)*dh,qU=QU-.95,qQ=QU+1.15,qB=qQ+1.45,qP=qQ+2.05,qT=qP+(c.poop?.75:0),htop=qQ+1.4;
 const she=s=>s<0?1.35*c.L/56*s*s:.75*c.L/56*s*s,shw=q=>ss(-1.5,1.6,q);
 const mid=q=>q<h+.4?1-.05*pow(max(0,-q)/3.5,1.6)-.012*max(0,1-q/h)*(q>0?1:0):1-c.tum*pow((q-h-.4)/(htop-h-.4),1.3)*(q>htop?1-.25*(q-htop)/3:1);
 const zend=(s,q)=>s>0?L2+cl((q-0)/(qU),-1,1.1)*1.4:L2+max(0,q-h+.4)*.30;
 const half=(s,q)=>{let w=mid(q);if(s>0){const b=mx(.30,.50,ss(-1,qU,q));if(s>b){const t=(s-b)/(1-b),n=mx(1.75,2.5,ss(-1,qU,q));w*=pow(max(0,1-pow(t,n)),mx(.72,.52,ss(-1,qU,q)))}}else{const t=max(0,(-s-.30)/.70),r=mx(.05,.70,ss(-3,h+.2,q));w*=1-(1-r)*pow(t,mx(1.5,2.4,ss(-2,h,q)))}return w*B2};
 const at=(s,q,side)=>[side*half(s,q),q+she(s)*shw(q),s*zend(s,q)];
 const nrm=(s,q,side)=>{const e=.004,a=at(min(1,s+e),q,side),b=at(max(-1,s-e),q,side),u=at(s,q+.05,side),v=at(s,q-.05,side),p=[a[0]-b[0],a[1]-b[1],a[2]-b[2]],r=[u[0]-v[0],u[1]-v[1],u[2]-v[2]];let n=[p[1]*r[2]-p[2]*r[1],p[2]*r[0]-p[0]*r[2],p[0]*r[1]-p[1]*r[0]];if(n[0]*side<0)n=n.map(v=>-v);const l=hypot(...n)||1;return n.map(v=>v/l)};
 // 反查：给船长方向的位置求 s
 const sAt=(z,q)=>z>0?z/zend(1,q):z/zend(-1,q);
 const rows=[];const zl=[-.86,.80];for(let r=0;r<D;r++){const n=c.n[r],a=(zl[0]+.012*r)*L2,b=(zl[1]-.02*r)*L2;rows.push({z0:a+(r&1?.5:0)*(b-a)/n,p:(b-a)/n*(n/(n-.5)),n,q:h+r*dh})}
 if(c.qd)rows.push({z0:-.80*L2,p:(.80*L2-.09*L2)/max(1,c.qd-1)*.98,n:c.qd,q:qQ+.95});if(c.fc)rows.push({z0:.60*L2,p:3.6,n:c.fc,q:qQ+.95});
 return{L2,B2,QU,qU,qQ,qB,qP,qT,she,half,at,nrm,sAt,rows,zend,mid,shw,sQ:-.03,sF:.52,sH:.885,sP:-.55}}
const WOOD='#8a7352',OAK='#5f4a30',BLK='#17171a',GOLD='#b58a3c',WHT='#cfc8b6',RED='#7a2a1f',ROPE='#2a241d';
// ---------- 船壳 ----------
export function hull(c,F,lod=0){const m=new Mesh;m.cf=c;m.fine=SQ.at(lod);const {L2,at,nrm,rows,qU,qQ,qB,qP,qT,sQ,sF,sH,sP}=F,hi=lod===0,co=[];
 const cols=(a,b,n)=>{const o=[];for(let i=0;i<=n;i++)o.push(a+(b-a)*i/n);return o},S0=[],fx=m.fine?2:1;for(const s of[...cols(-1,-.72,hi?6*fx:3),...cols(-.62,.36,hi?10*fx:5),...cols(.44,.84,hi?9*fx:4),...cols(.88,1,hi?8*fx:4)])S0.push(s);
 const strip=(S,Q,k,col,off=0,flip=0)=>{for(const side of[1,-1]){m.set(col,k);const o=m.n;for(const q of Q)for(const s of S){const p=at(s,q,side),n=nrm(s,q,side);p[0]-=n[0]*off;p[2]-=n[2]*off;const g=flip?-1:1;m.v(...p,n[0]*g,n[1]*g,n[2]*g,p[2],q)}const w=S.length;for(let j=0;j<Q.length-1;j++)for(let i=0;i<w-1;i++){const a=o+j*w+i,b=a+1,d=a+w,e=d+1;((side>0)!==!!flip)?m.q(a,d,e,b):m.q(a,b,e,d)}}};
 // 主船壳（到上层炮甲板甲板面）→ 上层炮甲板侧壁 → 艉甲板、艏楼舷墙
 const Q1=[-3.6,-2.4,-1.4,-.6,0,.5];for(let q=1.1;q<qU-.2;q+=hi?(m.fine?.42:.62):1.4)Q1.push(q);Q1.push(qU);strip(S0,Q1,K.SIDE,WHT);const S1=S0.filter(s=>s<sH).concat(sH),sub=(a,b)=>[a,...S0.filter(s=>s>a+.01&&s<b-.01),b];strip(S1,[qU,mx(qU,qQ,.5),qQ],K.SIDE,WHT);
 const wall=(a,b,q0,q1,net)=>{const S=sub(a,b),Q=[q0,(q0+q1)/2,q1];strip(S,Q,K.SIDE,WHT);strip(S,[q0-.1,q1],K.INNER,WHT,.28,1);// 压顶板
  for(const side of[1,-1]){m.set(BLK);const o=m.n;for(const s of S){const p=at(s,q1,side),n=nrm(s,q1,side);for(const e of[.06,-.34])m.v(p[0]+n[0]*e,p[1]+.04,p[2]+n[2]*e,0,1,0)}for(let i=0;i<S.length-1;i++){const a=o+i*2;side>0?m.q(a,a+1,a+3,a+2):m.q(a,a+2,a+3,a+1)}
   if(net){/* 吊床网：卷好的吊床塞在舷墙上的网里，挡枪弹 */m.set('#b9b09a',K.NET);const o=m.n;for(const s of S){const p=at(s,q1,side),n=nrm(s,q1,side);for(const[e,h]of[[.0,.04],[.05,net*.6],[-.12,net],[-.30,net*.6],[-.27,.04]])m.v(p[0]+n[0]*e,p[1]+h,p[2]+n[2]*e,n[0]*(e+.14)*5,h>net*.8?1:.25,n[2]*(e+.14)*5,p[2],h)}for(let i=0;i<S.length-1;i++)for(let j=0;j<4;j++){const a=o+i*5+j;side>0?m.q(a,a+1,a+6,a+5):m.q(a,a+5,a+6,a+1)}}}};
 wall(-.985,sQ,qQ,qB,.42);wall(sF,sH,qQ,qB-.25,.42);wall(sQ,sF,qQ,qQ+.42,.62);if(c.poop)wall(-.985,sP,qB,qT,.40);
 // 甲板
 const deck=(a,b,q,off=.2,hole)=>{const S=sub(a,b);m.set('#a58f6b',K.DECK);const X=hole?[-1,-hole,hole,1]:[-1,0,1],o=m.n;for(const s of S){const w=at(s,q,1),hw=w[0]-off;for(const x of X)m.v(x*hw,w[1]+.10*(1-x*x),w[2],-x*.02,1,0,x*hw,w[2])}const w=X.length;for(let i=0;i<S.length-1;i++)for(let j=0;j<w-1;j++){if(hole&&j===1)continue;const a=o+i*w+j;m.q(a,a+w,a+w+1,a+1)}};
 deck(-.97,sH,qU);deck(-.985,sQ,qQ);deck(sF,sH,qQ);deck(sQ,sF,qQ,.2,.62);if(c.poop)deck(-.985,sP,qP);deck(sH-.02,.985,qU-.25,.3);
 // 横隔壁：艉楼前沿、艉甲板前沿、艏楼后沿、船头横壁
 const bulk=(s,q0,q1,col,face,k=K.INNER)=>{const a=at(s,q0,1),b=at(s,q1,1);m.set(col,k);const A=[-a[0]+.2,a[1],a[2]],B=[a[0]-.2,a[1],a[2]],C=[b[0]-.2,b[1],a[2]],D=[-b[0]+.2,b[1],a[2]];face>0?m.quad(A,B,C,D,[[-a[0],q0],[a[0],q0],[a[0],q1],[-a[0],q1]]):m.quad(B,A,D,C,[[a[0],q0],[-a[0],q0],[-a[0],q1],[a[0],q1]])};
 if(c.poop)bulk(sP,qQ,qP+.05,'#b8a988',1);bulk(sQ,qU,qQ,'#b8a988',1);bulk(sF,qU,qQ,'#b8a988',-1);bulk(sH,qU-.3,qB-.25,WHT,1,K.TRIM);
 // 甲板边梁
 const beam=(s,q)=>{const a=at(s,q,1);m.set(OAK);m.box(0,a[1]-.10,a[2],a[0]-.25,.16,.14)};beam(sQ,qQ);beam(sF,qQ);if(c.poop)beam(sP,qP);
 // 艉板：略带弧度，贴船名与舷窗的图
 {const n=8,Q=[],y0=c.h-.75,y1=qT+.55;for(let i=0;i<=8;i++)Q.push(mx(y0,y1,i/8));m.set(WHT,K.STERN);const o=m.n;for(const q of Q)for(let i=0;i<=n;i++){const x=i/n*2-1,p=at(-1,min(q,qT),1),arch=q>qT-.1?(1-x*x)*.55:0;m.v(x*p[0]*1.005,q+F.she(-1)*F.shw(q)+arch,p[2]-.03-(1-x*x)*.55-(q>qT?.12:0),x*.25,-.25,-1,(.5-x*.5)*.72,(q-y0)/(y1-y0))}for(let j=0;j<8;j++)for(let i=0;i<n;i++){const a=o+j*(n+1)+i;m.q(a,a+n+1,a+n+2,a+1)}
  // 下艉：尾板底下收到舵柱
  m.set(WHT,K.SIDE);const u=m.n,Q2=[-3.6,-1.2,.3,y0+.02];for(const q of Q2)for(let i=0;i<=4;i++){const x=i/4*2-1,p=at(-1,q,1),d=.55*(1-x*x)*ss(-1,y0,q);m.v(x*p[0],q+F.she(-1)*F.shw(q),p[2]-d,x*.3,-.5,-1,p[2],q<.4?q:.45+q*.05)}for(let j=0;j<3;j++)for(let i=0;i<4;i++){const a=u+j*5+i;m.q(a,a+5,a+6,a+1)}
  m.set(WHT,K.SIDE);const r=at(-1,0,1);m.box(0,-.8,r[2]-1.0,.18,3.0,.75);
  // 艉侧廊
  for(const side of[1,-1]){m.set(WHT,K.STERN);const R=[],y2=c.h+.15,y3=qQ+(D3(c)?1.4:1.1),nz=5;for(let j=0;j<=8;j++){const t=j/8,q=mx(y2-.9,y3+.5,t),b=1.05*pow(sin(PI*cl(.10+t*.86,0,1)),.55);R.push([q,b,t])}const o=m.n;for(const[q,b,t]of R)for(let i=0;i<=nz;i++){const u=i/nz,s=mx(-1.0,-.885,u),p=at(s,min(q,qT),side),w=b*pow(sin(PI*mx(.20,1,u)),.7);m.v(p[0]+side*w,p[1]+(q-min(q,qT)),p[2]-(1-u)*.25,side,(.5-t)*.6,mx(-.55,.55,u),.74+.25*(side>0?1-u:u),t)}for(let j=0;j<8;j++)for(let i=0;i<nz;i++){const a=o+j*(nz+1)+i;side>0?m.q(a,a+nz+1,a+nz+2,a+1):m.q(a,a+1,a+nz+2,a+nz+1)}}}
 // 舷侧横条：主护板、装饰线
 for(const[q,w,o,col,a,b]of[[c.h-1.0,.16,.07,BLK,-.97,.985],[c.h+c.dh*.5,.13,.06,BLK,-.88,.97],...(c.d>2?[[c.h+c.dh*1.5,.12,.06,BLK,-.88,.95]]:[]),[qQ+.05,.09,.07,BLK,-.88,sH]]){if(!hi&&w<.13)continue;for(const side of[1,-1]){m.set(col);const S=sub(a,b),n0=m.n;for(const s of S){const p=at(s,q,side),n=nrm(s,q,side);for(const[e,h]of[[0,-w],[o,-w*.7],[o,w*.7],[0,w]])m.v(p[0]+n[0]*e,p[1]+h,p[2]+n[2]*e,n[0],h*2,n[2])}for(let i=0;i<S.length-1;i++)for(let j=0;j<3;j++){const a=n0+i*4+j;side>0?m.q(a,a+1,a+5,a+4):m.q(a,a+4,a+5,a+1)}}}
 // 炮：炮口伸出舷外；炮门盖向上掀开。aM 的 mast 位借来存“第几门”，毁掉的炮按比例隐藏
 const guns=[];rows.forEach((r,ri)=>{for(let i=0;i<r.n;i++){const z=r.z0+i*r.p,s=F.sAt(z,r.q),open=ri>=c.d;if(s>(open?sH:.97)||s<-.985)continue;for(const side of[1,-1]){const p=at(s,r.q,side),n=nrm(s,r.q,side),car=c.car&&open&&(ri===c.d+1||i%2);guns.push({x:p[0],y:p[1],z:p[2],nx:n[0],nz:n[2],side,row:ri,car});
   const R=[.20,.18,.16,.14,.14][ri]*(car?1.35:1),out=car?.55:1.15,yaw=Math.atan2(n[0],n[2]),P=e=>[p[0]+n[0]*e,p[1]+.02,p[2]+n[2]*e];m.tg(tag(c,'b',`r${ri}.${i}.${side}`,[p[0]-n[0]*.55,p[1]+.02,p[2]-n[2]*.55],{yaw,el:0,ri,i,e:side,R,out,op:open?1:0,car:car?1:0,s:0,q:p[1]}),1);m.set('#1b1b1d',K.IRON);if(m.fine)barrel(m,P,n,R,open?-1.5:-.4,out);else if(hi)m.tube([P(open?-1.5:-.4),P(out*.55),P(out-.10),P(out-.06),P(out)],[R*1.35,R*1.05,R*.92,R*1.18,R*1.05],6);else m.tube([P(-.3),P(out)],[R*1.3,R],3,false);
   m.l=0;if(open&&m.fine)truck(m,p,n);else if(open&&hi){m.set('#8a6a30');const q=P(-1.05);m.box(q[0],q[1]-.42,q[2],.30,.20,.62,yaw)}
   m.tg();if(!open&&hi){m.set(WHT,K.LID);const a=1.15,uy=p[1]+.50,cx=p[0]+n[0]*.05,cz=p[2]+n[2]*.05,ox=n[0]*cos(a*.45),oz=n[2]*cos(a*.45),h=.96,tx=n[2],tz=-n[0],w=.53,e=[cx+ox*h,uy+h*sin(a*.45)*.62,cz+oz*h],A=[cx-tx*w,uy,cz-tz*w],B=[cx+tx*w,uy,cz+tz*w],C=[e[0]+tx*w,e[1],e[2]+tz*w],D=[e[0]-tx*w,e[1],e[2]-tz*w];m.quad(A,D,C,B);m.set(RED);const d=.07,f=v=>[v[0],v[1]-d,v[2]];m.quad(f(A),f(B),f(C),f(D));m.set(BLK);m.quad(D,f(D),f(C),C)}}}});
 // 船头：分水板、栏杆、船首像、锚架、锚
 {const st=q=>at(1,q,1)[2],y=qU-.3+F.she(1),z1=st(qU)+4.6*c.L/56;m.set('#3a3128');const pr=[[-1.2,st(-1.2)-.6],[-1.2,st(0)+.7],[1.2,st(1)+1.5],[3.0,st(3)+2.9],[y-1.2,z1-.6],[y-.1,z1-.3],[y-.2,st(qU)-.6],[2.6,st(2.6)-.6]].map(([a,b])=>[a,b]);for(const x of[.20,-.20]){const o=m.n;for(const[a,b]of pr)m.v(x,a,b,x,0,0);for(let i=1;i<pr.length-1;i++)x>0?m.I.push(o,o+i,o+i+1):m.I.push(o,o+i+1,o+i)}for(let i=0;i<pr.length;i++){const a=pr[i],b=pr[(i+1)%pr.length];m.quad([-.2,a[0],a[1]],[.2,a[0],a[1]],[.2,b[0],b[1]],[-.2,b[0],b[1]])}
  if(hi)for(const side of[1,-1])for(const[h,k]of[[.15,1],[-.85,.86],[-1.7,.70]]){m.set(c.d>2?GOLD:'#9a7a3a');const b=at(.93,qU-.2+h*.6,side),L=[];for(let i=0;i<=6;i++){const t=i/6;L.push([b[0]*(1-t)*(1+.15*sin(PI*t))+side*.22*t,mx(b[1],y+h*.7+.1,t)-sin(PI*t)*.75,mx(b[2]-.3,st(qU)+(z1-st(qU))*k,t)])}m.tube(L,.10,5,false)}
  // 船首像：盾徽与立像，远看是一团白与金
  if(!m.fine){m.set(c.fig||'#c9b98d');m.tube([[0,y-1.5,z1-.5],[0,y-.7,z1+.1],[0,y+.35,z1+.35],[0,y+.95,z1+.55]],[.30,.52,.46,.24],7);m.tube([[0,y+.95,z1+.58],[0,y+1.35,z1+.72]],[.24,.20],6);if(hi)for(const x of[.42,-.42])m.tube([[x*.9,y+.5,z1+.35],[x*1.5,y+.05,z1+.5],[x,y-.35,z1+.75]],[.13,.10,.08],5)}
  m.set('#6a5638',K.GRATE);const gy=y-.55;m.quad([-1.6,gy,st(qU)-.6],[1.6,gy,st(qU)-.6],[.35,gy+.1,z1-.8],[-.35,gy+.1,z1-.8],[[0,0],[3.2,0],[2,4],[1.2,4]]);
  for(const side of[1,-1]){const b=at(.86,qQ-.2,side);m.set(BLK);m.box(b[0]+side*.9,b[1]+.1,b[2]+.7,.16,.18,1.4,side*.95,-.12);if(hi){const a=at(.80,c.h+c.dh*.62,side),n=nrm(.80,c.h+c.dh*.62,side),q=(e,h,l)=>[a[0]+n[0]*e+n[2]*side*l,a[1]+h,a[2]+n[2]*e-n[0]*side*l];if(m.fine)anchor(m,q);else{m.set('#202022',K.IRON);m.tube([q(.35,1.4,0),q(.35,-1.9,0)],.11,5);m.tube([q(.4,-1.2,-1.1),q(.35,-1.9,-.5),q(.35,-2.05,0),q(.35,-1.9,.5),q(.4,-1.2,1.1)],[.05,.11,.13,.11,.05],5);m.set(OAK);m.box(...q(.35,1.4,0),1.3,.17,.17,Math.atan2(n[0],n[2])+PI/2)}}}}
 // 桅侧板（系侧支索）
 for(const[z,w]of[[c.mz[0],5.2],[c.mz[1],6.2],[c.mz[2],4.0]])for(const side of[1,-1]){const q=c.ch??qU+.55,s0=F.sAt(z-w*.75,q),s1=F.sAt(z+w*.25,q);m.set(BLK);const n0=m.n;for(let i=0;i<=4;i++){const s=mx(s0,s1,i/4),p=at(s,q,side),n=nrm(s,q,side);for(const[e,h]of[[0,.07],[.75,.07],[.75,-.07],[0,-.07]])m.v(p[0]+n[0]*e,p[1]+h,p[2]+n[2]*e,e?n[0]*.4:0,h*9,e?n[2]*.4:0)}for(let i=0;i<4;i++)for(let j=0;j<3;j++){const a=n0+i*4+j;side>0?m.q(a,a+4,a+5,a+1):m.q(a,a+1,a+5,a+4)}}
 // 甲板陈设
 const Y=(s,q)=>at(s,q,1)[1]+.10,zz=(s,q)=>at(s,q,1)[2];if(hi){const gr=(z,q,w,l)=>{const s=F.sAt(z,q);m.set(OAK);m.box(0,Y(s,q)+.10,z,w+.12,.14,l+.12);m.set('#5a482f',K.GRATE);const y=Y(s,q)+.25;m.quad([-w,y,z+l],[w,y,z+l],[w,y,z-l],[-w,y,z-l],[[0,0],[w*2,0],[w*2,l*2],[0,l*2]]);if(m.fine)lattice(m,y,z,w,l)};
  gr(-.16*L2,qQ,1.0,1.6);gr(-.36*L2,qQ,1.0,1.3);gr(.70*L2,qQ,.9,1.0);gr(.02*L2,qU,1.1,1.8);gr(.44*L2,qU,1.1,1.4);
  const bowl=(x,z,l,w,col)=>{/* 小艇 */const q=qQ+.30,y=Y(.25,q),o=m.n,A=10;m.set(col);for(let i=0;i<=A;i++){const t=i/A*2-1,b=w*pow(max(0,1-pow(abs(t),2.4)),.6),sh=.22*t*t;for(const[u,h]of[[-1,.72],[-.86,.25],[0,-.12],[.86,.25],[1,.72]])m.v(x+u*b,y+h+sh+(abs(t)>.95?.2:0),z+t*l,u,-.6+(h>.6?.5:0),t*.4)}for(let i=0;i<A;i++)for(let j=0;j<4;j++){const a=o+i*5+j;m.q(a,a+5,a+6,a+1)}m.set('#8d7a5a');const o2=m.n;for(let i=0;i<=A;i++){const t=i/A*2-1,b=.88*w*pow(max(0,1-pow(abs(t),2.4)),.6),sh=.22*t*t;for(const[u,h]of[[-1,.70],[-.6,.16],[.6,.16],[1,.70]])m.v(x+u*b,y+h+sh,z+t*l,-u*.7,.7,0)}for(let i=0;i<A;i++)for(let j=0;j<3;j++){const a=o2+i*4+j;m.q(a,a+4,a+5,a+1)}m.set('#9a8560');for(const t of[-.55,-.2,.15,.5])m.box(x,y+.52,z+t*l,w*.82*pow(1-pow(abs(t),2.4),.6),.03,.14)};
  const zb=.24*L2;for(let i=0;i<5;i++){const z=mx(.02,.46,i/4)*L2,s=F.sAt(z,qQ),a=at(s,qQ,1);m.set(OAK);m.box(0,a[1]-.02,a[2],a[0]-.3,.13,.13)}bowl(1.7,zb,5.2,1.45,'#d9d2bf');bowl(-1.7,zb+.4,4.6,1.25,'#2b2a2a');m.set('#7a6240');for(const x of[-.15,.15,3.3,-3.3])m.tube([[x,Y(.2,qQ)+.35,zb-7],[x,Y(.2,qQ)+.35,zb+6.5]],[.16,.11],5);
  // 绞盘、舵轮、罗经柜、天窗、钟架
  const cap=(z,q)=>{const s=F.sAt(z,q),y=Y(s,q);m.set('#4a3a26');m.tube([[0,y,z],[0,y+.8,z],[0,y+.85,z],[0,y+1.15,z],[0,y+1.15,z]],[.55,.38,.72,.72,.05],10,false)};cap(-.10*L2,qU);cap(.36*L2,qU);cap(-.24*L2,qQ);
  {const z=sP*L2+1.7,s=F.sAt(z,qQ),y=Y(s,qQ);m.set('#6a4a28');for(const o of[-.35,.35]){for(let i=0;i<10;i++){const a=i/10*2*PI;m.tube([[0,y+1.0,z+o],[sin(a)*.95,y+1.0+cos(a)*.95,z+o]],[.05,.035],4,false)}const R=[];for(let i=0;i<=16;i++){const a=i/16*2*PI;R.push([sin(a)*.72,y+1.0+cos(a)*.72,z+o])}m.tube(R,.05,4,false)}m.tube([[0,y+1,z-.6],[0,y+1,z+.6]],.16,7);m.box(0,y+.45,z-.5,.14,.45,.1);m.box(0,y+.45,z+.5,.14,.45,.1);m.box(0,y+.55,z+1.7,.75,.55,.28)}
  if(c.poop&&!m.fine){const z=-.80*L2,s=F.sAt(z,qP);m.set('#8a7350');m.box(0,Y(s,qP)+.3,z,1.1,.32,1.5);m.set('#2f3b44',K.GLASS);m.quad([-1,Y(s,qP)+.64,z+1.4],[1,Y(s,qP)+.64,z+1.4],[1,Y(s,qP)+.64,z-1.4],[-1,Y(s,qP)+.64,z-1.4])}
  {const s=sF+.02,y=Y(s,qQ),z=zz(s,qQ);m.set('#8a7350');m.box(.55,y+1.0,z,.08,1.0,.08);m.box(-.55,y+1.0,z,.08,1.0,.08);m.box(0,y+2.05,z,.75,.08,.35);m.set(GOLD,K.IRON);m.tube([[0,y+1.85,z],[0,y+1.5,z],[0,y+1.38,z]],[.10,.2,.27],8)}
  // 艉灯
  const N=c.d>2?[-1,0,1]:[0];for(const x of N){const p=at(-1,qT,1),y=p[1]+.55+(x?0:.55),z=p[2]-1.15;m.set(BLK);m.tube([[x*p[0]*.72,y-.6,z+.8],[x*p[0]*.72,y+.4,z]],.06,4,false);m.set('#c9b98a',K.GLASS);m.tube([[x*p[0]*.72,y+.4,z],[x*p[0]*.72,y+.55,z],[x*p[0]*.72,y+1.35,z],[x*p[0]*.72,y+1.5,z]],[.2,.36,.46,.2],6);m.set(BLK);m.tube([[x*p[0]*.72,y+1.5,z],[x*p[0]*.72,y+1.85,z]],[.3,.06],6)}}
 // 旗杆
 {const p=at(-1,qT,1);m.set('#8a7350');m.tube([[0,p[1]+.2,p[2]-.3],[0,p[1]+c.L*.155,p[2]-2.0]],[.12,.06],6)}
 {/* 水线下收底：圆舭和龙骨 */const q0=3.6,D=c.dr||c.B*.42,p=2.1,N=hi?7:4,V=S0.map(s=>{const a=at(s,-q0,1);return[max(.015,a[0]),max(.02,(D-q0)*(s>.86?sqrt(max(0,1-pow((s-.86)/.14,2)*.97)):1)),a[2],a[1]+q0]}),dv=(i,j)=>{const a=V[max(0,i-1)],b=V[min(V.length-1,i+1)];return(b[j]-a[j])/((b[2]-a[2])||1)};for(const e of[1,-1]){m.set('#39483f',K.PAINT);const o=m.n;for(let j=0;j<=N;j++){const t=j/N*PI/2,f=j===N?0:pow(cos(t),2/p),u=pow(sin(t),2/p);V.forEach(([h,d,z,y],i)=>{const H=max(.05,h),Q=max(.05,d);m.v(e*h*f,y-q0-d*u,z,e*pow(f,p-1)/H,-pow(u,p-1)/Q,cl(-(pow(f,p)*dv(i,0)/H+pow(u,p)*dv(i,1)/Q),-2/H,2/H),z,-q0-d*u)})}const w=V.length;for(let j=0;j<N;j++)for(let i=0;i<w-1;i++){const a=o+j*w+i;e>0?m.q(a,a+w,a+w+1,a+1):m.q(a,a+1,a+w+1,a+w)}}
  m.set('#2a2018',K.PAINT);const za=V[0][2],zb=V[V.length-1][2]*.88;m.box(0,-D-.12,(za+zb)/2,.2,.2,(zb-za)/2);m.tg(tag(c,'h','h0',[0,-(q0+D)/2,za-.05],{yaw:0,el:0}));m.box(0,-(q0+D)/2,za-.55,.14,(D-q0)/2+.1,.55);m.tg()}
 return{m,guns}}
const D3=c=>c.d>2;
// ---------- 桅杆 ----------
// 每桅：z、桅顶高、下桅顶、帆桁高与长；seg 1 下桅断口以上，seg 2 上桅
export function rigPlan(c,F){const Hm=c.H,mk=(z,H,lo,y1,y2,y3,y4,w1,w2,w3,w4,foot)=>({z,H,cap:H*lo,stump:0,yd:[H*y1,H*y2,H*y3,H*y4],w:[w1,w2,w3,w4],foot});const k=c.H/62.5*(c.yk||1),qd=F.qQ;
 const M=[mk(c.mz[0],Hm*.905,.475,.425,.70,.855,.945,27.4*k,19.6*k,13*k,9*k,F.qB+1.5),mk(c.mz[1],Hm,.475,.425,.70,.855,.945,31.2*k,22.3*k,14.8*k,10.4*k,F.qQ+2.6),mk(c.mz[2],Hm*.77,.52,.475,.735,.88,.96,19.8*k,15*k,10.2*k,7.4*k,F.qP+3)];M.forEach((m,i)=>{m.stump=qd+F.she(m.z/F.L2)+(i===2&&c.poop?4.2:3.2);m.dk=F.qU-1;m.r=[.44,.50,.34][i]*c.H/62.5});return M}
export function spars(c,F,M,m,lod=0){const hi=lod===0,n=hi?9:5,k=c.H/62.5;M.forEach((q,i)=>{const r=q.r,top=q.cap*.925;m.set('#a5803c',K.MAST);m.m=[i,0,0];m.tube([[0,q.dk,q.z],[0,q.stump,q.z]],[r,r*.98],n,true);m.m=[i,1,0];m.tube([[0,q.stump,q.z],[0,top,q.z],[0,q.cap,q.z]],[r*.98,r*.78,r*.72],n);const z2=q.z+r*1.25,tc=q.H*(i===2?.80:.775);
  // 桅楼平台
  m.set(BLK);const pw=(i===2?1.7:2.7)*k,pl=(i===2?1.4:2.1)*k,y=q.cap*.90,o=m.n,pts=[[-pw,-pl],[pw,-pl],[pw,pl*.2],[pw*.72,pl*.85],[0,pl*1.05],[-pw*.72,pl*.85],[-pw,pl*.2]];for(const h of[.10,-.10]){const c0=m.v(0,y+h,q.z+.3,0,h,0),b=m.n;for(const[x,z]of pts)m.v(x,y+h,q.z+z+.3,0,h,0);for(let j=0;j<7;j++)h>0?m.I.push(c0,b+(j+1)%7,b+j):m.I.push(c0,b+j,b+(j+1)%7)}for(let j=0;j<7;j++){const a=pts[j],b=pts[(j+1)%7];m.quad([b[0],y-.1,q.z+b[1]+.3],[a[0],y-.1,q.z+a[1]+.3],[a[0],y+.1,q.z+a[1]+.3],[b[0],y+.1,q.z+b[1]+.3])}
  m.set('#2a2620');m.box(0,q.cap,(q.z+z2)/2,r*1.3,.22,r*2.0);
  m.m=[i,2,0];m.set('#9a7d4c');m.tube([[0,q.cap*.895,z2],[0,q.cap,z2],[0,tc,z2]],[r*.62,r*.6,r*.42],n-1);const z3=z2+r*.7;m.set('#2a2620');m.box(0,tc-1.1,z2,(i===2?1.0:1.5)*k,.06,.55*k);m.box(0,tc,(z2+z3)/2,r*.7,.14,r*1.1);m.set('#9a7d4c');m.tube([[0,tc-1.3,z3],[0,q.H*.93,z3],[0,q.H,z3]],[r*.34,r*.26,r*.10],6);m.set('#b8b09a');m.tube([[0,q.H,z3],[0,q.H+.16,z3]],[.18,.15],6);
  // 帆桁
  const zy=[q.z+r*1.9+.35,z2+r*1.3+.2,z3+r*.8+.15,z3+r*.7+.1];q.zy=zy;q.yd.forEach((y,j)=>{const w=q.w[j]/2,R=[.30,.21,.14,.10][j]*k*(i===2?.72:1);m.set(j?'#5a4a33':'#1d1c1c');m.m=[i,j?2:1,1];m.tube([[-w,y,zy[j]],[-w*.55,y,zy[j]],[0,y,zy[j]],[w*.55,y,zy[j]],[w,y,zy[j]]],[R*.42,R*.85,R,R*.85,R*.42],hi?6:4)})});
 // 斜桅、艏斜帆桁、后纵帆的斜桁与下桁
 const st=F.at(1,F.qU,1)[2],y0=F.qU+F.she(1)+.35,kk=c.L/56,by=.50;m.m=[3,0,0];m.set('#a5803c');const b0=[0,y0-1.6,st-4.5],b1=[0,y0+15.5*kk*by,st+15.5*kk],b2=[0,y0+27*kk*(by-.03),st+27.5*kk];m.tube([b0,[0,y0+.6,st+.5],b1],[.42*k,.46*k,.32*k],n);m.set('#8a7350');m.tube([[.0,b1[1]*.72+y0*.28+.55,b1[2]*.72+st*.28],b2],[.22*k,.12*k],6);m.set('#2a2620');m.box(0,b1[1]+.15,b1[2],.42,.42,.18);m.set('#8a7350');m.tube([[0,b1[1],b1[2]+.2],[0,b1[1]-3.4*kk,b1[2]+.6]],[.13,.07],5);m.set('#1d1c1c');m.tube([[-8.4*k,b1[1]-1.0-2*kk*by,b1[2]-4],[0,b1[1]-1.0-2*kk*by,b1[2]-4],[8.4*k,b1[1]-1.0-2*kk*by,b1[2]-4]],[.07,.15,.07],5);
 const z=M[2],gy=z.cap*.80,bm=F.qT+F.she(-.7)+2.3,bz=-F.L2-3.2*kk,gz=z.z-11.8*k;m.m=[2,1,0];m.set('#8a7350');m.tube([[0,gy,z.z-.5],[0,gy+6.6*k,gz]],[.17,.09],6);m.tube([[0,bm,z.z-.5],[0,bm+1.0,bz]],[.18,.12],6);m.m=[3,0,0];
 return{b1,b2,gaff:[0,gy+6.6*k,gz],gy,bm,boom:[0,bm+1,bz]}}
// ---------- 帆 ----------
// aT 种类：0 主帆 1 上桅帆 2 顶桅帆 3 最高帆 4 艏三角帆 5 后纵帆 6 翼帆
export function sails(c,F,M,X,lod=0){const P=[],A=[],G=[],UV=[],Q=[],I=[],n=lod?6:12,nv=lod?4:9;const add=(i,seg,br,t,area,f,g,amp,h,dim)=>{const o=P.length/3;for(let a=0;a<=nv;a++)for(let b=0;b<=n;b++){const u=b/n*2-1,w=a/nv;const p=f(u,w),q=g(u,w);P.push(...p);A.push(...q);const e=1e-3,Bf=(u,w)=>h(u,w),bu=(Bf(u+e,w)-Bf(u-e,w))/(2*e)*amp,bw=(Bf(u,w+e)-Bf(u,w-e))/(2*e)*amp;G.push(Bf(u,w)*amp,bu/(dim[0]/2),-bw/dim[1],br?0:1);UV.push(u*dim[0]/2,w*dim[1],t,i*4+seg+(br?64:0))}for(let a=0;a<nv;a++)for(let b=0;b<n;b++){const k=o+a*(n+1)+b;I.push(k,k+n+1,k+1,k+1,k+n+1,k+n+2)}};
 const bel=(u,w)=>(1-u*u)*(sin(PI*(.06+.74*w))-.187)*1.22;
 M.forEach((q,i)=>{for(let j=0;j<4;j++){if(i===2&&j===0)continue;const yh=q.yd[j]-.25,wh=q.w[j]*.90,yf=j?q.yd[j-1]+(j===1?1.0:.7):q.foot+F.she(q.z/F.L2),wf=j?q.w[j-1]*(j===1?.90:.86):q.w[0]*.92,z=q.zy[j]+.16,zf=j?q.zy[j-1]+.35:q.zy[0]+.4,H=yh-yf,roach=j===1?1.3*c.H/62:j?.6:.5,W=(wh+wf)/2;
   add(i,j?2:1,1,j,W*H,(u,w)=>[u*mx(wh,wf,w)/2,yh-H*w+roach*(1-u*u)*w*w,mx(z,zf,w)],(u,w)=>{const f=.62+.5*abs(sin(u*PI*(j?2:3)))+(.35*(1-abs(u)));return[u*wh/2*(1-.05*w),yh-w*f*(j?j===1?1.35:.8:1.6)*c.H/62,z+.05+.30*sin(PI*w)]},.115*W,bel,[W,H])}
  // 翼帆：顺风时在前桅、主桅帆桁外侧加挂
  if(i<2)for(const side of[1,-1])for(const j of[0,1,2]){const a=j===0?q.w[0]/2*.94:q.w[j]/2*.96,yh=j===0?q.yd[0]-.6:q.yd[j]-.5,yf=j===0?q.foot+1.5:q.yd[j-1]+.9,wd=(j===0?6.2:j===1?6.4:4.6)*c.H/62,b0=j?q.w[j-1]/2*.96:a,z=q.zy[j]+.35;add(i,j?2:1,1,6,wd*(yh-yf),(u,w)=>{const t=(u+1)/2,xi=mx(a,b0,w),x=xi+t*wd;return[side*x,mx(yh-(1-w)*t*.5,yf,w),z]},(u,w)=>[side*a*.95,yh-w*.6,z],.10*wd,(u,w)=>(1-u*u)*sin(PI*(.05+.85*w)),[wd,yh-yf])}});
 // 艏三角帆与前桅支索帆、后纵帆
 const fm=M[0],{b1,b2,gaff,gy,bm,boom}=X,tri=(t,hd,tk,cw,amp)=>{const f=(u,w)=>{const s=(u+1)/2,L=[mx(hd[0],tk[0],w),mx(hd[1],tk[1],w),mx(hd[2],tk[2],w)],R=[mx(hd[0],cw[0],w),mx(hd[1],cw[1],w),mx(hd[2],cw[2],w)];return[0,mx(L[1],R[1],s),mx(L[2],R[2],s)]},d=hypot(tk[1]-cw[1],tk[2]-cw[2]),H=hypot(hd[1]-tk[1],hd[2]-tk[2]);add(0,0,0,t,d*H/2,f,(u,w)=>[0,mx(tk[1]+1.1,tk[1]+.35,(u+1)/2),mx(tk[2]-w*2.2*(u+1)/2,tk[2]-1.6,(u+1)/2)],amp,(u,w)=>(1-u*u)*w*sin(PI*(.1+.75*w)),[d,H])};
 const st=F.at(1,F.qU,1)[2];tri(4,[0,fm.H*.73,fm.z+1.8],[0,b2[1]*.8+b1[1]*.2+.3,b2[2]*.8+b1[2]*.2],[0,b1[1]*.45+F.qB*.55+3.4,st+4.5],1.1);tri(4,[0,fm.cap*1.30,fm.z+1.4],[0,b1[1]+.4,b1[2]-1],[0,F.qB+3.0,st-1.5],.9);
 const z=M[2];{const H=gy-bm;add(2,1,0,5,1,(u,w)=>{const s=(u+1)/2,T=[mx(gy,gaff[1],s),mx(z.z-.7,gaff[2],s)],Bt=[mx(bm+.5,boom[1]+.5,s),mx(z.z-.7,boom[2]+1,s)];return[0,mx(T[0],Bt[0],w),mx(T[1],Bt[1],w)]},(u,w)=>{const s=(u+1)/2;return[0,mx(mx(gy,gaff[1],s*.5),bm+1,w*.8),z.z-.8-s*1.0*(1-w*.5)]},1.3,(u,w)=>(1-u*u)*sin(PI*(.1+.8*w)),[12,H])}
 const g=new T.BufferGeometry,f=(k,a,n)=>g.setAttribute(k,new T.BufferAttribute(new Float32Array(a),n));f('position',P,3);f('aF',A,3);f('aG',G,4);f('aU',UV,4);g.setIndex(I);g.boundingSphere=new T.Sphere(new T.Vector3(0,30,0),65);return g}
// ---------- 索具 ----------
export function rigging(c,F,M,X,lod=0){const P=[],O=[],A=[],B=[],D=[],I=[],hi=lod===0;
 // p,q 两端；a,b 各端跟哪根桅哪一段走；w 粗细；ty 0 静索 1 动索；hide 跟着谁消失
 const line=(p,a,q,b,w,ty=0,hd=b,sag=0)=>{const n=sag&&hi?4:1;for(let i=0;i<n;i++){const t0=i/n,t1=(i+1)/n,f=t=>[mx(p[0],q[0],t),mx(p[1],q[1],t)-sag*4*t*(1-t),mx(p[2],q[2],t)],u=f(t0),v=f(t1),am=n>1?(t0<.5?a:b):a,bm=n>1?(t1<=.5?a:b):b,o=P.length/3;for(const[x,y,am_,bm_,e]of[[u,v,am,bm,0],[u,v,am,bm,1],[v,u,bm,am,1],[v,u,bm,am,0]]){P.push(...x);O.push(...y);A.push(...am_,hd[0]*4+hd[1]);B.push(...bm_,0);D.push(e?1:-1,w,ty,0)}I.push(o,o+1,o+2,o,o+2,o+3)}};
 const sheet=(p,a,q,b,r,rb,s,sa)=>{/* 绳梯：四角 p,q 底边，r 顶 */const o=P.length/3;for(const[x,m,u,v]of[[p,a,0,0],[q,a,1,0],[r,b,1,1],[s||r,sa||b,0,1]]){P.push(...x);O.push(u,v,hypot(p[0]-r[0],p[1]-r[1],p[2]-r[2]));A.push(...m,b[0]*4+b[1]);B.push(...b,0);D.push(0,hypot(p[2]-q[2],p[0]-q[0]),9,0)}I.push(o,o+1,o+2,o,o+2,o+3)};
 const H0=[3,0,0];M.forEach((q,i)=>{const L=[i,1,0],U=[i,2,0],Y1=[i,1,1],Y2=[i,2,1],ns=[8,9,6][i],k=c.H/62.5,qc=c.ch??F.qU+.55,top=q.cap*.885,z2=q.z+q.r*1.25;
  for(const side of[1,-1]){const ch=j=>{const z=q.z-.3-j*(i===2?.62:.72)*k,s=F.sAt(z,qc),p=F.at(s,qc,side),n=F.nrm(s,qc,side);return[p[0]+n[0]*.72,p[1]+.1,p[2]+n[2]*.72]},hd=j=>[side*q.r*.8,top,q.z-.15-j*.03];
   const N=hi?ns:4,st=ns/N;for(let j=0;j<N;j++)line(ch(j*st),H0,hd(j),L,.040*k,0,L);sheet(ch(0),H0,ch(ns-1),H0,hd(ns-1),L,hd(0),L);{const o=P.length/3;for(let e=o-4;e<o;e++){A[e*4]=e<o-2?3:i;A[e*4+1]=e<o-2?0:1;A[e*4+2]=0;A[e*4+3]=i*4+1}}
   // 上桅侧支索与下端的倒索
   const tw=(i===2?1.65:2.6)*k,ty=q.cap*.90,tc=q.H*(i===2?.80:.775)-1.1,nt=hi?(i===2?3:5):2,tp=j=>[side*tw,ty+.1,q.z+.3-j*(1.7*k/nt)],th=[side*.25,tc,z2];for(let j=0;j<nt;j++){line(tp(j),L,th,U,.026*k,0,U);if(hi)line(tp(j),L,[side*q.r*.9,ty-2.6*k,q.z-.1-j*.05],L,.024*k,0,L)}
   if(hi){const o=P.length/3;sheet(tp(0),L,tp(nt-1),L,th,U,th,U);for(let e=o;e<o+4;e++){const t=e-o>1;A[e*4]=i;A[e*4+1]=t?2:1;A[e*4+2]=0;A[e*4+3]=i*4+2}}
   // 后支索
   for(const[j,y,w]of[[0,tc-.3,.030],[1,q.H*.925,.020],...(hi?[[2,tc-.3,.030]]:[])]){const z=q.z-(ns+j*1.0)*.72*k-.6,s=F.sAt(max(z,-F.L2*.97),qc),p=F.at(s,qc,side),n=F.nrm(s,qc,side);line([p[0]+n[0]*.6,p[1],p[2]],H0,[side*.15,y,z2],U,w*k,0,U)}
   // 帆桁吊索、转桁索
   for(let j=0;j<(hi?4:2);j++){const y=q.yd[j],w=q.w[j]/2,mm=j?Y2:Y1,cy=j===0?q.cap:j===1?tc:q.H*(j===2?.90:.975);line([side*w*.96,y+.1,q.zy[j]],mm,[0,cy,z2],j?U:L,.016*k,1,j?U:L);const T=i===0?M[1]:i===1?M[2]:M[1],tm=[T===M[1]?1:2,j<2?1:2,0],by=[T.cap*.80,T.cap*.93,T.H*.70,T.H*.80][j];if(hi||j<2)line([side*w*.96,y,q.zy[j]],mm,[side*.2,by,T.z+(i===2?-.4:.5)],tm,.015*k,1,mm,j<2?1.0:.4)}
   // 主帆的帆脚索
   if(i<2&&hi){const z=q.z-9*k,s=F.sAt(z,F.qQ),p=F.at(s,F.qQ,side);line([side*q.w[0]*.44,q.foot+F.she(q.z/F.L2),q.zy[0]+.4],Y1,[p[0],p[1]+.3,p[2]],H0,.022*k,1,Y1,.4)}}
  // 前支索
  const kk=c.L/56,to=i===0?[0,X.b1[1]-.2,X.b1[2]-1]:i===1?[0,F.qQ+1.4+F.she(.6),M[0].z+.9]:[0,F.qQ+1.6,M[1].z-.7],tm=H0;line([0,q.cap*.90,q.z+q.r],L,to,tm,.062*k,0,L);if(i===0){line([0,q.H*.76,z2],U,[0,X.b1[1]+.2,X.b1[2]],H0,.036*k,0,U);line([0,q.H*.86,z2],U,[0,X.b2[1]*.6+X.b1[1]*.4,X.b2[2]*.6+X.b1[2]*.4],H0,.026*k,0,U);line([0,q.H*.97,z2],U,[0,X.b2[1],X.b2[2]],H0,.020*k,0,U)}else{const T=M[i-1],t1=[i-1,1,0],t2=[i-1,2,0];line([0,q.H*.76,z2],U,[0,T.cap*.90,T.z-T.r],t1,.034*k,0,U);line([0,q.H*.95,z2],U,[0,T.H*(i===1?.765:.60),T.z],i===1?t2:t2,.018*k,0,U)}});
 // 斜桅下支索、斜桁吊索
 const cut=[0,2.2,F.at(1,2.2,1)[2]+2.2];line([0,X.b1[1]-.4,X.b1[2]-1],H0,cut,H0,.05);line([0,X.b1[1]-3.4*c.L/56,X.b1[2]+.6],H0,X.b2,H0,.03);line([0,X.b1[1]-3.4*c.L/56,X.b1[2]+.6],H0,cut,H0,.03);for(const s of[1,-1]){const p=F.at(.90,F.qU-1,s);line([0,X.b1[1]-.3,X.b1[2]-1],H0,p,H0,.035)}
 line([0,X.gaff[1],X.gaff[2]+.5],[2,1,0],[0,M[2].cap,M[2].z],[2,1,0],.018,1);line([0,X.boom[1],X.boom[2]+.5],[2,1,0],[0,M[2].cap*.93,M[2].z],[2,1,0],.018,1);for(const s of[1,-1])line([0,X.gaff[1],X.gaff[2]+.3],[2,1,0],[s*3.4,F.qT+F.she(-.95)+.6,-F.L2*.97],H0,.015,1,[2,1,0],.6);
 const g=new T.BufferGeometry,f=(k,a,n,t=Float32Array)=>g.setAttribute(k,new T.BufferAttribute(new t(a),n));f('position',P,3);f('aO',O,3);f('aM',A,4,Uint8Array);f('aN',B,4,Uint8Array);f('aD',D,4);g.setIndex(I);g.boundingSphere=new T.Sphere(new T.Vector3(0,30,0),70);return g}
// 一级舰的整套几何，两档细节
export function shipGeo(c){c.tg=null;const F=form(c),M=rigPlan(c,F),o={F,M,c,lod:[]};for(const l of[0,1]){const h=hull(c,F,l),X=spars(c,F,M,h.m,l);if(!l){o.guns=h.guns;o.X=X;if(h.m.fine)sfit(h.m,c,F,M,h.guns)}o.lod.push({hull:h.m.geo(),sail:sails(c,F,M,X,l),rig:rigging(c,F,M,X,l)})}
 // 水线轮廓，画船边白沫用
 const W=[];for(let i=0;i<=20;i++){const s=i/20*2-1;W.push([F.half(s,0),s*F.zend(s,0)])}o.wl=W;return o}
