// 印加沿海的巴尔萨木筏：单数根轻木捆成一排，中间长两边短，上面架一层芦秆甲板；大筏竖人字桅挂棉布方帆，靠插在木头缝里的活动木板掌握方向
// 坐标同 nv_wood.js：+z 筏头 +y 上 +x 左舷
import {K} from './nv_ship.js';
import {mx} from './nv_yard.js';
import {oars} from './nv_wood.js';
const {abs,max,min,round,cos,sin,PI}=Math;
// c：lg 木头根数 dk 甲板 [z起,z止]（占半长） hut 草棚 [z起,z止,半宽,高] cn 王家的布篷 [z起,z止,半宽,高] gu 活动木板几对
export function balsa(Y){const{c,F,m,hi}=Y,P=c.pl,L2=F.L2,B2=F.B2,n=c.lg||9,r=B2/n*.98,sp=Y.spots,yt=.12+r*2-.06;
 for(let i=0;i<n;i++){const u=(i/(n-1))*2-1,x=u*(B2-r),f=1-.30*abs(u)**1.3-(i%3===1?.02:0),b=1-.08*abs(u)-(i%2?.015:0),k=r*(.94+.10*((i*7%5)/5)),a=P.log?.[i%P.log.length]||P.hu;Y.tube([[x,.12+r*.1,-L2*b],[x,.12+r*.05,-L2*b*.4],[x,.12+r*.05,L2*f*.5],[x,.12+r*.25,L2*f]],[k*.94,k,k,k*.90],a,hi?9:5);
  /* 锯平的端头 */if(hi)for(const e of[1,-1]){const z=e>0?L2*f+.01:-L2*b-.01,y=.12+r*(e>0?.25:.1);m.set(P.cut||'#cdb98a',K.PAINT);const o=m.v(x,y,z,0,0,e);for(let j=0;j<=9;j++){const t=j/9*2*PI;m.v(x+cos(t)*k*.92,y+sin(t)*k*.92,z,0,0,e)}for(let j=0;j<9;j++)m.I.push(o,o+1+j,o+2+j)}}
 // 横木和捆绳
 const yb=.12+r*1.02;for(const t of hi?[-.80,-.46,-.12,.22,.52]:[-.8,-.1,.5]){Y.tube([[-B2*.98,yb+.08,t*L2],[B2*.98,yb+.08,t*L2]],.10,P.wa||'#6a5030',5);if(hi)for(let i=0;i<n;i++){const x=((i/(n-1))*2-1)*(B2-r);Y.box(x,yb+.10,t*L2+.02,.05,.13,.16,'#b8a272')}}
 const[d0,d1]=c.dk||[-.62,.40],yd=yb+.24;Y.box(0,yd-.04,(d0+d1)/2*L2,B2*.90,.05,(d1-d0)/2*L2,P.dk||'#b39a62',K.DECK);if(hi)for(let z=d0*L2+.3;z<d1*L2;z+=.55)Y.box(0,yd+.02,z,B2*.90,.012,.035,'#8a7443');F.lv.push([d0,d1,yd]);
 // 活动木板（guara）
 if(c.gu)for(const e of[1,-1])for(const s of[-.86,.66])for(let i=0;i<c.gu;i++)Y.box(e*B2*(.18+.36*i),.15+r+.35,(s-.05*i)*L2,.035,.95,.20,'#8d7048',K.PLANK);
 if(c.hut){const[a,b,w,h]=c.hut,z0=a*L2,z1=b*L2;Y.prism([[w,z0],[w,z1],[-w,z1],[-w,z0]],yd,yd+h,P.wall||'#a8925a',K.PLANK,{top:0});for(const e of[1,-1]){m.set(P.roof||'#8d7644',K.PLANK);m.quad([e*(w+.30),yd+h-.16,z0-.30],[e*(w+.30),yd+h-.16,z1+.30],[0,yd+h+w*.70,z1+.30],[0,yd+h+w*.70,z0-.30]);const o=m.n,z=e>0?z1:z0;m.set(P.wall||'#a8925a',K.PLANK);m.v(-w,yd+h,z,0,0,e);m.v(w,yd+h,z,0,0,e);m.v(0,yd+h+w*.66,z,0,0,e);m.I.push(o,o+1,o+2)}Y.box(0,yd+h*.45,z1+.03,w*.32,h*.45,.03,'#2a2218')}
 if(c.cn){const[a,b,w,h]=c.cn,z0=a*L2,z1=b*L2,N=8;for(const z of[z0,z1])for(const e of[1,-1])Y.tube([[e*w,yd,z],[e*w,yd+h,z]],.05,'#8a6a3c',5);for(let i=0;i<N;i++){const u=mx(z0-.2,z1+.2,i/N),v=mx(z0-.2,z1+.2,(i+1)/N);m.set(P.cloth?.[i%P.cloth.length]||'#a5281f',K.PAINT);for(const e of[1,-1])m.quad([0,yd+h+.45,u],[0,yd+h+.45,v],[e*(w+.2),yd+h-.02,v],[e*(w+.2),yd+h-.02,u]);for(const e of[1,-1])m.quad([e*(w+.2),yd+h-.02,u],[e*(w+.2),yd+h-.02,v],[e*(w+.2),yd+h-.32,v],[e*(w+.2),yd+h-.32,u])}Y.box(0,yd+.28,(z0+z1)/2,.55,.26,.45,'#c9a24a');if(hi)for(const e of[1,-1])for(let i=0;i<5;i++)Y.tube([[e*w,yd+h,z1],[e*(w+.10*(i-2)),yd+h+.75,z1+.05*i]],.03,['#c9a24a','#2f7a5a','#a5281f'][i%3],4)}
 // 人字桅：两根细木在顶上捆到一起
 for(const s of c.ms||[])for(const e of[1,-1])Y.tube([[e*B2*.62,yb+.1,s.z],[e*B2*.22,s.H*.62,s.z],[0,s.H*.985,s.z]],[.085,.075,.05],P.mast||'#8a6a3c',6);
 if(c.oa)oars(Y,c.oa,-.60,.52,yd+.22,()=>B2-.10,1.5,{r:.03,bw:.12,ph:.1,in:.4});
 const inH=z=>{const h=c.hut||c.cn;return h&&z>h[0]*L2-.5&&z<h[1]*L2+.5?h[2]+.35:0};
 for(let i=0;i<(c.oa||0);i++)for(const e of[1,-1])sp.push({k:'row',rw:e>0?'l':'r',ab:[e*(B2-.50),yd,mx(-.60,.52,i/max(1,c.oa-1))*L2],a:0});
 const N=c.cr?.[1]||6;for(let i=0;i<N;i++){const z=mx(d0+.05,d1-.04,(i+.5)/N)*L2,e=i%2?1:-1,w=inH(z),x=min(B2*.86,max(w,B2*(.12+.52*((i*5%7)/6))));sp.push({k:'mar',ab:[e*(w?max(w,B2*.72):x),yd,z],a:e*1.1,sg:e})}
 sp.push({k:'off',ab:[0,yd,d1*L2-.5],a:0});if(!c.oa||c.ms?.length)sp.push({k:'helm',ab:[B2*.35,yd,d0*L2+.35],a:0});c.en=null}
