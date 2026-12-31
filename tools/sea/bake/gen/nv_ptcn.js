// 只给 nv_cwcn.js 用的特殊零件：小艇的实心桅、甲板鱼雷管、后倾的扁烟囱、苏式柴电潜艇的围壳和流水孔、朱丽叶级的导弹筒、中国炮塔。注册到 PART、GM、RAD 上，写法照 nv_iron10.js
import {PART} from './nv_iron.js';import {K,ma,tag} from './nv_ship.js';import {circ,rrect,mx} from './nv_yard.js';import {foot} from './nv_sit.js';
import {GM,RAD,fr,obox,otub,ball,dish,mesh} from './nv_iron10.js';
const {sin,cos,min,max,abs,PI,round,hypot,atan2,pow,sqrt}=Math,D=PI/180,GRAY='#3a3f42',DK='#0b0c0d',WIN='#14191c';
const sd=(x,o)=>x&&!o?.one?[1,-1]:[1],mvx=(P,x)=>x?P.map(p=>[p[0]+x,p[1]]):P;
const ped=(Y,q,h,r)=>Y.prism(circ(q.x,q.z,r,Y.hi?12:7),q.y-.05,q.y+h,q.P.sup,K.PAINT,{sm:1,tp:.8});
// ---------- 炮塔：[高, 后, 前, 半宽, 圆角]，以座圈半径为 1 ----------
Object.assign(GM,{
 // 旅大的双联 130：又长又圆，前脸往后斜
 c13:[[0,-1.55,1.0,1.02,.55],[.70,-1.60,1.12,1.02,.55],[1.10,-1.45,.72,.90,.5],[1.28,-1.15,.30,.66,.4]],
 // 仿苏的单管 100：方头方脑的厚护盾，前脸往后斜
 c10:[[0,-1.0,1.0,.96,.22],[.78,-1.05,1.18,.96,.26],[1.26,-.88,.62,.84,.22],[1.38,-.66,.36,.66,.2]],
 // 苏联老 130 单管炮：矮一点、后背敞着的护盾
 c1s:[[0,-.78,1.0,.95,.18],[.62,-.80,1.16,.95,.24],[1.22,-.66,.72,.86,.20],[1.34,-.50,.45,.70,.18]],
 // 鹰潭号的双联 100：大方炮塔
 c79:[[0,-1.45,1.05,1.06,.30],[.95,-1.45,1.10,1.06,.32],[1.38,-1.25,.50,.84,.25]],
 // 仿 AK-230
 c30:[[0,-1,1,1,1],[.75,-1,1,1,1],[1.15,-.82,.82,.84,.82],[1.42,-.42,.42,.44,.42]]});
