// 各年代各国的舰队：船型总表、编制、舰名、旗号
import {CLS,TRAF} from './nv_data.js';
import {CL1} from './nv_cls1.js';
import {CL2} from './nv_cls2.js';
import {CL0} from './nv_cls0.js';
import {CL3} from './nv_cls3.js';
import {CL4} from './nv_cls4.js';
import {CL5} from './nv_cls5.js';
import {CL6} from './nv_cls6.js';
import {CL7} from './nv_cls7.js';
import {CL8} from './nv_cls8.js';
import {kit} from './nv_arm7.js';
import {GUN,groups,arms} from './nv_guns.js';
import {NAT} from './nv_nat.js';
export {GUN,NAT,arms};
const {round,min,max,floor}=Math;
export const ALL={...CLS,...CL0,...CL1,...CL2,...CL3,...CL4,...CL5,...CL6,...CL7,...CL8};
for(const k in CL6)CL6[k].w2=1;for(const[T,e]of[[CL7,6],[CL8,8]])for(const k in T){T[k].w2=1;T[k].cw=e;if(T[k].mas)T[k].tb=1}
for(const T of[CL4,CL6,CL7,CL8])for(const k in T){const c=T[k];c.ww=1;c.g=groups(c).reduce((a,g)=>a+g.nb,0);c.cost=Math.round(c.cost*.05)*10}
// 防空火力：远程高平炮、中口径机关炮、小口径机关炮各按管数折算
const DP={Wb525:1.1,Wb45:1,Wb4:.8,Wf10:.7,Wf130:.4,Wd105:1.05,Wu5:1.35,Wu525:.7,Wi9:.7,Wi10:.6,Wr10:.6,Wj12:.85,Wj127:.2,Wc76:.5,Wu3:.4,
 Xu54:2.2,Xu45:1.9,Xu3:1.3,Xb45:1.3,Xb8:1.7,Xb3:1.6,Xr13:.5,Xr13a:1.9,Xr10:1.7,Xr10s:.8,Xr76:1.2,Xr76a:1.5,Xr15:.1,Xc13:.4,Xc10:.35,Xc10s:.5};
for(const T of[CL6,CL7,CL8])for(const k in T){const c=T[k];let h=0,m=0,l=0;for(const g of c.mt)if(DP[g.g])h+=DP[g.g]*g.n*g.p.length*((g.m??(g.p[0][1]>0))?2:1);const MG={Xu76:3.6,Xr57:2.2,Xr57q:2.6,Xr57d:2.4,Xc57:1.4,Xb40:1.6,Xr45:.8,Xr30:1.2,Xc37:.5,Xr25:.35,Xc25:.35,Xv14:.15};for(const g of c.mt)if(MG[g.g])m+=MG[g.g]*g.n*g.p.length*((g.m??(g.p[0][1]>0))?2:1);for(const[t,q,,L,o]of c.lay)if(t==='aa')for(const p of L){const n=p[1]&&!o?.one?2:1;if(q===8)m+=n*3.2;else if(q===4)m+=n*4;else if(q===2)m+=n*1.6;else if(q===3)l+=n*1.5;else l+=n}c.aaf=[h,m,l]}
// 特拉法加那批船型放进遭遇战：价钱、满编、名字
const O={b100:['一级舰 100 炮',1500,837,100,'三层炮甲板，海军上将的座舰。胜利号就是这一级。','不列颠尼亚|Britannia'],b98:['二级舰 98 炮',1230,738,98,'三层甲板里的便宜货，下层照样是 32 磅炮，近战很硬，跑得慢。','巴夫勒|Barfleur;光荣|Glory;威尔士亲王|Prince of Wales'],b80:['三级舰 80 炮',1060,719,80,'从法国人手里缴来的大两层甲板舰。','卡诺珀斯|Canopus;恺撒|Caesar;福德罗扬|Foudroyant;纪律|Gibraltar'],b74:['三级舰 74 炮',900,590,74,'皇家海军的主力。炮组一分半钟一轮，是当时世界上最快的。',''],b64:['三级舰 64 炮',640,491,64,'老式的轻战列舰，下层只有 24 磅炮。','阿尔戈斯|Argus;狮子|Lion;雷索卢申|Resolution'],bf:['巡航舰 38 炮',380,264,38,'舰队的眼睛。能追能跑，不该去和战列舰对轰。','安菲翁|Amphion;不倦|Indefatigable;香农|Shannon'],
 f80:['80 炮舰',1060,840,80,'下层 36 法磅重炮，一舷投射量比英国的三层甲板舰不差多少。','勇士|Vaillant;伯兰|Berlin'],f74:['74 炮舰',870,690,74,'船造得比英国的又大又快，炮手常年被封锁在港里，练得少。',''],ff:['巡航舰 40 炮',370,330,40,'18 磅炮的大型巡航舰。','坚毅|Constance;贝洛娜|Bellone;弗洛尔|Flore']};
