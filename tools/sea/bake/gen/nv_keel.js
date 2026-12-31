// 水线以下：圆舭、龙骨、螺旋桨、大轴、舵、舭龙骨、潜艇的水平舵。从水面上看不见，镜头潜下去、船翻过来或者翘起来沉的时候才露出来
import {K,tag} from './nv_ship.js';
const {sin,cos,min,max,abs,pow,PI,sqrt}=Math,mx=(a,b,t)=>a+(b-a)*t,cl=(x,a,b)=>x<a?a:x>b?b:x,ss=(a,b,x)=>{x=cl((x-a)/(b-a),0,1);return x*x*(3-2*x)};
// 各家船壳自己做到水下多深，再往下由这里接着收底
const Q0={wood:3,oar:1.4,jp:1.4,pol:1.3,clk:1.1,cog:2.6,jk:2.6,can:.4,reed:.5};
export const keelTop=c=>c.fam==='iron'?c.sub?c.dr*.42:min(3.6,max(.5,(c.dr||4)*.6)):c.fam==='oar'&&c.gs?3/* 加莱赛的壳是照木帆船做到水下 3 米的，底要接在那儿 */:c.fam==='reed'&&!c.tar?null/* 草捆扎的船两头翘，草捆自己就是船底，再垫一块平底会悬在下面 */:Q0[c.fam];
// 两面都看得见的薄板
const plate=(m,a,b,c,d)=>{m.quad(a,b,c,d);m.quad(d,c,b,a)};
function screw(m,x,y,z,r,n,dir,hi){/* aM 第一位 7：绕轴转 */m.m=[7,0,0];m.pv=[x,y];m.tg(tag(m.cf,'s',`s${x.toFixed(2)}`,[x,y,z],{yaw:0,el:0,r,n,dir}));m.set('#8f7233',K.IRON);m.tube([[x,y,z+.55*r],[x,y,z],[x,y,z-.42*r]],[r*.17,r*.19,r*.05],hi?8:5);
 for(let i=0;i<n;i++){const a=i/n*2*PI,p=(q,w,t)=>{const b=a+w*dir;return[x+cos(b)*q,y+sin(b)*q,z+t]},E=[[.16,.26,.20],[.55,.40,.17],[.86,.30,.09],[1,.06,.02]];for(let j=0;j<3;j++){const[u,w,t]=E[j],[U,W,T]=E[j+1];plate(m,p(u*r,-w,-t*r),p(u*r,w,t*r),p(U*r,W,T*r),p(U*r,-W,-T*r))}}m.pv=null;m.m=[3,0,0]}
// 核潜艇：十字尾舵、大侧斜螺旋桨、艏部水平舵（或者在围壳上）
function nkeel(Y){const{c,F,m,hi}=Y,k=c.nk,L2=F.L2,R=k.rv,yc=F.nyc,P=c.pl,col=P.bl,fin=(p,q,c0,c1,sw,w,cc)=>{/* p 根 q 梢 [x,y,z]，弦长 c0 c1，梢往后掠 sw，厚 w */const d=[q[0]-p[0],q[1]-p[1]],l=Math.hypot(...d)||1,n=[-d[1]/l*w,d[0]/l*w],A=[[p[0]+n[0],p[1]+n[1],p[2]],[p[0],p[1],p[2]+c0/2],[p[0]-n[0],p[1]-n[1],p[2]],[p[0],p[1],p[2]-c0/2]],z=q[2]-sw,B=[[q[0]+n[0]*.5,q[1]+n[1]*.5,z],[q[0],q[1],z+c1/2],[q[0]-n[0]*.5,q[1]-n[1]*.5,z],[q[0],q[1],z-c1/2]];m.set(cc||col,K.PAINT);for(let i=0;i<4;i++){const j=(i+1)%4;plate(m,A[i],A[j],B[j],B[i])}plate(m,...B)};
 const zs=-L2*(k.fs??.905),p0=F.npr(-(k.fs??.905))*R,sp=k.fr??R*.92,ch=c.L*.040;m.tg(tag(c,'h','h0',[0,yc,zs],{yaw:0,el:0}));fin([0,yc+p0*.8,zs],[0,yc+max(p0+1.2,k.ru??sp),zs],ch*1.05,ch*.72,.5,.28,k.ru?P.sup:col);fin([0,yc-p0*.8,zs],[0,yc-sp,zs],ch*1.05,ch*.72,.5,.28);m.tg();for(const e of[1,-1])fin([e*p0*.8*(c.B/2/R),yc,zs+.3],[e*max(p0+1.4,c.B*.5*1.02),yc,zs+.3],ch*1.15,ch*.70,.8,.26);
 if(k.pod){/* 尾舵顶上的拖曳声呐吊舱 */const y=yc+(k.ru??sp)+.55;m.set(P.sup,K.PAINT);m.tube([[0,y,zs+2.6],[0,y,zs+1.8],[0,y,zs-1.6],[0,y,zs-3.4]],[.05,.95,.90,.12],hi?12:7)}
 if(k.bp){/* 艏水平舵 [s, 离中线多高, 伸出, 弦] */const[s,h,x,w]=k.bp,z=s*L2,p=F.half(s,yc+h);for(const e of[1,-1])fin([e*p*.85,yc+h,z],[e*(p+x),yc+h,z],w,w*.7,.4,.16)}
 const n=k.sc||1,bl=k.bl||7,r=n===1?R*.62:R*.40;for(const e of n===1?[0]:[1,-1]){const x=e*c.B*.17,z=n===1?-L2-.1:-L2*.955;if(e){m.set(col,K.PAINT);m.tube([[x,yc,z+c.L*.09],[x,yc,z+c.L*.04],[x,yc,z+.3]],[.05,r*.34,r*.22],hi?10:6)}screw(m,x,yc,z,r,bl,e||1,hi)}
 m.set('#0e1112',K.PAINT);const T=k.tt;/* 鱼雷管口 */if(T&&hi)for(const e of[1,-1])for(let j=0;j<T[1];j++){const s=T[0],h=(T[2]??.2)*R-(j)*R*.30,x=F.half(s,yc+h);m.tube([[e*x*.86,yc+h,s*L2-1.2],[e*(x+.03),yc+h,s*L2+.35]],.27,10)}}
