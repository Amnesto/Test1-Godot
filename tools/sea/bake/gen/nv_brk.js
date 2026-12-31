// 船身的结构：一发炮弹开多大的口子，船身还扛不扛得住，什么时候断。
// 船身当一根梁看，从船头到船艉分成一段段。每段靠船底、两舷和甲板一圈板子连着；口子把这一圈削掉一截，削得太多就从那里断开。
const {min,max,abs,pow,cbrt,sqrt,round}=Math,cl=(x,a,b)=>x<a?a:x>b?b:x;
const iron=c=>c.fam==='iron'&&!c.wd,fbOf=c=>c.fb??(1.9+2.1*(c.d||1)),drOf=c=>c.dr||c.B*.3;
// 舷侧的厚度，米。木船越大板子和肋骨越厚：小早三四厘米，六十米的战列舰六十来厘米；铁船不算装甲，就是船壳板
export const wall=c=>c.wt_??=iron(c)?.006+.00012*c.L:cl(.035*pow(c.L/12,1.7),.03,.65);
// 一发炮弹在这条船上撕开的口子有多大（半径，米）。w 弹重磅 he 爆炸力倍数 am 弹种 D 口径米
export function bite(c,w,he,am,D){const fe=iron(c),t=wall(c);if(am==='grape')return D*.2;
 if(am==='shl')return .42*cbrt(w*he)*(fe?cl(.50-.0045*(c.L-40),.24,.5):cl(pow(.05/t,.3),.42,1.1));
 /* 穿甲弹进了舱才炸，把板子从里往外掀 */if(am==='ap'&&he)return max(D*.75,.42*cbrt(w*he*.5)*(fe?.19:.4));/* 实心弹：钻一个洞；薄船板会顺着木纹撕开一片，厚橡木会自己合拢 */return D*(fe?.6:cl(pow(.12/t,.45),.55,1.7))}
// 船身一圈有多长，削掉多少算断
const girth=c=>2*(fbOf(c)+drOf(c))+c.B,limit=c=>iron(c)?cl(1.15-.0045*c.L,.62,1):c.L>46?1.15:cl(.95-.010*(c.L-12),.6,.95);
// 在 z（船艉 -.5 到船头 .5）削掉一段。R 口子半径，x 倍数，rm 是撞出来的（当场就断）
export function gird(S,T,z,R,x=1,rm=0){const c=T.c;if(T.gone||T.sink||T.brk||c.fam==='raft'||c.fam==='reed')return null;const n=max(5,round(c.L/6)),K=T.gk_??=new Float32Array(n),ds=c.L/n,g=girth(c),a=2*min(R,(fbOf(c)+drOf(c))*.9)/g*x*(iron(c)&&c.L>60?.5:1);let b=0;for(let i=0;i<n;i++){const d=abs(((i+.5)/n-.5-z)*c.L);if(d<R+ds/2)K[i]+=a*(d<=ds/2?1:1-(d-ds/2)/R);if(K[i]>K[b])b=i}const l=limit(c);
 /* 小船打散了架，从伤得最重的地方断 */if(K[b]>l||T.hp<0&&c.L<46&&K[b]>.3*l)return snap(S,T,K[b]>l&&abs(((b+.5)/n-.5-z)*c.L)<R+ds?z:(b+.5)/n-.5,R,rm);return null}
// 断了：口子比船宽还大就是碎成一堆，小一些就是断成两截
export function snap(S,T,z,R,rm=0){if(T.gone||T.sink||T.brk)return;const c=T.c,q=R/c.B,n=c.L>60?2:q>.75?7:q>.42?4:2;const B=T.brk={z,R,n};T.water=1;T.how_='brk';T.eng=0;S.hurt(T,S.pois(T.n*(.2+.5*min(1,q))),null);S.say({k:'brk',u:T.id,z,R,n,ram:rm});S.say({k:'msg',s:n>3?`${T.nh}被炸得粉碎`:`${T.nh}断成了两截`,u:T.id,side:T.side,bad:1,big:c.L>30?1:0});return B}
