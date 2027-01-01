// 飞机、直升机、导弹：用网页版的造型源码（gen/ 里的副本）拼出来倒成临时文件，再由 Bench.dll SeaHullBake 临时目录 air 压成 data/sea/air/<Look>.prc
// 用法：node air.mjs 临时目录 [键…]
import fs from 'node:fs';import {gen} from './load.mjs';
const {BQ,bevel}=await gen('bevel'),{hex}=await gen('w1_geo'),PL=await gen('w1_pln');await gen('w2_pln');const {SIT,HANG,DIM}=await gen('nv_pln'),{MSL,ROT,HPT,isJ}=await gen('nv_jet'),{FOLD,piece}=await gen('nv_fold'),{SSM,SAM}=await gen('nv_arm7');
const [,,out,...only]=process.argv,{round,max,min,abs,hypot,cos,sin}=Math;fs.mkdirSync(out,{recursive:true});
// Kind：0 机身（弹身） 16 外翼（Which 0 左 1 右） 17 螺旋桨 18 主旋翼 19 折起来的主旋翼 20 尾桨 21 起落架 22 助推器。见 sim/Sea/Hull/AirModel.cs
const K={body:0,wing:16,prop:17,rotor:18,folded:19,tail:20,gear:21,boost:22},HEL=new Set(['sh3','skg','sh2','sh60','wsp','lnx','k25','k27']),JET=new Set(['f4n','a4e','a6e','svx','buc','f14','a18','f18e','f18f','shr','y38','su33','f35c','f35b','j15']);
// 数据表里的键 → 造型的键
const ALI={a6h:'a6e',she:'shr',shb:'shr'},MOD={ahpn:'m_ahpn',tasm:'m_tasm',bul:'m_bul',kss:'m_kss',aim54:'m_aim54',redtop:'m_redtop',aim7:'m_ssp',aim7f:'m_ssp',aim9b:'m_aim9',aim9l:'m_aim9',r60:'m_r60',asroc:'m_asroc',subroc:'m_asroc',ikara:'m_ikara',tp46:'tp46',tp46_p:'tp46_p',ntorp:'ntorp',nbomb:'nbomb',torp:'torp'};
for(const T of[SSM,SAM])for(const k in T)MOD[k]??=T[k].m||'m_'+k;
// 挂架上平时挂什么（空空弹在前）
const HUNG={f4n:['aim7f','aim7f','aim9l','aim9l'],f14:['aim54','aim7f','aim9l'],su33:['aim7f','aim7f','aim9l'],j15:['aim7f','aim7f','aim9l'],f35c:['aim7f','aim7f'],f35b:['aim7f','aim7f'],a18:['aim9l'],f18e:['aim7f','aim7f','aim9l'],f18f:['aim9l'],a4e:['aim9b'],shr:['aim9l'],svx:['aim9b'],y38:['r60']};
const { frenchJets } = await import('../extra/jets.mjs');
frenchJets(JET, HUNG);
class Mesh{constructor(){this.P=[];this.N=[];this.X=[];this.B=[];this.I=[];this.pan=new Map([['-1,-1',0]]);this.D={P:[],N:[],X:[],B:[],I:[]}}
 // g 一件；at 挪到哪；k 编号；w 第几个；hid 平时不画
 add(g,k,w=0,at=[0,0,0],hid=0){if(!g?.i.length)return;const n=g.p.length/3,o=this.P.length/3,q=v=>max(0,min(255,round(v*255)));for(let i=0;i<n;i++){const a=i*4,l=hypot(g.n[a],g.n[a+1],g.n[a+2])||1,W=g.u[a+2],H=g.u[a+3],r=v=>round(v*100)/100,pk=W<0?`${round(W)},${round(H)}`:`${r(W)},${r(H)}`;let p=this.pan.get(pk);if(p===undefined)this.pan.set(pk,p=this.pan.size);if(p>65535)throw Error('板太多');
   this.P.push(g.p[i*3]+at[0],g.p[i*3+1]+at[1],g.p[i*3+2]+at[2]);this.N.push(g.n[a]/l,g.n[a+1]/l,g.n[a+2]/l);this.X.push(g.u[a],g.u[a+1]);this.B.push(q(g.c[a]),q(g.c[a+1]),q(g.c[a+2]),round(g.c[a+3]),k,w,0,hid?8:0,p&255,p>>8)}/* 宽 -9 的小板是专门贴字贴徽的，底板本身不画 */const pl=i=>g.u[i*4+2]<-8&&g.d[i*4+3]>.5;for(let t=0;t<g.i.length;t+=3)if(!pl(g.i[t]))this.I.push(g.i[t]+o,g.i[t+1]+o,g.i[t+2]+o);
  // 机徽、号码：盖在蒙皮上的一层，坐标是离标志中心多少个半径，Part 是标志的种类
  const D=this.D,m=new Map;for(let t=0;t<g.i.length;t+=3){const V=[g.i[t],g.i[t+1],g.i[t+2]];if(round(g.c[V[0]*4+3])===2||V.some(v=>!(g.d[v*4+3]>.5)))continue;const R=g.d[V[0]*4+2],u=V.map(v=>g.d[v*4]/R),v=V.map(v=>g.d[v*4+1]/R);if(!(R>0)||min(...u)>1.1||max(...u)<-1.1||min(...v)>1.1||max(...v)<-1.1)continue;V.forEach((i,j)=>{let e=m.get(i);if(e===undefined){m.set(i,e=D.P.length/3);const a=i*4,l=hypot(g.n[a],g.n[a+1],g.n[a+2])||1,kd=round(g.d[a+3]);D.P.push(g.p[i*3]+at[0],g.p[i*3+1]+at[1],g.p[i*3+2]+at[2]);D.N.push(g.n[a]/l,g.n[a+1]/l,g.n[a+2]/l);D.X.push(u[j],v[j]);D.B.push(255,255,255,round(g.c[a+3]),k,w,0,hid?8:0,kd&255,kd>>8)}D.I.push(e)})}}
 segs(){const S={},f=(n,m)=>{S[n]={P:new Float32Array(m.P),N:new Float32Array(m.N),uv:new Float32Array(m.X),B:new Uint8Array(m.B),I:new Uint32Array(m.I)}};f('M0',this);if(this.D.I.length)f('D0',this.D);return S}}
