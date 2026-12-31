// 蒸汽时代：螺旋桨木壳舰、舷侧铁甲舰、炮郭舰、浅水重炮舰、撞击舰、巡洋舰、前无畏舰、鱼雷艇
import {keelTop} from './nv_keel.js';
import {K,rigPlan,spars,sails,rigging} from './nv_ship.js';
import {circ,rrect,mounts,mx,ss,cl,BLK} from './nv_yard.js';
import {beak,staff,hatch} from './nv_wood.js';
import {foot} from './nv_sit.js';
import {SQ} from './nv_ship.js';
import {stack,cowl,wdoor,ladder,brfit,tint} from './nv_fine.js';
const {sin,cos,min,max,abs,hypot,PI,pow,ceil,round}=Math;
const G2='#d8d2c0';
// 甲板室四面墙上的东西：门、直梯、沿墙的电缆管；房顶记下来，回头往上摆零碎
export function room(Y,x,z0,z1,w,y,h,col){const l=z1-z0;Y.roofs.push([x,z0,z1,w,y+h]);if(h<1.9||l<3)return;for(const e of[1,-1]){const n=l>17?2:1;for(let i=0;i<n;i++)wdoor(Y,x+e*w,y+.18,z0+(n>1?l*(.20+.55*i):min(l*.32,2.2))+(e>0?0:.6),e,0,col);if(l>5)ladder(Y,x+e*w,z1-min(l*.22,2.6),e,0,y+.1,y+h,tint(col,.72));Y.tube([[x+e*(w+.05),y+h*.86,z0+1.3],[x+e*(w+.05),y+h*.86,z1-1.3]],.035,tint(col,.86),4)}if(w>2.4)wdoor(Y,x+w*.5,y+.18,z0,0,-1,col)}
// 甲板以上各件的画法。lay 每项 [种类, …]
export const PART={
 // 上层建筑：z0 z1 半宽 高 底高（离主甲板） 颜色
 s(Y,z0,z1,w,h,b=0,col,r=1.2){const P=Y.c.pl,y=Y.F.fb+b,cc=col||P.sup;Y.prism(rrect(z0,z1,w,r,Y.hi?3:1),y,y+h,cc,K.PAINT,{sm:1,tk:K.DECK,tc:P.dk||'#a58f6b'});if(Y.hi){const n=round((z1-z0)/2.6);for(const e of[1,-1])for(let i=0;i<n;i++)Y.box(e*(w+.01),y+h*.62,z0+(i+.5)/n*(z1-z0),.03,.17,.17,'#101214');Y.prail(rrect(z0+.1,z1-.1,w-.1,r,1),y+h,.95);if(SQ.k)room(Y,0,z0,z1,w,y,h,cc)}},
 // 烟囱：z x 顶高（离主甲板）半径 纵向半径
 f(Y,z,x,h,r,rz=r,b=0,col){const P=Y.c.pl,y=Y.F.fb+b,t=Y.F.fb+h,cc=col||P.fun||'#c08a3a',n=Y.hi?18:9;Y.prism(circ(x,z,r*1.18,n,rz*1.18),y,mx(y,t,.22),cc,K.PAINT,{sm:1});Y.prism(circ(x,z,r,n,rz),mx(y,t,.2),t-.9*r,cc,K.PAINT,{sm:1,top:0});for(const[k,cb]of P.fb||[])Y.prism(circ(x,z,r*1.012,n,rz*1.012),mx(y,t,k),mx(y,t,k)+.8,cb,K.PAINT,{sm:1,top:0});Y.prism(circ(x,z,r*1.03,n,rz*1.03),t-.9*r,t,P.fcap||'#17171a',K.PAINT,{sm:1,tc:'#040404',top:.75});if(SQ.k)stack(Y,x,z,y,t,r,rz,cc,{cap:P.fcap});if(Y.hi){if(!SQ.k)Y.tube([[x,y,z+rz*1.2],[x,t+.3,z+rz*1.2]],.10,cc,6);for(const[a,c]of[[1,1],[-1,1],[1,-1],[-1,-1]])Y.line([x+a*r,mx(y,t,.85),z+c*rz],[x+a*min(5.5,r*3.2+1.4),y,z+c*(rz+3.4)],.03)}Y.fn.push({x,y:t,z,r:(r+rz)/2})},
 // 舰桥：z 半宽 离甲板高 深
 b(Y,z,w,h,l=1.6,box=1){const P=Y.c.pl,y=Y.F.fb+h;Y.box(0,y,z,w,.08,l,P.dk||'#a58f6b',K.PAINT);for(const e of[1,-1])for(const t of[-.8,.8])Y.tube([[e*w*.92,Y.F.fb,z+t*l],[e*w*.92,y,z+t*l]],.06,P.sup||G2,4);if(box){Y.prism(rrect(z-l*.7,z+l*.7,min(w*.5,1.9),.5,2),y+.08,y+2.2,P.sup||G2,K.PAINT,{sm:1});for(const u of[-.9,-.3,.3,.9])if(abs(u)<w*.5)Y.box(u*min(1,w*.3),y+1.55,z+l*.7+.02,.22,.26,.03,'#131619')}if(SQ.k)brfit(Y,z,w,y+.08,l,P.sup||G2,box);Y.prail([[w,z-l],[w,z+l],[-w,z+l],[-w,z-l]],y+.08,1);Y.spots.push({k:'off',ab:[w*.62,y+.1,z+l*.55],a:0,w0:1},{k:'off',ab:[-w*.7,y+.1,z+l*.3],a:-.3})},
 // 司令塔
 c(Y,z,r,h,b=0){const y=Y.F.fb+b;Y.prism(circ(0,z,r,16),y,y+h,Y.c.pl.tr||Y.c.pl.sup,K.PLATE,{sm:1});Y.prism(circ(0,z,r*1.01,16),y+h*.72,y+h*.84,'#0b0b0c',K.PAINT,{sm:1,top:0})},
 // 通风筒：成对
 v(Y,z,x,h=2.6,b=0){const P=Y.c.pl,y=Y.F.fb+b;for(const e of x?[1,-1]:[1])if(SQ.k)cowl(Y,e*x,y,z,h+.5,.28,P.sup||G2,z<0?PI:0);else Y.tube([[e*x,y,z],[e*x,y+h*.75,z],[e*x,y+h*.95,z+.12],[e*x,y+h,z+.55]],[.28,.28,.34,.52],P.sup||G2,8)},
 // 救生艇：x 0 放甲板上，否则两侧各一条挂吊柱
 o(Y,z,x,l=4,b=.4){const P=Y.c.pl,dv=x>Y.F.B2*.72,y0=Y.F.fb+b,y=!dv&&Y.c.ww?min(y0,(foot(Y.m,x,z,y0)??y0)+.4):y0;for(const e of x?[1,-1]:[1]){Y.boat(e*x,y,z,l,1.05,P.boat||'#e2dccb');if(SQ.k&&!dv)for(const t of[-.45,.45])Y.box(e*x,y-.24,z+t*l,.62,.17,.07,P.sup||G2);if(dv)Y.davit(e*x,y,z,l)}},
 // 明轮
 w(Y,z,r,w){const P=Y.c.pl,B=Y.F.B2;for(const e of[1,-1]){const x0=e*(B-.1),x1=e*(B+w),A=[],n=Y.hi?14:7;for(let i=0;i<=n;i++){const a=-.25+i/n*(PI+.5);A.push([cos(a)*r,1.2+sin(a)*r])}Y.m.set(P.wh||P.hu,K.PAINT);for(let i=0;i<n;i++)Y.m.quad([x0,A[i][1],z+A[i][0]],[x1,A[i][1],z+A[i][0]],[x1,A[i+1][1],z+A[i+1][0]],[x0,A[i+1][1],z+A[i+1][0]]);const c0=Y.m.v(x1,1.2,z,e,0,0),b0=Y.m.n;for(const p of A)Y.m.v(x1,p[1],z+p[0],e,0,0);for(let i=0;i<n;i++)Y.m.I.push(c0,b0+i,b0+i+1);if(Y.hi){Y.m.set(P.wt||'#b58a3c',K.PAINT);for(let i=2;i<n-1;i++){const p=A[i];Y.m.quad([x1+e*.03,1.6+(p[1]-1.2)*.35,z+p[0]*.35-.06],[x1+e*.03,1.6+(p[1]-1.2)*.35,z+p[0]*.35+.06],[x1+e*.03,p[1]*.92,z+p[0]*.9+.09],[x1+e*.03,p[1]*.92,z+p[0]*.9-.09])}}}},
 // 斜壁装甲盒子（弗吉尼亚号式）：z0 z1 底半宽 高 收进
 k(Y,z0,z1,w,h,d,b=0,col){const P=Y.c.pl,y=Y.F.fb+b,r=min(3,w*.4),A=rrect(z0,z1,w,r,Y.hi?3:1),U=rrect(z0+d,z1-d,w-d,max(.3,r-d*.5),Y.hi?3:1);Y.prism(A,y-.4,y+h,col||P.tr,K.PLATE,{U,sm:1,sl:.75,tk:K.GRATE,tc:'#4a4a46'});Y.prail(U,y+h,.8)},
 // 遮阳甲板/飞桥甲板：薄板加立柱
 h(Y,z0,z1,w,b,col){const y=Y.F.fb+b;Y.box(0,y,(z0+z1)/2,w,.08,(z1-z0)/2,col||'#a58f6b',K.PAINT);const n=ceil((z1-z0)/4);for(let i=0;i<=n;i++)for(const e of[1,-1])Y.tube([[e*w*.94,Y.F.fb,mx(z0+.2,z1-.2,i/n)],[e*w*.94,y,mx(z0+.2,z1-.2,i/n)]],.05,G2,4);Y.prail([[w,z0],[w,z1],[-w,z1],[-w,z0]],y+.08,1)},
 // 鱼雷艇的龟背
 t(Y,a,b,h){const{F,m}=Y,S=Y.sub(a,b),o=m.n,n=6;m.set(Y.c.pl.hu,K.PLATE);for(const s of S){const p=F.at(s,F.fb,1),k=h*ss(a,a+.12,s);for(let j=0;j<=n;j++){const t=j/n*2-1;m.v(t*p[0],p[1]+k*sqrt1(1-t*t),p[2],t*.8,.8,0,p[2],F.fb+k)}}for(let i=0;i<S.length-1;i++)for(let j=0;j<n;j++){const q=o+i*(n+1)+j;m.q(q,q+1,q+n+2,q+n+1)}},
 // 甲板鱼雷发射管
 q(Y,z,x=0){const y=Y.F.fb+.8;Y.tube([[x,y,z-2.4],[x,y,z+2.2],[x,y,z+2.4]],[.26,.26,.30],'#3a3d40',8);Y.box(x,y-.45,z,.4,.4,.5,'#3a3d40')},
 // 塔式上层建筑（法国式厚桅楼）
 z(Y,z,r,h,b=0){const y=Y.F.fb+b;Y.prism(circ(0,z,r,16),y,y+h,Y.c.pl.sup,K.PAINT,{sm:1,tp:.86});for(const k of[.45,.75,1]){Y.prism(circ(0,z,r*1.5,16),y+h*k-.2,y+h*k+.9,Y.c.pl.sup,K.PAINT,{sm:1,tc:'#5a5a56',bot:1})}}};
