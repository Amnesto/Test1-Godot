// 只给 nv_cwgb.js 用的特殊零件（桅塔、特别的雷达、发射架）。注册到 PART 上，写法照 nv_iron10.js。名字都以 g 开头
import {PART} from './nv_iron.js';import {K,tag} from './nv_ship.js';import {circ,rrect,mx} from './nv_yard.js';import {foot} from './nv_sit.js';
import {RAD,fr,obox,otub,ball,dish,mesh} from './nv_iron10.js';
const {sin,cos,min,max,abs,PI,round,hypot}=Math,D=PI/180,GRAY='#3a3f42',BK='#17181a',DK='#0b0c0d',WT='#c9ccc6',mvx=(P,x)=>x?P.map(p=>[p[0]+x,p[1]]):P;
// 四边形，按外法线的大方向自己排顺序
const qd=(m,a,b,c,d,o)=>{const u=[b[0]-a[0],b[1]-a[1],b[2]-a[2]],v=[d[0]-a[0],d[1]-a[1],d[2]-a[2]],n=[u[1]*v[2]-u[2]*v[1],u[2]*v[0]-u[0]*v[2],u[0]*v[1]-u[1]*v[0]];n[0]*o[0]+n[1]*o[1]+n[2]*o[2]>=0?m.quad(a,b,c,d):m.quad(d,c,b,a)};
// 跟哪根桅一起倒
const fall=(Y,z,x,y0)=>{const s=(Y.c.ms||[]).find(q=>abs(q.z-z)<.7&&abs((q.x||0)-x)<.7);if(s){Y.m.m=[s.i,1,0];s.dk0=y0+.1}return s};
Object.assign(RAD,{
 // 965 型远程对空警戒的“床架”：八列笼子，q.o.dbl 上下两层（AKE-2）。比 r965 省面
 g965:(Y,q)=>{Y.prism(circ(q.x,q.z,.42,Y.hi?10:6),q.y-.05,q.y+.7,q.P.sup,K.PAINT,{sm:1,tp:.8});const N=q.o.dbl?2:1,hi=Y.hi;for(let j=0;j<N;j++){const f=q.ft(.75+j*2.15,0);for(let i=0;i<8;i++){const u=(i-3.5)*1.0;for(const v of[.45,1.35]){obox(Y,f,u,v,.42,.025,.10,.46,q.c);if(hi){obox(Y,f,u,v,.10,.16,.30,.02,q.c);obox(Y,f,u,v,.62,.14,.26,.02,q.c)}}if(hi)obox(Y,f,u,.9,-.03,.03,.95,.03,q.c)}for(const v of hi?[0,.9,1.8]:[.3,1.5])otub(Y,f,[[-3.75,v,-.04],[3.75,v,-.04]],.05,q.c,4)}if(N>1)otub(Y,q.ft(.7,0),[[0,0,-.3],[0,4.0,-.3]],.14,q.c,5)},
 // 960 型米波对空警戒：一个打了叉的框子
 g960:(Y,q)=>{Y.prism(circ(q.x,q.z,.32,Y.hi?10:6),q.y-.05,q.y+.6,q.P.sup,K.PAINT,{sm:1,tp:.8});const f=q.ft(.6,0),W=2.6,H=2.5;for(const w of[-.45,.45]){for(const v of[0,H/2,H])otub(Y,f,[[-W,v,w],[W,v,w]],.05,q.c,3);for(const u of[-W,0,W])otub(Y,f,[[u,0,w],[u,H,w]],.05,q.c,3);if(Y.hi)for(const e of[1,-1]){otub(Y,f,[[0,0,w],[e*W,H,w]],.04,q.c,3);otub(Y,f,[[0,H,w],[e*W,0,w]],.04,q.c,3)}}if(Y.hi)for(const u of[-W,W])for(const v of[0,H])otub(Y,f,[[u,v,-.45],[u,v,.45]],.04,q.c,3)},
 // 909 型照射雷达的大圆罩：下半截直筒，上半截半球
 g909:(Y,q)=>{const r=2.25,c='#d4d6d0';Y.prism(circ(q.x,q.z,1.5,Y.hi?14:8),q.y-.05,q.y+.4,q.P.sup,K.PAINT,{sm:1});Y.prism(circ(q.x,q.z,r,Y.hi?20:10),q.y+.38,q.y+2.35,c,K.PAINT,{sm:1,bot:1});ball(Y,q.x,q.y+2.3,q.z,r,c)},
 // 293 型对空对海搜索：扁扁一块“奶酪”
 g293:(Y,q)=>{Y.prism(circ(q.x,q.z,.32,10),q.y-.05,q.y+.5,q.P.sup,K.PAINT,{sm:1,tp:.8});const f=q.ft(.85,.06);obox(Y,f,0,0,0,1.75,.34,.42,'#8d9393');obox(Y,f,0,0,.44,1.62,.24,.03,GRAY)},
 // 277、278 型测高：点头的小碟
 g277:(Y,q)=>{Y.prism(circ(q.x,q.z,.42,10),q.y-.05,q.y+.8,q.P.sup,K.PAINT,{sm:1,tp:.8});dish(Y,q.ft(1.45,.12),.95,q.P.sup,{d:.25})}
});
Object.assign(PART,{
 // 英国烟囱：椭圆筒，往上略收、可以后倾，黑帽子；o.dm 顶上再拱起一个圆帽（利安德级、郡级那种） o.rk 顶比底往前（负是往后）偏多少 o.cap 黑边高
 gf(Y,z,x,h,r,rz,b=0,o={}){const P=Y.c.pl,y=Y.F.fb+b-.05,t=Y.F.fb+h,n=Y.hi?24:11,ch=o.cap??1.0,rk=o.rk||0,tp=o.tp??.9,f=1-ch/(t-y),w=s=>mx(1,tp,s),E=(k,s,c=0)=>circ(x,z+rk*s,r*k+c,n,rz*k+c),c=o.c||P.fun||P.sup;
  Y.prism(E(1,0),y,mx(y,t,f),c,K.PAINT,{U:E(w(f),f),sm:1,top:0,sl:.04});if(ch>0)Y.prism(E(w(f),f,.05),mx(y,t,f)-.02,t,o.cc||BK,K.PAINT,{U:E(tp,1,.05),sm:1,bot:1,tc:DK});else Y.prism(E(tp,1,.02),t-.2,t,c,K.PAINT,{sm:1,tc:DK});
  if(o.dm){const N=Y.hi?4:2;for(let i=0;i<N;i++){const a=i/N*PI/2*.86,q=(i+1)/N*PI/2*.86;Y.prism(E(tp*cos(a),1,.03),t+o.dm*sin(a),t+o.dm*sin(q),BK,K.PAINT,{U:E(tp*cos(q),1,.03),sm:1,sl:sin(q)*1.4,top:i===N-1?1:0,tc:DK})}}else if(Y.hi)for(const s of[-.42,.42])Y.tube([[x,t-.1,z+rk+s*rz],[x,t+.35,z+rk+s*rz]],min(r,rz)*.42,'#1c1d1f',10);
  if(Y.hi){for(const s of[1,-1])Y.tube([[x+s*r*.4,y,z+rz*1.02],[x+s*r*.38,mx(y,t,.96),z+rk+rz*tp*1.0]],.07,c,5);Y.prism(E(w(.45),.45,.05),mx(y,t,.45)-.06,mx(y,t,.45)+.06,c,K.PAINT,{sm:1,bot:1})}Y.fn.push({x,y:t+(o.dm||0),z:z+rk,r:(r+rz)/2})},
 // 艏楼斜坡：主甲板从 s0（-1 船尾到 1 船头）往前慢慢抬起 h 米，到 s1 接上 rd 里抬高的那一段（惠特比级、利安德级船头的折线）
 gwd(Y,s0,s1,h){const{F,m,hi}=Y,P=Y.c.pl,n=hi?8:4,L=[],z0=s0*F.L2,z1=s1*F.L2;for(let i=0;i<=n;i++){const t=i/n,s=mx(s0,s1,t);L.push([s,h*t*t*(3-2*t)])}for(const e of[1,-1]){m.set(P.hu,K.PLATE);const o=m.n;for(const[s,k]of L)for(const q of[0,k]){const p=F.at(s,F.fb+q,e),N=F.nrm(s,F.fb,e);m.v(p[0],p[1],p[2],...N,p[2],F.fb+q)}for(let i=0;i<n;i++){const a=o+i*2;m.q(a,a+1,a+3,a+2)}}m.set(P.dk,K.PAINT);const o=m.n;for(const[s,k]of L){const p=F.at(s,F.fb+k,1),w=p[0]-.05;for(const x of[-1,0,1])m.v(x*w,p[1]+.05*(1-x*x)+.01,p[2],0,1,-h/(z1-z0),x*w,p[2])}for(let i=0;i<n;i++)for(let j=0;j<2;j++){const a=o+i*3+j;m.q(a,a+3,a+4,a+1)}
  for(let i=0;i<n;i++){F.lv.push([L[i][0],L[i+1][0],F.fb+(L[i][1]+L[i+1][1])/2]);if(hi)for(const e of[1,-1]){const a=F.at(L[i][0],F.fb+L[i][1],e),b=F.at(L[i+1][0],F.fb+L[i+1][1],e);a[0]-=e*.1;b[0]-=e*.1;for(const g of[.5,1])Y.line([a[0],a[1]+g,a[2]],[b[0],b[1]+g,b[2]],.022);Y.line(b,[b[0],b[1]+1,b[2]],.035)}}},
 // 侧面轮廓拉出来的块：P=[[z,h]…] 一圈（高度离主甲板），w 半宽，o.w2 顶上半宽 o.x 横向 o.c 颜色 o.tc 朝上的面的颜色
 gex(Y,Q,w,o={}){const m=Y.m,P=Y.c.pl,x0=o.x||0,c=o.c||P.sup,lo=min(...Q.map(q=>q[1])),hi=max(...Q.map(q=>q[1])),wd=h=>mx(w,o.w2??w,(h-lo)/(hi-lo||1)),y=Y.F.fb,cz=Q.reduce((a,q)=>a+q[0],0)/Q.length,ch=Q.reduce((a,q)=>a+q[1],0)/Q.length,n=Q.length;for(const[X]of o.x&&!o.one?[[x0],[-x0]]:[[x0]]){for(let i=0;i<n;i++){const a=Q[i],b=Q[(i+1)%n],L=hypot(b[0]-a[0],b[1]-a[1]);if(L<.01)continue;let ny=(b[0]-a[0])/L,nz=-(b[1]-a[1])/L;if(ny*((a[1]+b[1])/2-ch)+nz*((a[0]+b[0])/2-cz)<0){ny=-ny;nz=-nz}m.set(ny>.6?(o.tc||P.dk):c,K.PAINT);const wa=wd(a[1]),wb=wd(b[1]);qd(m,[X-wa,y+a[1],a[0]],[X+wa,y+a[1],a[0]],[X+wb,y+b[1],b[0]],[X-wb,y+b[1],b[0]],[0,ny,nz])}for(const e of[1,-1]){m.set(c,K.PAINT);const f=m.v(X+e*wd(ch),y+ch,cz,e,.1,0),o0=m.n;for(const q of Q)m.v(X+e*wd(q[1]),y+q[1],q[0],e,.1,0,q[0],q[1]);let A=0;for(let i=0;i<n;i++){const a=Q[i],b=Q[(i+1)%n];A+=a[0]*b[1]-b[0]*a[1]}for(let i=0;i<n;i++){const j=(i+1)%n;(A>0)===(e>0)?m.I.push(f,o0+j,o0+i):m.I.push(f,o0+i,o0+j)}}}},
 // 钢板桅塔：底 A=[z0,z1,半宽] 顶 B，o.bk 从多高往上刷黑，o.pf 平台 [[高,半宽,半长]…]，o.yd 横桁 [[高,半宽]…]；和同一位置的桅一起倒
 gma(Y,b,h,A,B,o={}){const m=Y.m,mk=m.m,P=Y.c.pl,fb=Y.F.fb,x=o.x||0,zc=(A[0]+A[1])/2,zt=(B[0]+B[1])/2;fall(Y,zt,x,fb+b);const c=o.c||P.sup,q=t=>mvx(rrect(mx(A[0],B[0],t),mx(A[1],B[1],t),mx(A[2],B[2],t),mx(A[2],B[2],t)*(o.r??.45),Y.hi?3:1),x),bk=o.bk!=null?(o.bk-b)/(h-b):1;if(bk>0)Y.prism(q(0),fb+b-.05,fb+mx(b,h,bk),c,K.PAINT,{U:q(bk),sm:1,sl:.05,tc:P.dk});if(bk<1)Y.prism(q(max(0,bk)),fb+mx(b,h,max(0,bk))-.01,fb+h,BK,K.PAINT,{U:q(1),sm:1,sl:.05,tc:BK});
  for(const[H,w,l,dz=0]of o.pf||[]){const z=mx(zc,zt,(H-b)/(h-b))+dz,L=mvx(rrect(z-l,z+l,w,min(w,l)*.5,Y.hi?3:1),x);Y.prism(L,fb+H-.12,fb+H,c,K.PAINT,{bot:1,sm:1});if(Y.hi)Y.prail(L.filter((_,i)=>i%2===0),fb+H,.95,1)}
  for(const[H,w]of o.yd||[]){const z=mx(zc,zt,(H-b)/(h-b)),C=H>(o.bk??99)?BK:c;for(const e of[1,-1]){Y.tube([[x,fb+H,z],[x+e*w,fb+H+.35,z]],[.13,.07],C,5);if(Y.hi){Y.tube([[x+e*w*.6,fb+H-.1,z],[x+e*w*.6,fb+H+1.5,z]],.045,C,4);Y.tube([[x+e*w,fb+H-.7,z],[x+e*w,fb+H+1.5,z]],.07,C,5)}}}m.m=mk},
 // 上层建筑各层露天的顶面刷成甲板色（参数和 blk 一样，紧跟在 blk 后面）
 grf(Y,z,b,L,o={}){let y=Y.F.fb+b;const x=o.x||0;for(const[w,bk,f,h,fl=0,r=1.1]of L){y+=h;if(h<1.4)continue;Y.prism(fl&4?circ(x,z+(f-bk)/2,w-.12,Y.hi?20:10,(f+bk)/2-.12):mvx(rrect(z-bk+.12,z+f-.12,(fl&8?w*.86:w)-.12,r,Y.hi?2:1),x),y+.02,y+.05,Y.c.pl.dk,K.PAINT,{})}},
 // 刷黑的桁架桅（参数同 lm）
 glm(Y,...a){const P=Y.c.pl,q=P.mast;P.mast=BK;PART.lm(Y,...a);P.mast=q},
 // 救生筏筒：沿甲板边一溜，躺在架子上。z0..z1 范围 x 横向 b 离主甲板多高（null 放甲板上） o.n 叠几层
 glr(Y,z0,z1,x,b,o={}){const n=max(1,round((z1-z0)/1.65)),N=o.n||1;for(const e of o.one?[1]:[1,-1]){const X=e*x;if(!Y.hi){const z=(z0+z1)/2,y=b!=null?Y.F.fb+b:Y.y(z);Y.box(X,y+.2+N*.33,z,.26,N*.33,(z1-z0)/2-.1,WT);continue}for(let i=0;i<n;i++){const z=mx(z0,z1,(i+.5)/n),y=b!=null?Y.F.fb+b:Y.y(z);for(let j=0;j<N;j++)Y.tube([[X,y+.52+j*.66,z-.68],[X,y+.52+j*.66,z+.68]],[.30,.30],WT,8);Y.box(X,y+.08+N*.30-.3,z,.34,.14+N*.30-.3,.07,GRAY)}}},
 // 舷台：从船壳往外挑出去的平台，底下斜着收回来。l 半长 xi 里边 xo 外边 b 台面离主甲板多高 d 往下收多深 o.bw 围板高 o.one 只要一边（1 左舷 -1 右舷）
 gsp(Y,z,xi,xo,l,b,d=3,o={}){const P=Y.c.pl,y=Y.F.fb+b,c=min(l*.35,(xo-xi)*.6),Q=(e,x1,k,L)=>{const p=[[e*xi,z-L],[e*(x1-k),z-L],[e*x1,z-L+k],[e*x1,z+L-k],[e*(x1-k),z+L],[e*xi,z+L]];return e>0?p:p.reverse()};for(const e of o.one?[o.one]:[1,-1]){Y.prism(Q(e,xi+(xo-xi)*.12,.05,l*.8),y-d,y-.4,P.hu,K.PAINT,{U:Q(e,xo,c,l),top:0,bot:1,bc:'#3b4144'});Y.prism(Q(e,xo,c,l),y-.42,y,P.hu,K.PAINT,{tc:P.dk});if(o.bw){Y.prism(Q(e,xo,c,l),y,y+o.bw,P.hu,K.PAINT,{top:0});Y.prism(Q(e,xo-.10,c,l-.10),y,y+o.bw,P.hu,K.PAINT,{top:0,sl:0})}else if(Y.hi)Y.prail(Q(e,xo-.1,c,l-.1),y,1,0)}},
 // 航母尾部、船头的圆边：飞行甲板端头往下卷一圈。z 端头 xs 右舷 xp 左舷宽 h 甲板离主甲板多高 R 半径 dir 朝向（-1 船尾，1 船头）
 grd(Y,z,xs,xp,h,R,dir=-1,o={}){const m=Y.m,P=Y.c.pl,n=Y.hi?6:3,y=Y.F.fb+h,A=i=>{const a=i/n*(o.a??80)*D;return[z+dir*R*sin(a),y-R*(1-cos(a)),cos(a),dir*sin(a)]};for(let i=0;i<n;i++){const a=A(i),b=A(i+1);m.set(o.c||(i<n/2?P.dk:P.hu),K.PAINT);qd(m,[-xs,a[1],a[0]],[xp,a[1],a[0]],[xp,b[1],b[0]],[-xs,b[1],b[0]],[0,a[2],a[3]]);m.set(P.hu,K.PAINT);for(const[X,e]of[[-xs,-1],[xp,1]])qd(m,[X,a[1],a[0]],[X,b[1],b[0]],[X,b[1],z-dir*.4],[X,a[1],z-dir*.4],[e,0,0])}const b=A(n);m.set('#3b4144',K.PAINT);qd(m,[-xs,b[1],b[0]],[xp,b[1],b[0]],[xp,b[1],z-dir*.4],[-xs,b[1],z-dir*.4],[0,-1,0])},
 // 甲板上的一个大字母（英国航母一舰一个字）：[[x0,z0,x1,z1]…] 单位是字高的一半
 glt(Y,ch,z,x,h,H=9){if(!Y.hi)return;const S={H:[[-.55,-1,-.55,1],[.55,-1,.55,1],[-.55,0,.55,0]],N:[[-.55,-1,-.55,1],[.55,-1,.55,1],[-.55,1,.55,-1]],E:[[-.55,-1,-.55,1],[-.55,1,.55,1],[-.55,0,.4,0],[-.55,-1,.55,-1]],V:[[-.6,1,0,-1],[.6,1,0,-1]]}[ch]||[],y=Y.F.fb+h+.03,k=H/2;for(const[a,b,c,d]of S){const x0=x-a*k,x1=x-c*k,z0=z+b*k,z1=z+d*k,l=hypot(x1-x0,z1-z0)/2;Y.box((x0+x1)/2,y,(z0+z1)/2,.5,.012,l+.3,'#c3c4bd',K.PAINT,Math.atan2(x1-x0,z1-z0))}},
 // 深弹炮井：甲板上挖的一个方坑（画成黑底加围板），坑里另放 rb
 gwl(Y,z,l,w,b){const y=b!=null?Y.F.fb+b:Y.y(z);Y.prism(rrect(z-l,z+l,w,.3,1),y-.02,y+.04,'#22272a',K.PAINT,{});for(const[X,Z,a,c]of[[w,z,.06,l],[-w,z,.06,l],[0,z+l,w,.06],[0,z-l,w,.06]])Y.box(X,y+.22,Z,a,.24,c,Y.c.pl.sup)},
 // “鱿鱼”深弹炮：三根短粗炮管斜指前上方
 gsq(Y,z,x=0,b,dir=0){const P=Y.c.pl,y=b!=null?Y.F.fb+b:Y.y(z);tag(Y.c,'x',`gsq${z},${x}`,[x,y+.75,z],{yaw:dir*D,el:.78,rk:'gsq',n:3,ln:1.35,gap:.55});Y.box(x,y+.18,z,.95,.2,1.2,P.sup);for(let i=-1;i<2;i++){const f=fr(x+i*.55,y+.75,z+(i-0)*.35,dir*D,.78);otub(Y,f,[[0,0,-.6],[0,0,1.35]],.24,P.sup,Y.hi?10:6);if(Y.hi)otub(Y,f,[[0,0,1.36],[0,0,1.37]],.18,DK,8);Y.box(x+i*.55,y+.45,z+i*.35,.08,.45,.3,P.sup)}},
 // 拖曳变深声呐：艉板上的吊架和拖体
 gvd(Y,z,b){const P=Y.c.pl,y=b!=null?Y.F.fb+b:Y.y(z);for(const e of[1,-1]){Y.tube([[e*1.35,y-.05,z+1.6],[e*1.35,y+2.3,z-.6]],.13,P.sup,5);Y.tube([[e*1.35,y-.05,z-1.0],[e*1.35,y+2.3,z-.6]],.11,P.sup,5)}Y.tube([[-1.4,y+2.3,z-.6],[1.4,y+2.3,z-.6]],.12,P.sup,5);Y.tube([[-.9,y+.8,z+1.2],[.9,y+.8,z+1.2]],.62,'#4a5054',10);Y.box(0,y+.4,z+1.2,1.2,.45,.35,P.sup);Y.tube([[0,y+1.5,z-2.2],[0,y+1.5,z-1.5],[0,y+1.5,z+.1],[0,y+1.5,z+.6]],[.05,.42,.42,.1],'#8c9396',8);Y.tube([[0,y+1.7,z-.6],[0,y+2.3,z-.6]],.06,GRAY,4)},
 // 卫星天线罩、干扰机这类小白球：L [[z,x,高,半径]…]
 gsc(Y,L,c='#c6c9c3'){for(const[z,x,h,r]of L)for(const e of x?[1,-1]:[1]){const y=Y.F.fb+h,b=foot(Y.m,e*x,z,y+.3);if(b!=null&&y-b>.08&&y-b<6)Y.tube([[e*x,b-.05,z],[e*x,y+r*.4,z]],[r*.5,r*.35],Y.c.pl.sup,8);ball(Y,e*x,y+r,z,r,c)}},
 // 鞭状天线：L [[z,x,底高,长]…]
 gwh(Y,L){if(Y.hi)for(const[z,x,b,l]of L)for(const e of x?[1,-1]:[1]){const y=b!=null?Y.F.fb+b:Y.y(z);Y.tube([[e*x,y-.05,z],[e*x,y+.5,z]],[.10,.07],GRAY,5);Y.tube([[e*x,y+.5,z],[e*x,y+l,z]],[.04,.02],GRAY,3)}},
 // 小艇的敞篷指挥台：一圈齐腰高的围壁
 gcp(Y,z,b,w,bk,f,h,rr=.6){const P=Y.c.pl,y=Y.F.fb+b,n=Y.hi?3:1;Y.prism(rrect(z-bk,z+f,w,rr,n),y-.03,y+h,P.sup,K.PAINT,{sm:1,top:0});Y.prism(rrect(z-bk+.09,z+f-.09,w-.09,rr,n),y+.02,y+h,P.sup,K.PAINT,{sm:1,top:0,sl:0});if(Y.hi){Y.box(0,y+.45,z+f-.45,w*.55,.42,.20,P.sup);Y.box(0,y+.90,z+f-.45,w*.40,.04,.14,'#15191b')}},
 // 艉板上的排气口 L [[x,离水面多高]…]
 gxh(Y,L,z,r=.34){for(const[x,q]of L)for(const e of x?[1,-1]:[1]){Y.tube([[e*x,q,z+.7],[e*x,q,z]],[r,r],'#50585b',Y.hi?12:7);Y.tube([[e*x,q,z+.2],[e*x,q,z-.015]],[r*.8,r*.8],'#0d0f10',Y.hi?12:7)}},
 // 舷侧的开口（小艇舱、系泊甲板、舷窗门）：贴着外板的黑洞加一圈框。L [[z,离水面多高,半长,半高]…] o.one 只要一边
 gop(Y,L,o={}){const{F,m,hi}=Y;for(const[z,q,l,h]of L)for(const e of o.one?[o.one]:[1,-1]){const n=hi?max(2,round(l/1.1)):1,at=(u,v,k)=>{const zz=z+u,s=F.sAt(zz,q),p=F.at(s,q+v,e),N=F.nrm(s,q+v,e);return[p[0]+N[0]*k,p[1],p[2]+N[2]*k]};const st=(l,h,k,c)=>{m.set(c,K.PAINT);for(let i=0;i<n;i++){const a=-l+2*l*i/n,b=-l+2*l*(i+1)/n;qd(m,at(a,-h,k),at(b,-h,k),at(b,0,k),at(a,0,k),[e,0,0]);qd(m,at(a,0,k),at(b,0,k),at(b,h,k),at(a,h,k),[e,0,0])}};st(l+.18,h+.18,.09,Y.c.pl.sup);st(l,h,.14,'#262c2f')}},
 // 核潜艇的上层建筑：窄窄一条平背，顺着艇壳的背线走，两头收进艇壳。s0..s1 范围 w 半宽 h 高
 gcs(Y,s0,s1,w,h){const{c,F,m,hi}=Y,P=c.pl,R=c.nk.rv,n=hi?22:8,o=m.n,R4=[];m.set(P.hu,K.PAINT);for(let i=0;i<=n;i++){const t=i/n,s=mx(s0,s1,t),p=F.npr(s),k=min(1,min(t/.10,(1-t)/.14)),f=Math.sqrt(k*(2-k)),W=w*(.25+.75*f),y=F.nyc+R*p,yt=y+h*f-.02,yb=F.nyc+R*p*Math.sqrt(max(0,1-(W/(F.B2*p))**2))-.12;R4.push([s*F.L2,W,yb,yt])}
  const V=(a,b)=>{const u=m.n;for(const[z,W,yb,yt]of R4){const pt=[[W,yb],[W,yt-.18],[W-.2,yt],[0,yt+.03],[-W+.2,yt],[-W,yt-.18],[-W,yb]],nr=[[1,0],[1,.4],[.4,1],[0,1],[-.4,1],[-1,.4],[-1,0]];for(let j=a;j<=b;j++)m.v(pt[j][0],pt[j][1],z,nr[j][0],nr[j][1],0,z,j)}const q=b-a+1;for(let i=0;i<n;i++)for(let j=0;j<b-a;j++){const k=u+i*q+j;m.q(k,k+q,k+q+1,k+1)}};V(0,6);
  F.lv.push([s0+.05*(s1-s0),s1-.07*(s1-s0),F.fb+h]);if(hi)for(let i=2;i<n*2-2;i++){const t=i/n/2,z=mx(s0,s1,t)*F.L2,a=R4[Math.floor(t*n)],b=R4[Math.ceil(t*n)],W=max(a[1],b[1]),y=(a[3]+b[3])/2;for(const e of[1,-1])Y.box(e*(W+.0),y-h*.55,z,.02,.08,.40,'#0c0e0f')}},
 // 常规潜艇：艇艏甲板上的声呐罩。z 中心 l 半长 w 半宽 h 高
 gsd(Y,z,l,w,h,o={}){const P=Y.c.pl,y=Y.y(z)-.15,E=k=>circ(0,z,w*k,Y.hi?20:10,l*k);Y.prism(E(1),y,y+h*.72,P.sup,K.PAINT,{sm:1,top:0});for(let i=0;i<3;i++){const a=i/3*PI/2,b=(i+1)/3*PI/2,k=u=>.62+.38*cos(u);Y.prism(E(k(a)),y+h*(.72+.28*sin(a)),y+h*(.72+.28*sin(b)),P.sup,K.PAINT,{U:E(k(b)),sm:1,sl:.9,top:i===2?1:0})}},
 // 收起来的艏水平舵：竖着折在艇壳两边
 gbp(Y,z,x,h,l=1.6,H=2.0){for(const e of[1,-1]){const y=Y.F.fb+h;Y.box(e*x,y+H/2,z,.10,H/2,l/2,Y.c.pl.sup)}}
});
export {qd,fall};