const part=k=>bevel(PL.part(k)),lin=h=>h?hex(h).map(v=>+v.toFixed(5)):null,r4=v=>Array.isArray(v)?v.map(r4):typeof v==='number'?+v.toFixed(4):v;
function dump(key){const k=ALI[key]||(DIM[key]||ROT[key]?key:MOD[key]);BQ.bev=1;BQ.seg=2;const m=new Mesh,J={key,model:k};
 if(DIM[k]||ROT[k]){const F=FOLD[k],R=ROT[k];J.kind=R?'heli':'plane';if(F){m.add(bevel(piece(k,'in')),K.body);m.add(bevel(piece(k,'ol')),K.wing,0);m.add(bevel(piece(k,'or')),K.wing,1);J.fold={m:F.m,p:[F.x,F.y,F.z],a:F.a||null}}else m.add(part(k+'/body'),K.body);
  if(PL.PROPS[k+'_g']&&k!=='swf'){m.add(part(k+'_g/body'),K.gear);J.gear=k==='d3a'?0:1}
  if(!R&&!JET.has(k)){J.props=r4(PL.PROPS[k]);const g=part(k+'/prop');PL.PROPS[k].forEach((p,i)=>m.add(g,K.prop,i,p))}
  if(R){R.m.forEach((p,i)=>{m.add(part(k+'_mr/body'),K.rotor,i,p);m.add(part(k+'_mf/body'),K.folded,i,p,1)});if(R.t){m.add(part(k+'_tr/body'),K.tail,0,R.t);J.tail=r4(R.t)}J.rotor=r4(R.m);J.R=R.R;J.span=R.W;J.len=R.D;J.sit=[0,R.h]}
  else{[J.span,J.len]=DIM[k];J.sit=r4(SIT[k]);J.hang=HANG[k]||null;J.hpt=HPT[k]||null;J.hung=HUNG[k]||null;J.jet=JET.has(k)?1:0}}
 else{const o=MSL[k]||null;J.kind=o?.L&&!/^t(orp|p46)/.test(k)?'missile':'store';m.add(part(k+'/body'),K.body);if(o?.b)m.add(part(k+'_b/body'),K.boost);if(o)Object.assign(J,{len:o.L,d:o.d,span:o.w});if(o?.b){let a=1e9,b=-1e9;for(let i=0;i<m.P.length;i+=3)if(m.B[i/3*10+4]===0){a=min(a,m.P[i+2]);b=max(b,m.P[i+2])}J.mid=r4((a+b)/2);J.len2=r4(b-a)}}
 const C=PL.CM[k];if(C)J.camo={k:C.k,a:lin(C.a),b:lin(C.b),c:lin(C.c),s:C.s??.23,e:C.e||0,o:C.o||0};J.pan=[...m.pan.keys()].map(s=>s.split(',').map(Number));J.marks=[...new Set(m.D.B.filter((_,i)=>i%10===8))];
 const S=m.segs(),head=Buffer.from(JSON.stringify(J)),segs=[],bufs=[];let off=0;for(const a in S)for(const b in S[a]){const q=Buffer.from(S[a][b].buffer),p=(4-q.length%4)%4;segs.push([a+'.'+b,off,q.length]);bufs.push(q,Buffer.alloc(p));off+=q.length+p}
 const dir=Buffer.from(JSON.stringify(segs)),h=Buffer.alloc(8);h.writeInt32LE(head.length,0);h.writeInt32LE(dir.length,4);fs.writeFileSync(out+'/'+key+'.raw',Buffer.concat([h,head,dir,...bufs]));return[m.I.length/3,m.D.I.length/3,m.pan.size]}
const all=[...Object.keys(DIM).filter(k=>!/^m_/.test(k)),...Object.keys(ROT),...Object.keys(ALI),...Object.keys(MOD)],ks=only.length?only:[...new Set(all)];let bad=0,L=[];for(const k of ks)try{L.push(k+' '+dump(k).join('/'))}catch(e){bad++;console.log(k,'没拼成',e.stack.slice(0,400))}console.log(L.join('  '));console.log('拼了',ks.length-bad,'种，坏',bad);process.exit(bad?1:0);