export function keel(Y){if(Y.c.sub&&Y.c.nk)return nkeel(Y);const{c,F,m,hi}=Y,q0=keelTop(c);if(q0==null)return;const P=c.pl,fe=c.fam==='iron',st=fe&&c.prop==='steam',sub=c.sub,L=c.L,B=c.B,D=max(c.dr||q0*1.3,q0+(L<20?.12:.3)),L2=F.L2,big=c.fam==='wood'||fe||c.fam==='cog';
 const p=sub?2:fe?(L>90&&!c.dd?3.2:2.4):c.fam==='jk'||c.fam==='jp'?3:2.1,col=(fe?P.bl||'#5a2a22':P.bt||P.hu),S=Y.sub(-1,1),n=hi?8:4,V=[];
 // 各站的半宽、底深、前后位置。铁船船尾底往上收，给螺旋桨让出位置；帆船龙骨一直平着到尾柱
 for(const s of S){const a=F.at(s,-q0,1);let k=1;if(sub){k=ss(-1.04,-.30,s)*(s>.55?sqrt(max(0,1-pow((s-.55)/.45,2.4)*.995)):1)}else{if(st)k=ss(-1.02,-.66,s);if(s>.88)k*=sqrt(max(0,1-pow((s-.88)/.12,2)*.96))}V.push([max(.015,a[0]),max(.02,(D-q0)*k),a[2],a[1]+q0])}
 const dv=(i,j)=>{const a=V[max(0,i-1)],b=V[min(V.length-1,i+1)];return(b[j]-a[j])/((b[2]-a[2])||1)};
 for(const e of[1,-1]){m.set(col,K.PAINT);const o=m.n;for(let j=0;j<=n;j++){const t=j/n*PI/2,f=j===n?0:pow(cos(t),2/p),u=pow(sin(t),2/p);V.forEach(([h,d,z,y],i)=>{const H=max(.05,h),Dd=max(.05,d);m.v(e*h*f,y-q0-d*u,z,e*pow(f,p-1)/H,-pow(u,p-1)/Dd,cl(-(pow(f,p)*dv(i,0)/H+pow(u,p)*dv(i,1)/Dd),-2/H,2/H),z,-q0-d*u)})}const w=V.length;for(let j=0;j<n;j++)for(let i=0;i<w-1;i++){const a=o+j*w+i;m.q(a,a+w,a+w+1,a+1)}}
 const at=s=>{let i=0;while(i<S.length-2&&S[i+1]<s)i++;const t=cl((s-S[i])/(S[i+1]-S[i]),0,1);return V[i].map((v,j)=>mx(v,V[i+1][j],t))};
 // 龙骨
 if(big&&!sub){const a=at(st?-.62:-.97),b=at(.87),w=cl(B*.016,.12,.4),h=cl(D*.05,.12,.4);m.set(fe?col:P.wa||'#2a2018',K.PAINT);m.box(0,-D-h*.5+.03,(a[2]+b[2])/2,w,h,(b[2]-a[2])/2)}
 if(!big)return;
 // 舵
 const zs=V[0][2],zr=st&&!sub?at(-.965)[2]:zs;if(!sub){const w=cl(L*.016,.5,2.6),y0=fe?-q0*.8:-q0+.4,y1=-D*(fe?.96:1);m.set(fe?col:P.wa||'#2a2018',K.PAINT);m.tg(tag(c,'h','h0',[0,(y0+y1)/2,zr+(fe?w*.22:0)],{yaw:0,el:0}));m.box(0,(y0+y1)/2,zr-(fe?0:w*.55),cl(B*.008,.06,.2),(y0-y1)/2,w*.55);m.tg()}
 // 舭龙骨
 if(st&&!sub&&L>45){const t=PI*.27,f=pow(cos(t),2/p),u=pow(sin(t),2/p),w=cl(B*.03,.25,.8);m.set(col,K.PAINT);let q=null;for(let i=0;i<=8;i++){const v=at(mx(-.38,.34,i/8)),a=[v[0]*f,v[3]-q0-v[1]*u,v[2]],b=[a[0]+w*.7,a[1]-w*.7,a[2]];if(q)for(const e of[1,-1])plate(m,...[q[0],a,b,q[1]].map(v=>[v[0]*e,v[1],v[2]]));q=[a,b]}}
 // 螺旋桨、大轴、人字架
 if(st&&!(c.lay||[]).some(l=>l[0]==='w')){const N=c.sc??(sub?2:c.ww?L>165||c.tur?4:L>60?2:1:(c.vk||0)>=14.5&&L>70?2:1),r=N===1?min(D*.36,B*.17):min(D*.27,B*(sub?.16:.115)),bl=sub||L<90?3:hi?4:3,yc=sub?-q0-.1:-max(r+.3,D*.60);
  const X=N===1?[[0,-.925]]:N===2?[[sub?.24:.20,sub?-.93:-.90]]:[[.13,-.915],[.29,-.835]];for(const[x,s]of X)for(const e of x?[1,-1]:[1]){const v=at(s),xx=e*x*B,z=v[2]-(N===1?.2:0);if(N>1){/* 大轴从船底伸出来 */const s1=s+(sub?.17:.22),v1=at(s1);m.set('#4a4a48',K.IRON);m.tube([[xx*(sub?1.05:.92),yc+.03*L*(sub?.2:.35),v1[2]],[xx,yc,z]],cl(r*.10,.07,.26),hi?6:4);const q=at(s+.02);m.set(col,K.PAINT);const top=q[3]-q0-q[1]*.6,hx=min(abs(xx)*.55,q[0]*.6)*e;for(const g of[1,-1]){const bx=hx+g*r*.35;plate(m,[xx,yc,q[2]-.35*r],[xx,yc,q[2]+.15*r],[bx,top+.3,q[2]+.25*r],[bx,top+.3,q[2]-.45*r])}}screw(m,xx,yc,z,r,bl,e,hi)}}
 // 潜艇：艏艉水平舵、直舵、艏部压载水舱开口和鱼雷管口
 if(sub){const yc=-q0-.1,a=at(-.955),b=at(.80),k=L/60;m.set('#3a4144',K.PAINT);const fin=(e,x0,x1,z,y,c0,c1)=>{plate(m,[e*x0,y+.05,z+c0],[e*x1,y+.05,z+c1*.7],[e*x1,y+.05,z-c1],[e*x0,y+.05,z-c0])};for(const e of[1,-1]){fin(e,.05,1.75*k,a[2],yc,.9*k,.7*k);fin(e,b[0]*.7,b[0]+1.5*k,b[2],-q0*.75,.8*k,.6*k)}
  m.tg(tag(c,'h','h0',[0,yc-.15,a[2]-1.1*k],{yaw:0,el:0}));m.box(0,yc-.15,a[2]-1.5*k,.06,1.25*k,.62*k);m.tg();m.set('#15191a',K.PAINT);const t=at(.965);for(const e of[1,-1])for(const y of c.tor>4?[-.55,-1.25]:[-.8]){const x=min(.40,t[0]*.7+.05);m.tube([[e*x,y*k-.25,t[2]-1.4],[e*x,y*k-.25,t[2]+.10]],.23,hi?10:6)}
  if(hi){const hp=Math.round(L/3.4);for(let i=0;i<hp;i++){const s=mx(-.55,.55,i/(hp-1)),v=at(s);for(const e of[1,-1]){const x=e*(v[0]+.012);plate(m,[x,-q0+.30,v[2]-.42],[x,-q0+.30,v[2]+.42],[x,-q0+.52,v[2]+.42],[x,-q0+.52,v[2]-.42])}}}}}
