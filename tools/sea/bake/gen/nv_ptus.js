// 只给 nv_cwus.js 用的特殊零件（桅塔、特别的雷达、发射架）。注册到 PART 上，写法照 nv_iron10.js
import {PART} from './nv_iron.js';import {K,tag} from './nv_ship.js';import {circ,rrect,mx} from './nv_yard.js';
import {RAD,fr,obox,otub,dish,mesh} from './nv_iron10.js';
const {sin,cos,min,max,abs,PI,round}=Math,D=PI/180,GRAY='#3a3f42';
const mvx=(P,x)=>x?P.map(p=>[p[0]+x,p[1]]):P,ped=(Y,q,h,r)=>Y.prism(circ(q.x,q.z,r,Y.hi?12:7),q.y-.05,q.y+h,q.P.sup,K.PAINT,{sm:1,tp:.8});
// 床垫式天线：前后两层网，中间拉杆
const bed=(Y,f,w,h,d,c,n)=>{mesh(Y,f,w,h,.02,c,n);if(!Y.hi)return;const k=max(2,round(w/.9)),j=max(1,round(h/1.1));for(let i=-k;i<=k;i++)for(let v=0;v<j;v++)otub(Y,f,[[i/k*w*.96,(v+.5)/j*h,-.05],[i/k*w*.96,(v+.5)/j*h,d]],.055,c,3);for(const e of[-1,1])otub(Y,f,[[e*w,0,0],[e*w,h,0]],.08,c,4);for(const v of[0,h])otub(Y,f,[[-w,v,0],[w,v,0]],.08,c,4);for(let v=0;v<j;v++)otub(Y,f,[[-w,(v+.5)/j*h,-.12],[w,(v+.5)/j*h,-.12]],.07,c,4)};
Object.assign(RAD,{
 // SPS-29、SPS-37：驱逐舰、巡洋舰上的方床垫
 s37:(Y,q)=>{ped(Y,q,.6,.35);bed(Y,q.ft(.7,.02),2.8,3.1,.9,'#1d2022',12)},
 // SPS-43：航母、大舰上又宽又大的那面
 s43:(Y,q)=>{ped(Y,q,.9,.5);const f=q.ft(1.0,.10);mesh(Y,f,5.4,2.7,.9,q.c,18);otub(Y,f,[[-4.2,1.3,-.4],[0,1.3,-1.1],[4.2,1.3,-.4]],.10,q.c,4);otub(Y,f,[[0,.5,-1.1],[0,.3,1.7]],.09,q.c,4)},
 // SPS-30：测高用的大圆碟，喇叭从前面伸出来
 s30:(Y,q)=>{ped(Y,q,1.3,.7);const f=q.ft(2.9,.12);dish(Y,f,2.15,q.P.sup,{d:.30,ci:'#8d9393'});obox(Y,f,0,-.2,2.1,.35,.30,.5,q.c);otub(Y,f,[[0,-1.9,.3],[0,-.4,1.8]],.10,q.c,4)},
 // SPQ-5：早期「小猎犬」的制导雷达，一只大圆筒
 pq5:(Y,q)=>{Y.prism(circ(q.x,q.z,1.55,16),q.y,q.y+1.5,q.P.sup,K.PAINT,{sm:1,tp:.9});const f=q.ft(3.0,.10);otub(Y,f,[[0,0,-1.3],[0,0,.9]],1.75,q.P.sup,18);dish(Y,f,1.7,q.P.sup,{w:.75,d:.2});for(const e of[1,-1])obox(Y,f,e*1.75,-.3,-.2,.25,.9,.6,q.P.sup)},
 // Mk 25 指挥仪碟
 m25:(Y,q)=>{ped(Y,q,.5,.35);dish(Y,q.ft(1.0,.1),.78,q.P.sup)},
 // 桅顶信标：小圆筒
 ucap:(Y,q)=>{Y.prism(circ(q.x,q.z,.42,10),q.y,q.y+.75,q.c,K.PAINT,{sm:1,bot:1})}
});
const SEG={0:'abcdef',1:'bc',2:'abged',3:'abgcd',4:'fgbc',5:'afgcd',6:'afgedc',7:'abc',8:'abcdefg',9:'abcdfg'},SL={a:[-1,1,1,1],b:[1,0,1,1],c:[1,-1,1,0],d:[-1,-1,1,-1],e:[-1,-1,-1,0],f:[-1,0,-1,1],g:[-1,0,1,0]};
Object.assign(PART,{
 // 救生筏筒：沿甲板边一溜白筒子，躺在架子上。z0..z1 范围 x 横向 b 离主甲板多高（null 放甲板上） o.n 叠几层
 ulr(Y,z0,z1,x,b,o={}){const n=max(1,round((z1-z0)/1.6));for(const e of o.one?[1]:[1,-1])for(let i=0;i<n;i++){const z=mx(z0,z1,(i+.5)/n),X=e*x,y=b!=null?Y.F.fb+b:Y.y(z);for(let j=0;j<(o.n||1);j++)Y.tube([[X,y+.52+j*.64,z-.64],[X,y+.52+j*.64,z-.58],[X,y+.52+j*.64,z+.58],[X,y+.52+j*.64,z+.64]],[.20,.29,.29,.20],'#b4b9b7',8);if(Y.hi)for(const d of[-.38,.38])Y.box(X,y+.14,z+d,.30,.16,.05,GRAY)}},
 // 舷台：从船壳往外挑出去的平台，底下斜着收回来。l 半长，xi 里边 xo 外边，b 台面离主甲板多高，d 往下收多深
 uspn(Y,z,xi,xo,l,b,d=3,o={}){const P=Y.c.pl,y=Y.F.fb+b,c=min(l*.35,(xo-xi)*.6),Q=(e,x1,k,L)=>{const p=[[e*xi,z-L],[e*(x1-k),z-L],[e*x1,z-L+k],[e*x1,z+L-k],[e*(x1-k),z+L],[e*xi,z+L]];return e>0?p:p.reverse()};for(const e of o.one?[o.one]:[1,-1]){Y.prism(Q(e,xi+(xo-xi)*.16,.1,l*.72),y-d,y-.5,P.hu,K.PAINT,{U:Q(e,xo,c,l),top:0,bot:1,bc:'#3b4144'});Y.prism(Q(e,xo,c,l),y-.5,y,P.hu,K.PAINT,{tc:P.dk});if(o.bw){Y.prism(Q(e,xo,c,l),y,y+o.bw,P.hu,K.PAINT,{top:0});Y.prism(Q(e,xo-.12,c,l-.12),y,y+o.bw,P.hu,K.PAINT,{top:0,sl:0})}else if(Y.hi)Y.prail(Q(e,xo-.1,c,l-.1),y,1,0)}},
 // 燃气轮机的排气塔：方罩子上面戳出几根黑圆管。n [列,行]
 ugtu(Y,z,x,b,h,w,l,n=[2,2],o={}){const P=Y.c.pl,y=Y.F.fb+b,t=y+h,q=(W,L)=>mvx(rrect(z-L,z+L,W,.35,Y.hi?2:1),x);Y.prism(q(w,l),y-.05,t,P.sup,K.PAINT,{U:q(w*(o.tp||.86),l*(o.tp||.86)),sl:.12,tc:'#34383a'});const[a,c]=n,W=w*(o.tp||.86),L=l*(o.tp||.86),r=min(W/a,L/c)*.80,ph=o.ph||2.4;for(let i=0;i<a;i++)for(let j=0;j<c;j++){const X=x-W+(i+.5)*2*W/a,Z=z-L+(j+.5)*2*L/c;Y.prism(circ(X,Z,r,Y.hi?14:8),t-.05,t+ph,'#1a1b1c',K.PAINT,{sm:1,top:0});if(Y.hi)Y.prism(circ(X,Z,r*1.06,14),t+ph-.35,t+ph-.1,'#232526',K.PAINT,{sm:1,top:0});Y.prism(circ(X,Z,r*.92,Y.hi?14:8),t+ph-.02,t+ph,'#0b0b0b',K.PAINT,{sm:1})}Y.fn.push({x,y:t+ph,z,r:min(W,L)})},
 // 船头挡浪的舷墙
 ubwk(Y,a,b,h=1.1,b0=0){const P=Y.c.pl;Y.wall(a,b,Y.F.fb+b0,Y.F.fb+b0+h,P.hu,P.sup,K.PLATE,P.hu)},
 // 方板：平板雷达、电子战箱子。z x 位置 h 中心离主甲板多高 w v 半宽半高 yaw 朝向（度，两舷对称）tilt 往后仰
 upan(Y,z,x,h,w,v,yaw=0,tilt=0,o={}){for(const e of x&&!o.one?[1,-1]:[1]){const f=fr(e*x,Y.F.fb+h,z,yaw*D*(x?e:1),tilt);obox(Y,f,0,0,0,w,v,o.d||.10,o.c||'#9aa09f');if(Y.hi&&o.g)for(let i=1;i<o.g;i++)obox(Y,f,0,-v+2*v*i/o.g,(o.d||.10),w*.98,.025,.02,'#7f8687')}},
 // 单面八角相控阵：只贴一面墙，不左右对称
 usp1(Y,z,x,h,r,yaw=0,tilt=0){const f=fr(x,Y.F.fb+h,z,yaw*D,tilt),L=Array.from({length:8},(_,i)=>{const q=(i+.5)/8*2*PI;return[sin(q)*r,cos(q)*r]}),m=Y.m,a=f(0,0,1),b=f(0,0,0),n=[a[0]-b[0],a[1]-b[1],a[2]-b[2]];for(const[k,w,c]of[[1.09,.10,Y.c.pl.dk],[1,.16,'#a9afad']]){m.set(c,K.PAINT);const o=m.v(...f(0,0,w),...n);for(const p of L)m.v(...f(p[0]*k,p[1]*k,w),...n);for(let i=0;i<8;i++)m.I.push(o,o+1+i,o+1+(i+1)%8)}},
 // 船头的细桅：一根杆子一道横桁
 ujk(Y,z,H,w=1.6){const y=Y.y(z);Y.tube([[0,y-.05,z],[0,y+H,z]],[.20,.09],GRAY,6);Y.tube([[-w,y+H*.72,z],[w,y+H*.72,z]],.05,GRAY,4);if(Y.hi)Y.tube([[0,y+H*.72,z],[0,y,z+3.2]],.04,GRAY,3)},
 // 鞭状天线
 uwh(Y,L){if(Y.hi)for(const[z,x,b,l]of L)for(const e of x?[1,-1]:[1]){const y=b!=null?Y.F.fb+b:Y.y(z);Y.tube([[e*x,y-.05,z],[e*x,y+.5,z]],[.10,.07],GRAY,5);Y.tube([[e*x,y+.5,z],[e*x,y+l,z]],[.04,.02],GRAY,3)}},
 // 墙上的大数字（舰岛舷号）：x 面 z 中心 h 中心高（离主甲板） H 字高 e 朝哪边（1 左舷 -1 右舷）
 unum(Y,txt,z,x,h,H,e=-1){if(!Y.hi||Y.c.cw)return;/* 冷战的由 nv_num.js 按舰名画 */const S=String(txt),w=H*.27,g=H*.26,t=H*.085,y=Y.F.fb+h;[...S].forEach((c,i)=>{const u0=(i-(S.length-1)/2)*(2*w+g);for(const k of SEG[c]||''){const[a,b,A,B]=SL[k],z0=z-e*(u0+(a+A)/2*w);Y.box(x+e*.04,y+(b+B)/2*H/2,z0,.03,a===A?abs(b-B)*H/4+t:t,a===A?t:w+t,'#d6d8d3')}})},
 // 老式弹射器前头接拖索的两根角：从飞行甲板前沿往前下方伸出去 L [[x,z,长]…]
 ubrd(Y,L,h){const y=Y.F.fb+h;for(const[x,z,l=7]of L){const f=fr(x,y-.55,z,0,-.16);obox(Y,f,0,0,l/2,.75,.28,l/2,Y.c.pl.hu);if(Y.hi)for(const s of[1,-1])Y.tube([[x+s*.7,y-1.0,z+l*.5],[x+s*.5,y-3.4,z-1.2]],.10,Y.c.pl.hu,4)}},
 // 碟锥形短波天线（战列舰船头那个大笼子）
 udcn(Y,z,b,H=9){const y=b!=null?Y.F.fb+b:Y.y(z),n=Y.hi?14:7,A=[],B=[],c=GRAY;Y.tube([[0,y,z],[0,y+H,z]],[.28,.12],c,6);for(let i=0;i<n;i++){const a=i/n*2*PI;A.push([sin(a)*2.3,y+H*.62,z+cos(a)*2.3]);B.push([sin(a)*.35,y+H*.24,z+cos(a)*.35])}for(let i=0;i<n;i++){const j=(i+1)%n;Y.tube([B[i],A[i]],.035,c,3);Y.tube([A[i],[0,y+H*.66,z]],.03,c,3);Y.tube([A[i],A[j]],.05,c,3)}},
 // 方形高台、桅座：上下可以不一样大。A=[z0,z1,半宽] 底 B 顶
 utw(Y,b,h,A,B,o={}){const P=Y.c.pl,y0=Y.F.fb+b,y1=Y.F.fb+h,x=o.x||0,q=([a,c,w],r)=>mvx(rrect(a,c,w,r,Y.hi?2:1),x);Y.prism(q(A,o.r??.25),y0-.05,y1,o.c||P.sup,K.PAINT,{U:q(B,o.r??.25),sl:.05,tc:o.tc||P.dk,bot:1});if(o.rl&&Y.hi)Y.prail(q([B[0]+.1,B[1]-.1,B[2]-.1],.25),y1,1)},
 // 架空的平台（桅杆横台、天线台）：o.br 斜撑从 [x,高] 接过来
 uplt(Y,z,x,h,w,l,o={}){const P=Y.c.pl,y=Y.F.fb+h,c=o.c||P.sup;for(const e of x&&!o.one?[1,-1]:[1]){Y.prism(mvx(rrect(z-l,z+l,w,.2,1),e*x),y-.12,y,c,K.PAINT,{bot:1,tc:'#4a4f50'});if(Y.hi&&o.rl!==0)Y.prail(mvx(rrect(z-l+.1,z+l-.1,w-.1,.2,1),e*x),y,.95);if(o.br)Y.tube([[e*o.br[0],Y.F.fb+o.br[1],z],[e*x,y-.1,z]],[.16,.12],c,5)}}
});
// 四联装「捕鲸叉」（省面数的画法）：['bx','hpn',z,x,yaw,b,{us:1}]，四根带箍的圆筒架在斜架子上，盖子是暗红的
const hpq=(Y,z,x=0,yaw=0,b,o={})=>{const c=Y.c.pl.sup,el=.58,l=2.35,r=.31;for(const e of x&&!o.one?[1,-1]:[1]){const X=e*x,y=b!=null?Y.F.fb+b:Y.y(z),a=yaw*D*(x?e:1),f=fr(X,y+2.15,z,a,el),g=fr(X,y,z,a,0);tag(Y.c,'x',`bxhpn${z},${X.toFixed(2)},${b}`,[X,y+2.15,z],{yaw:a,el,rk:'hpn',n:4,ln:l*2,gap:.72,nc:2});for(const t of[-.62,.62])for(const s of[.5,-.5]){const p=f(s,-.70,t*1.9),q=g(s,0,t*1.9*cos(el));Y.tube([[q[0],y-.05,q[2]],p],.08,c,4)}obox(Y,f,0,-.72,0,.62,.06,1.35,c);for(const u of[-.36,.36])for(const v of[-.36,.36]){otub(Y,f,Y.hi?[[u,v,-l],[u,v,1.0],[u,v,1.05],[u,v,1.3],[u,v,1.35],[u,v,l]]:[[u,v,-l],[u,v,l]],Y.hi?[r,r,r*1.14,r*1.14,r,r]:r,c,Y.hi?9:5);if(Y.hi)otub(Y,f,[[u,v,l],[u,v,l+.05]],r*.98,'#7a4a44',9)}}};
// 从别的发射架上打出去的导弹：Mk 13 打捕鲸叉、Mk 26 打阿斯洛克。lay 里写 ['bx','hpn_via',z,x,yaw,b]，不画东西，只告诉规则从哪儿飞出去
const bx0=PART.bx;PART.bx=function(Y,k,...a){if(/_via$/.test(k))return;if(k==='hpn'&&a[4]?.us)return hpq(Y,...a);return bx0.call(PART,Y,k,...a)};
// 鱼雷管藏在舷门里的：['t3',z,x,朝向,b,0]，只画一扇门
const t30=PART.t3;PART.t3=function(Y,z,x,dir,b,n){if(n===0){for(const e of[1,-1])Y.box(e*(x+.02),Y.F.fb+(b||0)+1.1,z,.04,.75,1.5,'#6b7274');return}return t30.call(PART,Y,z,x,dir,b,n)};