const sqrt1=x=>Math.sqrt(max(0,x));
export function steamShip(Y,GUN){const{c,F,m,hi}=Y,P=c.pl,qd=c.fb,kh=c.wd&&!c.cw?K.PLANK:K.PLATE,sp=Y.spots,dk=P.dk||'#a58f6b',dkk=c.idk?K.PAINT:K.DECK;
 const bt=c.bot??.45,kq=keelTop(c);if(c.nk){PART.nkh(Y);(c.lay||[]).forEach(([k,...a],i)=>{Y.m.a=i+1;PART[k](Y,...a)});Y.m.a=0;mounts(Y,GUN);F.qT=F.fb+1;F.qP=F.fb;F.qB=qd+1.2;for(let i=0;i<(c.cr?.[0]||0);i++)sp.push({k:'hand',s:mx(-.35,.05,(i+.5)/c.cr[0]),x:(i%2?1:-1)*.3});return}
 Y.skin(-1,1,-kq,0,P.bl||'#5a2a22',K.PAINT,{dq:.9});Y.skin(-1,1,0,min(bt,qd*.7),P.bt||'#1b1b1c',K.PAINT,{dq:.5});if(qd>bt)Y.skin(-1,1,min(bt,qd*.7),qd,P.hu,kh);
 for(const[a,b,h,cc,nr]of c.rd||[]){F.lv.push([a,b,qd+h]);Y.skin(a,b,qd,qd+h,cc||P.up2||P.hu,kh);Y.deck(a,b,qd+h,dk,.05,dkk);if(a>-.99)Y.bulk(a,qd,qd+h,P.sup||P.hu,-1,K.PAINT);if(b<.99)Y.bulk(b,qd,qd+h,P.sup||P.hu,1,K.PAINT);if(c.rl!==0&&!nr)Y.rail(max(a,-.99),min(b,.985),qd+h);if(a<-.95){/* 艉端封口 */Y.bulk(-1,qd,qd+h,cc||P.hu,-1,kh)}}
 Y.deck(-1,1,qd,dk,.05,dkk);for(const[a,b,h]of c.bk2||[])Y.wall(a,b,qd,qd+h,P.bwk||P.hu,P.in||'#cfc8b4',kh,P.rail);
 for(const[a,b,q0,q1,cc]of c.bd||[])Y.skin(a,b,q0,q1,cc,K.PAINT,{off:-.02,dq:1});for(const[a,b,q,w,cc]of c.stk||[])Y.strake(a,b,q,w,.05,cc);
 if(c.rl!==0&&!(c.bk2||[]).length){const R=c.rd||[];let a=-.99;for(const[x,y]of[...R].sort((p,q)=>p[0]-q[0])){if(x>a+.05)Y.rail(a,x,qd);a=max(a,y)}if(a<.95)Y.rail(a,.985,qd)}
 // 艉板（平艉时）
 if((c.hu?.tr1??.62)>.12){const tb=c.cw?min(.3,c.B*.02):.5;{/* 甲板边和尾板之间的缝 */m.set(dk,K.PAINT);const u=m.n,p=F.at(-1,qd,1);for(let i=0;i<=6;i++){const x=i/6*2-1;m.v(x*p[0],p[1]+.05*(1-x*x)*.0+.01,p[2]+.02,0,1,0,x*p[0],0);m.v(x*p[0],p[1]+.01,p[2]-tb*(1-x*x),0,1,0,x*p[0],.4)}for(let i=0;i<6;i++){const a=u+i*2;m.q(a,a+2,a+3,a+1)}}const o=m.n,Q=[-kq,-kq*.4,0,...(c.cw?[.12,.25,.4,.55,.7,.85]:[.4]).map(k=>qd*k),qd];for(const q of Q){m.set(q<0?P.bl||'#5a2a22':P.hu,q<0?K.PAINT:kh);for(let i=0;i<=6;i++){const x=i/6*2-1,p=F.at(-1,q,1);m.v(x*p[0],p[1],p[2]-tb*(1-x*x)*ss(-1,qd*.4,q),x*.5,-.1,-1,x*p[0]+40,q)}}for(let j=0;j<Q.length-1;j++)for(let i=0;i<6;i++){const a=o+j*7+i;m.q(a,a+1,a+8,a+7)}}
 for(const[q,n,a,b]of c.po||[])if(F.rows.length<6)F.rows.push({z0:a*F.L2,p:n>1?(b-a)*F.L2/(n-1):1,n,q,rd:1});
 if(c.kn)beak(Y,qd*.86,c.kn,{fig:c.fig,up:c.kup??.9,w:.7});
 if(c.bowc){/* 舰首纹饰 */for(const e of[1,-1]){const p=F.at(.985,qd*.78,e),n=F.nrm(.985,qd*.78,e);Y.prism(circ(0,0,.01,4),0,.01,P.tr);m.set(c.bowc,K.PAINT);const o=m.n;for(const[u,h]of[[-1.1,-.4],[.6,-.7],[.6,.8],[-1.1,.45]])m.v(p[0]+n[0]*.06-n[2]*0,p[1]+h,p[2]+u-.4,...n);m.q(o,o+1,o+2,o+3)}}
 (c.lay||[]).forEach(([k,...a],i)=>{Y.m.a=i+1;PART[k](Y,...a)});Y.m.a=0;if(c.ww&&!c.sub&&!c.cv&&c.L>40)PART.fit(Y);mounts(Y,GUN);if(Y.ontur)PART.onTur(Y);
 // 锚链、绞盘、舱口
 if(hi&&c.L>30&&!c.ww){const z=.72*F.L2,y=Y.y(z);Y.tube([[0,y,z],[0,y+.7,z],[0,y+.75,z],[0,y+.95,z]],[.42,.3,.5,.45],'#3a3a3a',8);for(const e of[1,-1]){const q=qd*.8,p=F.at(.90,q,e),n=F.nrm(.90,q,e);Y.tube([[p[0]+n[0]*.15,p[1]+.8,p[2]],[p[0]+n[0]*.18,p[1]-1,p[2]]],.10,'#1b1b1d',5);Y.tube([[p[0]+n[0]*.2,p[1]-.7,p[2]-.8],[p[0]+n[0]*.2,p[1]-1.05,p[2]],[p[0]+n[0]*.2,p[1]-.7,p[2]+.8]],[.05,.12,.05],'#1b1b1d',5)}}
 const e0=F.at(-1,F.top(-1),1);if(!c.en)staff(Y,e0[1]+.2,e0[2]+.5,c.sf||4.2+c.L*.03,.12);F.qT=F.top(-1)+1;F.qP=F.top(-1);F.qB=qd+1.2;
 // 人
 const cr=c.cr||[12,10];for(let i=0;i<cr[0];i++){const s=mx(-.86,.86,(i+.5)/cr[0]);sp.push({k:'hand',s,x:(i%2?1:-1)*(.62+.25*((i*37%11)/11))})}for(let i=0;i<cr[1];i++)sp.push({k:'mar',s:mx(-.8,.8,(i+.5)/cr[1]),rail:1});if(c.wd)sp.push({k:'off',s:-.55,x:1},{k:'helm',s:-.8,x:.3})}
// 挂全套方帆的蒸汽舰沿用战列舰那套桅帆
export function fullRig(Y){const{c,F,m,lod}=Y,k=c.H/62.5,c2={...c,L:56*k*(c.bsk||1),ch:F.fb+.6,poop:false,mz:c.mz.map(z=>z*c.L)},F2=Object.create(F);F2.L2=min(F.L2,-c2.mz[2]+11*k);F2.qT=F.top(-.8)+1;F2.qP=F.top(-.6);const M=rigPlan(c2,F2);M.forEach(q=>{q.dk=F.fb-1.5});const X=spars(c2,F2,M,m,lod);return{M,X,c2,F2,sail:l=>sails(c2,F2,M,X,l),rope:l=>rigging(c2,F2,M,X,l)}}