const T0=TRAF.ships();for(const k in O){const[n,cost,crew,g,t,x]=O[k],c=ALL[k]={...ALL[k]};Object.assign(c,{shop:n,cost,crew,g,t,nm:[...new Set([...T0.filter(s=>s.cls===k).map(s=>s.zh+'|'+s.en),...(x?x.split(';'):[])])]})}
for(const k in ALL){const c=ALL[k];c.key=k;c.mg=c.fam?groups(c):[];c.prop??='sail';c.dr??=round(c.L*1.28)/10;c.hp??=round(c.L*c.B*(.62+.2*(c.d||1)));c.crew??=typeof c.n==='number'?c.n:600;c.max=c.pack||c.nmf?99:c.nm?.length||99}
export const cls=k=>ALL[k];
// 舰旗
export const ENS={eg:'egR',ht:'-',my:'-',nv:'nvR',el:'-',cu:'cuE',gk:'gkR',mk:'mkR',pe:'peR',qn:'qnE',ro:'vex',ca:'caR',se:'seR',ri:'vex',ga:'-',de:'-',ha:'haE',mf:'orf',um:'frW',vk:'rav',ag:'wyv',nm:'nmE',tg:'tgE',cr:'crE',ay:'ayE',mo:'moE',sg:'sgE',en:'enG',fq:'frS',ot:'otE',mg:'mgE',es:'burgE',fv:'frLys',az:'-',pt:'ptE',te:'tuE',jn:'-',sw:'swE',hr:'hrE',sp:'burgE',fb:'frW',ec:'enR',nd:'nlE',px:'pxE',au:'hrE',fk:'frW',ge:'gbW7',fr:'frC',gb:'gbE',pr:'pxE',us:'us34',cs:'csaE',pk:'pkE',fi:'frC',ah:'auE',bc:'gbE',rs:'ruE',qb:'qbG',bk:'jpH',bx:'gbE',qg:'qgE',jp:'jpN',bw:'gbE',fz:'frC',gz:'dkE',uz:'us45',mi:'miE',ic:'-',ep:'es',ao:'auE',ru:'ruE',am:'us15',wb:'gbE',wd:'dkE',wf:'frC',wu:'us48',wi:'itN',wr:'ruE',wa:'auE',xb:'gbE',xf:'frC',xu:'us48',xi:'itN',xd:'kmE',xr:'suN',xj:'jpN',xc:'cnE',va:'us50',vb:'gbE',vr:'suN',vc:'cnP',vn:'vnE',za:'us50',zb:'gbE',zr:'suN',zc:'cnP'};
const by=p=>Object.keys(ALL).filter(k=>k.startsWith(p+'_'));
// 一国能选的船，贵的在前
export const LIST={};for(const n in NAT)if(n!=='sp5'){const L=n==='gb'?['b100','b98','b80','b74','b64','bf',...Object.keys(CL5).filter(k=>k.startsWith('b_'))]:n==='fr'?['fr_118','f80','f74','ff']:by(n);LIST[n]=L.sort((a,b)=>ALL[b].cost-ALL[a].cost)}
// 这个年代能用的船
export const pool=(n,era)=>(LIST[n]||[]).filter(k=>!ALL[k].er||!era||ALL[k].er.includes(era));
export const MAXU=24,MAXN=56;
export const unit=k=>ALL[k].cost*(ALL[k].pack||1);
export const cost=A=>Object.entries(A).reduce((s,[k,n])=>s+unit(k)*n,0),count=A=>Object.values(A).reduce((a,b)=>a+b,0),hulls=A=>Object.entries(A).reduce((s,[k,n])=>s+n*(ALL[k].pack||1),0),crews=A=>Object.entries(A).reduce((s,[k,n])=>s+n*(ALL[k].pack||1)*ALL[k].crew,0),guns=A=>Object.entries(A).reduce((s,[k,n])=>s+n*(ALL[k].pack||1)*(ALL[k].g||0),0);
// 轻重：按本国最贵的船分三档，鱼雷艇单算
const tier=(k,m)=>ALL[k].tb||ALL[k].sub?3:unit(k)>m*.6?0:unit(k)>m*.27?1:2;
export const PRE={bal:{name:'均衡',w:[.46,.36,.14,.04]},big:{name:'重舰',w:[.82,.14,.04,0]},lite:{name:'轻舰',w:[.10,.46,.36,.08]}};
// 按资金自动编一支舰队
export function fill(n,B,pre='bal',R=Math.random,lake=0,no,era){const L=pool(n,era).filter(k=>(k!=='es_bri'||lake)&&!(era==='w2'&&ALL[k].mas&&!no?.includes('~'))&&!(no?.includes('-')&&(ALL[k].mas||ALL[k].L<45&&!ALL[k].sub))&&!ALL[k].own&&(!ALL[k].loc||no?.includes('+'))&&!no?.includes(k)),A={};if(!L.length)return A;if(lake&&n==='es'){A.es_bri=13;return A}const m=max(...L.map(unit)),G=[[],[],[],[]];for(const k of L)G[tier(k,m)].push(k);let W=(era==='c6'||era==='c8'?{bal:[.50,.26,.12,.12],big:[.80,.13,.03,.04],lite:[.12,.40,.24,.24]}[pre]:era==='w2'?{bal:[.62,.20,.06,.12],big:[.86,.07,.01,.06],lite:[.14,.42,.16,.28]}[pre]:era==='ww'?{bal:[.56,.18,.10,.16],big:[.84,.06,.02,.08],lite:[.18,.30,.22,.30]}[pre]:PRE[pre].w).slice();if(!G[0].length)W[1]+=W[0];if(!G[1].length){W[0]+=W[1]*.6;W[2]+=W[1]*.4}if(!G[3].length)W[2]+=W[3];if(!G[2].length)W[1]+=W[2];if(!G[0].length&&!G[1].length&&!G[2].length)W=[0,0,0,1];let left=B;/* 二战自动配兵：潜艇一共不超过四条，21 节的老战列舰少带 */const w2=era==='w2'||era==='c6'||era==='c8',add=k=>{if(w2&&(ALL[k].sub&&L.reduce((q,j)=>q+(ALL[j].sub?A[j]||0:0),0)>=4||k==='xf_bre'&&A[k]>=2))return 0;if((A[k]||0)>=ALL[k].max||count(A)>=MAXU||hulls(A)+(ALL[k].pack||1)>MAXN||unit(k)>left)return 0;A[k]=(A[k]||0)+1;left-=unit(k);return 1};
 for(const t of[0,1,2,3]){let q=B*W[t]*1.04;const P=G[t].slice();let i=R()*P.length|0,f=0;while(P.length&&f<P.length){const k=P[i++%P.length];if(unit(k)<=q&&add(k)){q-=unit(k);f=0}else f++}if(t<2)W[t+1]+=q/B*.8}
 const S=[...L].reverse();for(let j=0;j<40;j++){const P=L.filter(k=>unit(k)<=left&&(A[k]||0)<ALL[k].max&&!ALL[k].tb&&tier(k,m)<=(pre==='big'?1:2));if(!P.length||!add(P[R()*P.length|0]))break}if(!count(A))add(S[0]);return A}
// 给一支舰队的每条船起名
export function crewUp(A,n,R=Math.random){const o=[];for(const k of LIST[n]){const c=ALL[k],N=(A[k]||0)*(c.pack||1);for(let i=0;i<N;i++){let zh,en='';const L=c.nm||[];if(c.nmf&&i>=L.length)zh=c.nmf(i-L.length);else if(L.length){const q=L[i%L.length].split('|');zh=q[0]+(i>=L.length?` ${floor(i/L.length)+1}`:'');en=q[1]}else zh=c.name;o.push({cls:k,zh,en:en||'',cost:c.cost})}}return o}