Object.assign(PART,{
 // 小艇的实心桅：b 底高 h 顶高（离主甲板）r 底半径。rk 顶往后倒多少 r1 顶半径 pf [[几成高,半径]] 圆台 ya [[几成高,半长]] 横桁 st [[脚离桅多远,接在几成高]] 斜撑。z 和 c.ms 里某根一样就跟着它倒
 cmast(Y,z,b,h,r=.3,o={}){const P=Y.c.pl,m=Y.m,mk=m.m,ms=(Y.c.ms||[]).find(q=>abs(q.z-z)<.6),Y0=Y.F.fb+b,y1=Y.F.fb+h,c=o.c||P.mast||P.sup,y0=foot(m,0,z,Y0+.4)??Y0,at=t=>[0,mx(y0,y1,t),z-(o.rk||0)*t],r1=o.r1??r*.6,n=Y.hi?10:6;const ft=(o.st||[]).map(([d,t])=>[d,t,foot(m,0,z+d,Y0+1.6)??Y0]);if(ms){m.m=ma(Y.c.ms.indexOf(ms),ms.i,1);ms.dk0=y0+.1}
  Y.tube([[0,y0-.1,z],at(.5),at(1)],[r,mx(r,r1,.5),r1],c,n);for(const[d,t,f]of ft)Y.tube([[0,f-.1,z+d],at(t)],[r*.62,r*.5],c,n-2);
  for(const[t,R]of o.pf||[]){const q=at(t);Y.prism(circ(0,q[2],R,Y.hi?14:8),q[1]-.05,q[1]+.05,c,K.PAINT,{sm:1,bot:1,tc:'#565d60'});if(Y.hi&&R>.7)Y.prail(circ(0,q[2],R*.95,8),q[1]+.05,.9)}
  for(const[t,w,k]of o.ya||[]){const q=at(t);Y.tube([[-w,q[1],q[2]],[0,q[1]+.05,q[2]],[w,q[1],q[2]]],[.035,.06,.035],c,4);if(Y.hi){if(k)for(const e of[1,-1]){/* 桁架支臂：头上竖着敌我识别天线 */Y.tube([[0,q[1]-k,q[2]],[e*w,q[1]-.02,q[2]]],.035,c,3);for(let i=1;i<4;i++)Y.tube([[e*w*i/4,q[1],q[2]],[e*w*(i-.5)/4,q[1]-k*(1-(i-.5)/4),q[2]]],.022,c,3);Y.tube([[e*w,q[1]-.1,q[2]],[e*w,q[1]+1.1,q[2]]],[.05,.03],c,4)}else for(const e of[1,-1])Y.tube([[e*w*.8,q[1]-.02,q[2]],[e*w*.8,q[1]+.5,q[2]]],.03,c,3)}}m.m=mk},
 // 甲板两舷固定的 533 毫米鱼雷管：l 长 r 半径 yaw 往外张几度 o.b 座高 o.el 仰角 o.cp 管口盖的颜色
 ctt(Y,z,x,yaw=3,o={}){const P=Y.c.pl,l=(o.l||7.2)/2,r=o.r||.36,c=o.c||P.sup,n=Y.hi?12:7;for(const e of sd(x,o)){const X=e*x,y=(o.b!=null?Y.F.fb+o.b:Y.y(z)),el=(o.el??2)*D,H=.32+r+sin(el)*l,f=fr(X,y+H,z,yaw*D*e,el);tag(Y.c,'x',`ctt${z},${X.toFixed(2)}`,[X,y+H,z],{yaw:yaw*D*e,el,rk:'ctt',n:1,ln:l,gap:0});
  otub(Y,f,[[0,0,-l-.42],[0,0,-l-.25],[0,0,-l],[0,0,-l*.55],[0,0,-l*.54],[0,0,l*.9],[0,0,l]],[r*.45,r*.95,r*1.12,r*1.12,r,r,r*1.08],c,n);otub(Y,f,[[0,0,l],[0,0,l+.05],[0,0,l+.10]],[r*.98,r*.98,r*.5],o.cp||DK,n);
  if(Y.hi){for(const t of[-.30,.05,.42,.80])otub(Y,f,[[0,0,t*l-.05],[0,0,t*l+.05]],[r*1.08,r*1.08],c,n);otub(Y,f,[[r*.6,r*.95,-l*.9],[r*.6,r*.95,l*.2]],.045,c,4);/* 管口上沿伸出来的勺 */obox(Y,f,0,r*.98,l+.30,r*.62,.03,.32,c)}
  for(const t of[-.72,0,.70]){const p=f(0,-r*.6,t*l),b=foot(Y.m,p[0],p[2],p[1])??y;Y.box(p[0],(p[1]+b)/2,p[2],r*.75,max(.05,(p[1]-b)/2+.04),.14,c,K.PAINT,yaw*D*e)}}},
 // 扁圆烟囱：z x 顶高 半宽 半长 底高；rk 顶往后倒多少 cp 黑帽多高 fl 帽子外扩 tp 收分
 cfun(Y,z,x,h,w,l,b=0,o={}){const P=Y.c.pl,y=Y.F.fb+b,t=Y.F.fb+h,rk=o.rk??1.2,cp=o.cp??1.1,tp=o.tp??.92,c=o.c||P.fun||P.sup,n=Y.hi?22:10,q=(k,s)=>circ(x,z-rk*s,w*k,n,l*k),s1=1-cp/(h-b);Y.prism(q(1.10,0),y-.1,y+.45,c,K.PAINT,{sm:1});Y.prism(q(1,0),y,t-cp,c,K.PAINT,{U:q(tp,s1),sm:1,sl:.05,top:0});
  const u=q(tp,s1),v=q(tp*(o.fl??1.10),1).map(p=>[p[0],p[1]]);Y.prism(q(tp*(o.fl??1.10),s1),t-cp-.04,t-cp+.10,P.fcap||'#17171a',K.PAINT,{sm:1,bot:1,top:0});Y.prism(q(tp*(o.fl??1.10),s1),t-cp+.08,t,P.fcap||'#17171a',K.PAINT,{U:v,sm:1,tc:'#040404'});
  if(Y.hi){for(const s of o.band||[.45])Y.prism(q(mx(1,tp,s)*1.015,s*s1),mx(y,t-cp,s)-.05,mx(y,t-cp,s)+.05,c,K.PAINT,{sm:1,top:0});const X=z+l*1.02;Y.tube([[x,y+.2,X],[x,t+.25,X-rk]],.11,c,6);/* 进气百叶窗 */if(o.lv!==0)for(const e of[1,-1])for(const d of[-.32,.32]){const s=.70,k=mx(1,tp,s),W=w*k*sqrt(1-d*d);Y.box(x+e*(W+.01),mx(y,t-cp,s),z-rk*s*s1+d*l*k,.03,(h-b)*.09,l*.18,'#20262a')}}
  Y.fn.push({x,y:t,z:z-rk,r:(w+l)/2})},
 // 深水炸弹滚架：艉部两舷
 cdc(Y,z,x,n=5){const y=Y.y(z);for(const e of[1,-1]){tag(Y.c,'x',`cdc${z},${e*x}`,[e*x,y+.52,z],{yaw:PI,el:0,rk:'rack',n,ln:1.7,gap:0});if(!Y.hi){Y.box(e*x,y+.40,z,.40,.42,n*.36,'#474f52');continue}for(const s of[1,-1])Y.box(e*x+s*.36,y+.40,z,.05,.38,n*.36,GRAY);for(let i=0;i<n;i++)Y.tube([[e*x-.32,y+.52,z+(i-(n-1)/2)*.68],[e*x+.32,y+.52,z+(i-(n-1)/2)*.68]],.30,'#4f585b',Y.hi?8:5)}},
 // 舷侧通道：z0..z1 沿甲板边竖起的挡板，开 n 个大窗口，顶上是通到两舷的甲板。h 高（离主甲板） o.b 底高 o.lo 窗台高 o.w 顶板伸到甲板边里面多少
 cga(Y,z0,z1,h,n=4,o={}){const F=Y.F,P=Y.c.pl,B=o.b||0,y1=F.fb+h,ex=z=>F.at(F.sAt(z,F.fb+B),F.fb+B,1)[0]-(o.w??.13),E=[];for(let i=0;i<=n;i++){const z=mx(z0,z1,i/n);E.push([ex(z),z])}
  const lo=o.lo??.9;for(const e of[1,-1])for(let i=0;i<n;i++){const a=E[i],b=E[i+1],c=[(a[0]+b[0])/2,(a[1]+b[1])/2],yd=Y.y(c[1]),hb=y1-.38-yd,l=hypot(b[0]-a[0],b[1]-a[1])/2,yw=atan2(b[0]-a[0],b[1]-a[1])*e,q=(d,y,hh,ll)=>{const t=d/l;Y.box(e*mx(c[0],b[0],t),y,mx(c[1],b[1],t),.05,hh,ll,P.hu,K.PAINT,yw)};q(0,yd+lo/2+.02,lo/2-.02,l+.03);q(0,y1-.19,.19,l+.03);if(!Y.hi)continue;q(-l+.14,yd+(lo+hb)/2,(hb-lo)/2+.02,.20);if(i===n-1)q(l-.14,yd+(lo+hb)/2,(hb-lo)/2+.02,.20)}
  const R=[...E.map(p=>[p[0]+.03,p[1]]),...E.slice().reverse().map(p=>[-p[0]-.03,p[1]])];Y.prism(R,y1-.06,y1+.02,P.sup,K.PAINT,{bot:1,tc:P.dk});if(Y.hi&&o.rl!==0)Y.prail(E.map(p=>[p[0]-.05,p[1]]),y1,1,0),Y.prail(E.map(p=>[-p[0]+.05,p[1]]),y1,1,0)},
 // 气胀救生筏筒：两舷各一排，b 不写就放甲板上
 crf(Y,z0,z1,x,b,n=2){for(const e of[1,-1])for(let i=0;i<n;i++){const z=n>1?mx(z0,z1,i/(n-1)):z0,y=b!=null?Y.F.fb+b:Y.y(z);if(!Y.hi){Y.box(e*x,y+.38,z,.26,.30,.55,'#c2c5c0');continue}Y.tube([[e*x,y+.40,z-.55],[e*x,y+.40,z+.55]],.30,'#c2c5c0',9);Y.box(e*x,y+.06,z,.26,.09,.42,GRAY)}},
 // 小艇的驾驶室：z b 底高 w 半宽 bk fr 往后往前 h 高。前脸往后斜 o.sl，一格格小方窗 o.n 前脸几扇 o.sn 每侧几扇 o.wt 窗在几成高，顶上露天指挥台一圈矮围板 o.op 多高（0 是平顶带檐）
 cbr(Y,z,b,w,bk,fr,h,o={}){const P=Y.c.pl,y=Y.F.fb+b,hi=Y.hi,r=o.r??.55,sl=(o.sl??.12)*h,c=P.sup,q=(t,e=0)=>rrect(z-bk-e,z+fr-sl*t+e,w*(1-.05*t)+e,r,hi?3:1),op=o.op??.55,t=o.wt??.72,ww=o.ws||.17;Y.prism(q(0),y-.05,y+h,c,K.PAINT,{U:q(1),sm:1,sl:.06,tc:P.dk});
  if(op){const A=q(1,.05),B=rrect(z-bk*.55,z+fr-sl+.05,w*.95+.05,r,hi?3:1),I=rrect(z-bk*.55+.07,z+fr-sl-.03,w*.95-.03,r,hi?3:1);Y.prism(B,y+h-.04,y+h+op,c,K.PAINT,{sm:1,top:0});if(hi)Y.prism(I,y+h,y+h+op-.02,'#5a6265',K.PAINT,{sm:1,top:0});/* 前沿挡风板 */Y.prism(rrect(z+fr-sl-.50,z+fr-sl+.12,w*.80,.2,1),y+h+op-.03,y+h+op+.02,c,K.PAINT,{bot:1});for(const e of[1,-1])Y.box(e*w*.35,y+h+.42,z+fr*.35-sl,.16,.42,.13,'#454c4f')}
  else Y.prism(q(1,.12),y+h-.02,y+h+.08,c,K.PAINT,{sm:1,bot:1,tc:P.dk});
  const n=o.n??3,W=w*(1-.05*t)-r*.75,Z=z+fr-sl*t,a=Math.atan2(sl,h);for(let i=0;i<n;i++)Y.box(n>1?mx(-W,W,i/(n-1)):0,y+h*t,Z+.012,min(ww,W/n*.8),o.wh||.13,.02,WIN,K.PAINT,0,a);if(!hi)return;for(let i=0;i<(o.sn??2);i++)for(const e of[1,-1])Y.box(e*(w*(1-.05*t)+.005),y+h*t,z+fr-sl*t-r-.25-i*.62,.02,o.wh||.13,ww,WIN);
  /* 后门、扶手 */Y.box(0,y+h*.47,z-bk-.01,.32,h*.42,.02,'#5d6568');for(const e of[1,-1])Y.tube([[e*(w+.07),y+h*.42,z-bk+.3],[e*(w+.07),y+h*.42,z+fr-r-.1]],.022,GRAY,3)},
 // 舱口、天窗、弹药箱：[[z,x,半宽,高,半长]…]
 cbx(Y,L,col){const P=Y.c.pl;for(const[z,x,a,h,l]of L)for(const e of sd(x)){const y0=Y.y(z),y=foot(Y.m,e*x,z,y0+2.6)??y0;Y.box(e*x,y+h/2-.03,z,a,h/2+.03,l,col||P.sup);if(Y.hi)Y.box(e*x,y+h+.02,z,a*1.06,.03,l*1.04,GRAY)}},
 // 鞭状天线：[[z,x,底高,长]…]
 cwh(Y,L){if(!Y.hi)return;for(const[z,x,b,l]of L)for(const e of sd(x)){const y0=b!=null?Y.F.fb+b:Y.y(z);Y.tube([[e*x,y0-.05,z],[e*x,y0+.4,z],[e*x*1.03,y0+l,z-.02*l]],[.07,.045,.02],'#565d60',3)}},
 // ---------- 潜艇 ----------
 // 围壳：S 是几摞，每摞从下往上 [离甲板高, 往后, 往前, 半宽]，平面前头圆、后头尖。o.nl 圆头多长 o.tl 尾巴多长（都是半宽的倍数）o.w 窗 [[高, 几成宽…]] o.ms [[z,高出,粗]] 升降桅 o.lip 顶上往后伸的台 [高,厚,后,前,半宽]
 csail(Y,z,S,o={}){const P=Y.c.pl,y=Y.y(z)-.12,hi=Y.hi,N=hi?9:4,nl=o.nl??1.5,tl=o.tl??2.6,E=([h,b,f,w])=>{const A=[],a=min(w*nl,(f+b)*.45),t=min(w*tl,(f+b)*.5);for(let i=0;i<=N;i++){const q=i/N*PI-PI/2;A.push([-sin(q)*w,z+f-a+cos(q)*a])}for(let i=1;i<N;i++){const q=i/N*PI-PI/2;A.push([sin(q)*w,z-b+t-pow(cos(q),.8)*t])}return A};let top=0;
  for(const L of S){for(let i=1;i<L.length;i++){const a=L[i-1],b=L[i];if(b[0]-a[0]>.01)Y.prism(E(a),y+a[0],y+b[0],P.sup,K.PAINT,{U:E(b),sm:1,sl:max(0,(a[3]-b[3])/(b[0]-a[0]))*.8,top:i===L.length-1?1:0,bot:i===1&&a[0]>.3?1:0,tc:o.tc||P.dk})}top=max(top,L.at(-1)[0])}
  if(o.lip){const[h,t,b,f,w]=o.lip;Y.prism(E([0,b,f,w]),y+h-t,y+h,P.sup,K.PAINT,{sm:1,bot:1,tc:P.dk})}
  for(const[h,bz,w,c,s=.17]of o.win||[])for(const e of[1,-1])Y.box(e*w,y+h,z+bz,.03,s,s*1.1,c||WIN);
  if(o.fw)for(let i=-2;i<=2;i++){const[h,f,w]=o.fw,q=i*.42;Y.box(sin(q)*w*1.01,y+h,z+f-w*nl+cos(q)*w*nl*1.005,.14,.15,.04,WIN,K.PAINT,atan2(sin(q)*nl,cos(q)))}
  for(const[d,k,r,h0]of o.ms||[[.4,3.2,.10],[-.6,2.4,.12]])Y.tube([[0,y+(h0??top)-.4,z+d],[0,y+(h0??top)+k*.6,z+d],[0,y+(h0??top)+k,z+d]],[r,r,r*.62],'#50575a',hi?7:4);
  if(o.rl&&hi){const[h,b,f,w]=o.rl;Y.prail(E([0,b,f,w]).filter((_,i)=>i%3===0),y+h,.9)}
  if(o.pl){/* 围壳舵 */const[ph,sp,ch,dz,w]=o.pl,m=Y.m;for(const e of[1,-1]){const L=[[w,ch,.17],[w+sp,ch*.66,.07]].map(([x,c,t])=>[[e*x,y+ph,z+dz+c*.5],[e*x,y+ph+t,z+dz+c*.12],[e*x,y+ph,z+dz-c*.5],[e*x,y+ph-t,z+dz+c*.12]]);m.set(P.sup,K.PAINT);const qd=(...a)=>m.quad(...(e<0?a.reverse():a));for(let i=0;i<4;i++){const j=(i+1)%4;qd(L[0][i],L[0][j],L[1][j],L[1][i])}qd(...L[1])}}
  const s0=S[0].at(-1),zb=o.fz??-s0[1]+.4,hf=o.fh??s0[0];Y.tube([[0,y+hf-.2,z+zb],[0,y+hf+1.9,z+zb-.12]],[.05,.03],'#50575a',4);Y.c.en=[0,y+hf+1.85,z+zb-.12,1.4];Y.c.dvh=y+top+2.2},
 // 上层壳的圆肩膀：沿整条艇把甲板边磨圆，中间留一条平背。R 圆角半径；写在 lay 的第一项，后面的零件就落在新的甲板上
 csh(Y,R=.7,a0=30){Y.csR=[R,a0*D];const{F,m}=Y,P=Y.c.pl,S=Y.sub(-1,1),n=Y.hi?4:2,A=a0*D,b0=[];for(const e of[1,-1]){m.set(P.hu,K.PAINT);const o=m.n;for(const s of S){const p=F.at(s,F.fb,1),r=min(R,p[0]*.62),cx=p[0]-r*cos(A)+.01,cy=p[1]-r*sin(A);for(let i=0;i<=n;i++){const a=mx(A,PI/2,i/n);m.v(e*(cx+r*cos(a)),cy+r*sin(a),p[2],e*cos(a),sin(a),0,p[2],a)}}for(let i=0;i<S.length-1;i++)for(let j=0;j<n;j++){const q=o+i*(n+1)+j;m.q(q,q+1,q+n+2,q+n+1)}}
  m.set(P.dk,K.PAINT);const o=m.n;for(const s of S){const p=F.at(s,F.fb,1),r=min(R,p[0]*.62),x=p[0]-r*cos(A)+.01,y=p[1]+r*(1-sin(A));for(const e of[1,-1])m.v(e*x,y+.004,p[2],0,1,0,e*x,p[2])}for(let i=0;i<S.length-1;i++){const q=o+i*2;m.q(q,q+1,q+3,q+2)}F.lv.push([-.94,.94,F.fb+R*(1-sin(A))])},
 // 水滴形艇体上的平背：w 半宽 h 高出艇背多少，s0..s1；从 sd 往后一路往下斜到 y0 高，前头收圆，两侧裙边一直接到艇壳上。sl 流水孔几个
 cka(Y,w,h,s0,s1,o={}){const F=Y.F,k=Y.c.nk,m=Y.m,P=Y.c.pl,L2=F.L2,B2=Y.c.B/2,yc=F.nyc,n=Y.hi?26:11,sd=o.sd??-.2,y0=o.y0??.15,lf=(o.lf??5)/L2,S=[];for(let i=0;i<=n;i++){const t=i/n;S.push(mx(s0,s1,t<.12?t*.8:t>.8?1-pow((1-t)/.2,1.8)*.2:mx(.096,.8,(t-.12)/.68)))}
  const Q=S.map(s=>{const p=F.npr(s),fr=s>s1-lf?sqrt(max(0,1-pow((s-(s1-lf))/lf,2))):1,bk=s<sd?mx(o.bw??.45,1,pow((s-s0)/(sd-s0),.8)):1,W=max(.02,w*fr*bk),hull=yc+k.rv*p,Yt=s<sd?mx(y0,F.fb+h,pow((s-s0)/(sd-s0),.85)):F.fb+h*(s>s1-lf*.6?mx(.4,1,sqrt(max(0,(s1-s)/(lf*.6)))):1),yt=max(Yt,min(hull+.05,F.fb+h)),bx=min(W*1.18,B2*p*.98),yb=min(yt-.25,yc+k.rv*p*sqrt(max(0,1-pow(bx/(B2*p),2))))-.25;return{z:s*L2,W,yt,bx,yb,s}});
  const R=min(.35,h+.1),sec=q=>[[q.bx,q.yb,.95,.25],[q.W,q.yt-R,.92,.35],[q.W*.95,q.yt-R*.35,.7,.7],[q.W*.80,q.yt,.2,1]];for(const e of[1,-1]){m.set(P.hu,K.PAINT);const o0=m.n;for(const q of Q)for(const[x,y,a,b]of sec(q))m.v(e*x,y,q.z,e*a,b,0,q.z,y);for(let i=0;i<n;i++)for(let j=0;j<3;j++){const a=o0+i*4+j;m.q(a,a+1,a+5,a+4)}}
  m.set(P.dk,K.PAINT);const o1=m.n;for(const q of Q)for(const e of[1,-1])m.v(e*q.W*.80,q.yt+.003,q.z,0,1,0,e*q.W,q.z);for(let i=0;i<n;i++){const a=o1+i*2;m.q(a,a+1,a+3,a+2)}for(let i=0;i<n;i++)F.lv.push([Q[i].s,Q[i+1].s,max(Q[i].yt,Q[i+1].yt)]);
  if(Y.hi)for(let i=0;i<(o.sl||0);i++){const s=mx(s0+.12,s1-lf,(i+.5)/o.sl);let j=0;while(j<n-1&&Q[j+1].s<s)j++;const a=Q[j],b=Q[j+1],t=(s-a.s)/(b.s-a.s),W=mx(a.W,b.W,t),y=mx(a.yt,b.yt,t)-R-.12;for(const e of[1,-1])Y.box(e*(W+.02),y,s*L2,.03,o.sh||.08,o.sw||.45,'#0b0d0e')}},
 // 上层壳侧面的流水孔：s0..s1 一排，q 离水面高，n 个，w h 半长半高，g [连着几个,空几个]
 csl(Y,s0,s1,q,n,w=.10,h=.17,g=[6,2],col='#0b0d0e'){if(!Y.hi)return;const F=Y.F,m=Y.m;for(let i=0;i<n;i++){if(i%(g[0]+g[1])>=g[0])continue;const s=mx(s0,s1,i/(n-1)),ds=w/F.L2;for(const e of[1,-1]){const P=[[s-ds,q-h],[s+ds,q-h],[s+ds,q+h],[s-ds,q+h]].map(([a,b])=>{const p=F.at(a,b,e),N=F.nrm(a,b,e);return[p[0]+N[0]*.02,p[1]+N[1]*.02,p[2]+N[2]*.02]}),N=F.nrm(s,q,e);m.set(col,K.PAINT);const o=m.n;for(const p of P)m.v(...p,...N);m.q(o,o+1,o+2,o+3)}}},
 // 艇艏甲板上的声呐罩、鱼雷装填口一类的鼓包：z x 半宽 高 半长
 cdm(Y,z,x,w,h,l=w,col){const y=Y.y(z),P=Y.c.pl,n=Y.hi?16:8;for(const e of sd(x)){const q=k=>circ(e*x,z,w*k,n,l*k);Y.prism(q(1),y-.3,y+h*.55,col||P.sup,K.PAINT,{U:q(.94),sm:1,sl:.1,top:0});Y.prism(q(.94),y+h*.55,y+h,col||P.sup,K.PAINT,{U:q(.62),sm:1,sl:.9,tc:col||P.sup})}},
 // 651 型：两舷成对的导弹筒平放在上层壳里，露出来的是圆肩膀和筒盖；筒后面挖开一大块排焰的凹口。Z 每对筒的中心
 cjul(Y,Z,x,r=1.05,l=6.0){const P=Y.c.pl,n=Y.hi?16:8;for(const z of Z){const y=Y.y(z)-r+.14;for(const e of[1,-1]){Y.tube([[e*x,y,z-l-.12],[e*x,y,z-l],[e*x,y,z+l*.93],[e*x,y,z+l]],[r*.8,r,r,r*.80],P.sup,n);if(Y.hi){for(const t of[-.93,.62])Y.tube([[e*x,y,z+t*l-.07],[e*x,y,z+t*l+.07]],r*1.035,P.sup,n);/* 抬筒的铰链 */Y.box(e*(x+r*.72),y+r*.62,z-l*.70,.16,.16,.42,'#4b5356')}
   /* 排焰口：沿着肩膀贴一块黑的凹口，后沿一道浅色挡焰板 */const F=Y.F,m=Y.m,[R,A]=Y.csR||[.7,.5],sec=(zz,g)=>{const s=F.sAt(zz,F.fb),L=[];for(const q of[.30,.62,1]){const p=F.at(s,F.fb*q,1);L.push([p[0]+g,p[1],p[2]])}const p=L[2],w=p[0]-g,rr=min(R,w*.62),cx=w-rr*cos(A),cy=p[1]-rr*sin(A);for(let i=1;i<=4;i++){const a=mx(A,PI/2,i/4);L.push([cx+(rr+g)*cos(a),cy+(rr+g)*sin(a),p[2]])}L.push([x-r*.95,cy+rr+g,p[2]]);return L},pt=(z0,z1,g,col)=>{const U=sec(z0,g),V=sec(z1,g);m.set(col,K.PAINT);for(let i=0;i<U.length-1;i++){const o=m.n,a=U[i],b=U[i+1],nx=b[1]-a[1],ny=a[0]-b[0],h=hypot(nx,ny)||1;for(const p of[U[i],U[i+1],V[i+1],V[i]])m.v(e*p[0],p[1],p[2],e*nx/h,ny/h,0);m.q(o,o+1,o+2,o+3)}};pt(z-l-2.5,z-l-.05,.03,'#07090a');pt(z-l-2.5,z-l-2.05,.05,'#4e342a')}}}
});
Object.assign(RAD,{
 // 锅盖（苏联快艇的小雷达）：倒扣的平顶圆桶
 pot:(Y,q)=>{const r=q.o.r||.62,n=Y.hi?16:8;Y.prism(circ(q.x,q.z,r*.45,8),q.y-.05,q.y+.18,q.P.sup,K.PAINT,{sm:1});Y.prism(circ(q.x,q.z,r,n),q.y+.15,q.y+.15+r*.85,q.o.c2||'#aab0ae',K.PAINT,{sm:1,bot:1,tp:1.05});Y.prism(circ(q.x,q.z,r*1.05,n),q.y+.15+r*.85,q.y+.15+r*1.05,q.o.c2||'#aab0ae',K.PAINT,{sm:1,tp:.8})},
 // 皮头（P-4、P-6、025 艇）：圆筒顶着半球
 skn:(Y,q)=>{const r=q.o.r||.45,n=Y.hi?14:7,c=q.o.c2||'#b9bdb9';Y.prism(circ(q.x,q.z,r*.92,n),q.y-.02,q.y+r*.8,c,K.PAINT,{sm:1,top:0,bot:1});for(let i=0;i<3;i++){const u=i/3*PI/2,v=(i+1)/3*PI/2;Y.prism(circ(q.x,q.z,r*mx(.92,1,i?1:.5)*cos(u),n),q.y+r*.8+r*sin(u),q.y+r*.8+r*sin(v),c,K.PAINT,{sm:1,tp:max(.02,cos(v)/cos(u)),sl:.7,top:i===2?1:0})}},
 // 方结（中国叫 351、352）：一只方口的弧面网，背后一只小号
 sq2:(Y,q)=>{ped(Y,q,.3,.22);mesh(Y,q.ft(.34,.06),1.05,.85,.30,q.c,8);otub(Y,q.ft(.34,.06),[[0,.1,-.2],[0,.05,.75],[0,.42,.85]],.05,q.c,4);obox(Y,q.ft(.75,0),0,0,-.42,.32,.24,.14,q.P.sup)},
 // 中国的炮瞄指挥仪（云雀一类）：圆座、扁圆顶舱，横着的测距仪，头上一只小碟
 wok:(Y,q)=>{const n=Y.hi?18:9;Y.prism(circ(q.x,q.z,1.05,n),q.y-.05,q.y+.7,q.P.sup,K.PAINT,{sm:1});Y.prism(circ(q.x,q.z,1.45,n),q.y+.7,q.y+1.9,q.P.sup,K.PAINT,{sm:1,bot:1,tp:.94});Y.prism(circ(q.x,q.z,1.36,n),q.y+1.9,q.y+2.35,q.P.sup,K.PAINT,{sm:1,tp:.62,sl:.9});const f=q.ft(1.45,0);otub(Y,f,[[-2.0,0,-.1],[2.0,0,-.1]],.20,q.P.sup,8);if(q.hi)for(const e of[1,-1])obox(Y,f,e*2.0,0,0,.12,.22,.24,'#23272a');dish(Y,q.ft(2.95,.06),.62,q.P.sup,{w:.1})},
 // 高圆罩：o.r 半径 o.h 圆筒多高，上面扣半个球（纳努契卡、毒蜘蛛舰桥顶上那只）
 cdo:(Y,q)=>{const r=q.o.r||1.4,h=q.o.h||1.6,n=Y.hi?20:9,c=q.o.c2||q.P.sup;Y.prism(circ(q.x,q.z,r*.86,n),q.y-.05,q.y+.35,q.P.sup,K.PAINT,{sm:1});Y.prism(circ(q.x,q.z,r*.94,n),q.y+.3,q.y+.3+h*.4,c,K.PAINT,{U:circ(q.x,q.z,r,n),sm:1,bot:1,top:0});Y.prism(circ(q.x,q.z,r,n),q.y+.3+h*.4,q.y+.3+h,c,K.PAINT,{sm:1,top:0});for(let i=0;i<(Y.hi?4:2);i++){const N=Y.hi?4:2,u=i/N*PI/2,v=(i+1)/N*PI/2;Y.prism(circ(q.x,q.z,r*cos(u),n),q.y+.3+h+r*.92*sin(u),q.y+.3+h+r*.92*sin(v),c,K.PAINT,{sm:1,tp:max(.02,cos(v)/cos(u)),sl:sin((u+v)/2)*1.4,top:i===N-1?1:0})}},
 // 球鼻一样的小圆罩，o.r 半径
 cgl:(Y,q)=>{const r=q.o.r||.8;ped(Y,q,r*.5,r*.62);ball(Y,q.x,q.y+r*1.2,q.z,r,q.o.c2||'#c9ccc6')}
});
// 棚子式导弹发射箱（写成 ['bx','shd',z,x,yaw,b,{…}]，规则照样认）：平底、直壁、圆肩的铁皮棚。w 半宽 h 高 l 长 el 仰角 cut 前脸往后斜多少 op 前后敞口看得见弹 y0 后脚离甲板多高 rl 往外歪几度
const bx0=PART.bx;PART.bx=(Y,k,z,x=0,yaw=0,b,o={})=>{if(k==='styxm'){/* 圆筒上的加强箍：公用零件一根筒画十一道，太费面，这里只画五道 */bx0(Y,k,z,x,yaw,b,{...o,rib:0});if(Y.hi)for(const e of sd(x,o)){const el=15*D,y=b!=null?Y.F.fb+b:Y.y(z),f=fr(e*x,y+.5+sin(el)*3.6+1.02,z,yaw*D*(x?e:1),el);for(const t of[-.40,-.20,0,.20,.40])otub(Y,f,[[0,0,t*7.2-.06],[0,0,t*7.2+.06]],1.08,o.c||Y.c.pl.lc||Y.c.pl.sup,9)}return}if(k!=='shd')return bx0(Y,k,z,x,yaw,b,o);const P=Y.c.pl,w=o.w||1.15,h=o.h||2.15,l=o.l||7.8,c=o.c||P.sup,cut=o.cut??1.3,el=(o.el??9)*D,m=Y.m,hi=Y.hi,n=hi?4:2,rl=(o.rl||0)*D,L=[[w,0],[w,h*.52]];for(let i=1;i<=n;i++){const a=i/n*PI/2;L.push([w-(w*.52)*(1-cos(a)),h*.52+h*.48*sin(a)])}for(let i=L.length-1;i>=0;i--)L.push([-L[i][0],L[i][1]]);
 for(const e of sd(x,o)){const X=e*x,y=b!=null?Y.F.fb+b:Y.y(z),f0=fr(X,y+(o.y0??.30)+sin(el)*l/2,z,yaw*D*(x?e:1),el),r=-rl*e,_t=tag(Y.c,'x',`bxshd${z},${X.toFixed(2)},${b}`,[X,y+(o.y0??.30)+sin(el)*l/2+h*.5,z],{yaw:yaw*D*(x?e:1),el,rk:'shd',n:1,ln:l,gap:0}),f=(u,v,t)=>f0(u*cos(r)-v*sin(r),u*sin(r)+v*cos(r),t),F=v=>l/2-cut*pow(v/h,1),N=L.length;m.set(c,K.PAINT);
  for(let i=0;i<N;i++){const p=L[i],q=L[(i+1)%N],A=[f(...p,-l/2),f(...q,-l/2),f(...q,F(q[1])),f(...p,F(p[1]))];m.quad(...A);if(o.op){const a=[p[0]*.95,h/2+(p[1]-h/2)*.95],b=[q[0]*.95,h/2+(q[1]-h/2)*.95];m.set('#4a5154',K.PAINT);m.quad(f(...a,F(a[1])-.02),f(...b,F(b[1])-.02),f(...b,-l/2+.02),f(...a,-l/2+.02));m.set(c,K.PAINT)}}
  if(o.op){/* 口沿一圈边，里面滑轨和弹 */for(const t of[-1,1])for(let i=0;i<N;i++){const p=L[i],q=L[(i+1)%N],T=v=>t<0?-l/2:F(v);Y.tube([f(p[0],p[1],T(p[1])),f(q[0],q[1],T(q[1]))],.055,c,4)}obox(Y,f,0,h*.16,0,.14,.12,l*.46,GRAY);const s=o.mz??0,V=h*.50;otub(Y,f,[[0,V,-l*.40+s],[0,V,l*.18+s],[0,V,l*.36+s],[0,V,l*.45+s]],[.38,.38,.32,.05],o.mc||'#b8bcb6',hi?11:6);if(hi)obox(Y,f,0,V,-l*.02+s,w*.84,.05,.7,o.mc||'#b8bcb6')}
  else for(const t of[-1,1]){const T=v=>t<0?-l/2:F(v),p=f(0,h*.5,t<0?-l/2:F(h*.5)),a=f(0,h*.5,t*9),nn=[a[0]-p[0],a[1]-p[1]+(t>0?2:0),a[2]-p[2]],g=hypot(...nn);nn.forEach((v,i)=>nn[i]=v/g);m.set(t>0?'#8b9496':c,K.PAINT);const o0=m.v(...p,...nn);for(const q of L)m.v(...f(q[0],q[1],T(q[1])),...nn);for(let i=0;i<N;i++)m.I.push(o0,o0+1+i,o0+1+(i+1)%N)}
  if(hi)for(const t of o.op?[-.55,0,.55]:[-.70,-.18,.34]){m.set(c,K.PAINT);for(let i=0;i<N-1;i++){const p=L[i],q=L[i+1],a=t*l/2-.05,b=a+.10,k=1.035;for(const[u,v]of[[a,b]])m.quad(f(p[0]*k,p[1]*k,u),f(q[0]*k,q[1]*k,u),f(q[0]*k,q[1]*k,v),f(p[0]*k,p[1]*k,v));for(const u of[a,b])m.quad(f(p[0],p[1],u),f(q[0],q[1],u),f(q[0]*k,q[1]*k,u),f(p[0]*k,p[1]*k,u))}}
  /* 脚架：每边三条腿加斜撑，前高后低 */for(const u of[-w*.78,w*.78]){const T=[-.42,0,.40].map(t=>{const p=f(u,0,t*l),q=foot(m,p[0],p[2],y+.2)??y;return[p,[p[0],min(q,p[1])-.04,p[2]]]});for(const[p,q]of T)if(p[1]-q[1]>.08)Y.tube([q,p],.08,c,4);if(hi)for(let i=1;i<3;i++)if(T[i][0][1]-T[i][1][1]>.5)Y.tube(i>1?[T[i][1],T[i-1][0]]:[T[i-1][1],T[i][0]],.05,c,3)}}};
// 65 式十二管火箭深弹：公用的画法一座六百多个面，这里换成省面的，外形一样
const rb0=PART.rb;PART.rb=(Y,k,z,x=0,b,dir=0,o={})=>{if(k!=='fq')return rb0(Y,k,z,x,b,dir,o);const P=Y.c.pl;for(const e of x&&!o.one?[1,-1]:[1]){const X=e*x,y=b!=null?Y.F.fb+b:Y.y(z),f=fr(X,y+1.35,z,dir*D,.30);Y.m.tg(tag(Y.c,'l',`rb${k}${z},${X.toFixed(2)}`,[X,y+1.35,z],{yaw:dir*D,el:.30,rk:k,n:12,ln:1.9,gap:.34}));Y.prism(circ(X,z,.95,Y.hi?12:7),y,y+.45,P.sup,K.PAINT,{sm:1});for(const s of[1,-1])obox(Y,fr(X,y+.9,z,dir*D,0),s*1.12,0,0,.10,.55,.4,P.sup);if(!Y.hi){obox(Y,f,0,0,0,1.0,.38,.95,P.sup);Y.m.tg();continue}obox(Y,f,0,0,-.35,1.02,.05,.5,P.sup);for(let i=0;i<12;i++){const u=(i%6-2.5)*.34,v=(i/6|0)*.42-.21;otub(Y,f,[[u,v,-.95],[u,v,.95]],.135,P.sup,6);obox(Y,f,u,v,.955,.085,.085,.01,DK)}Y.m.tg()}};
