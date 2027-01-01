import fs from 'node:fs';
import {generate} from '../bake/modern.mjs';
import {equipment} from './equipment.mjs';
import {register} from './fleets.mjs';

const forces={
  c6:{vf:['vb','法国','frC','法国海军以克莱蒙梭级航母和炮舰型驱逐舰组成远洋编队。十字军负责空中掩护，军旗攻击机必须靠近舰队投弹。']},
  c8:{
    zf:['zb','法国','frC','超级军旗带飞鱼导弹，可在舰队上空截击战之外发起攻击。乔治·莱格级护卫舰配山猫反潜直升机。'],
    zi:['zc','伊拉克','ziE','伊拉克海军以小型舰艇为主。黄蜂级负责反舰齐射，巡逻艇只能在近岸用炮交战。'],
  },
  m0:{
    uf:['ub','法国','frC','戴高乐号可起降阵风和超级军旗改。拉法耶特级用舰炮和飞鱼对海攻击，单舰缺少反潜能力。'],
    uq:['zc','伊拉克','uqE','取 2003 年初的港湾巡逻力量。仅用小型炮艇，正面对抗远洋军舰处于明显劣势。艇号用推演序号。'],
  },
};
const chartsByEra={
  c6:{n:'科西嘉外海',i:8,y:1968,nat:['vf','vr'],ax:90,sp:1.15,oc:1,
    pos:['西面，土伦来路','东面，岛岸外缘'],w:[295,12],s:[.86,78,290],T:8.5,wx:'sun',bio:'med',base:630,
    tip:'假想推演。法军从土伦出海，遇到向西航行的苏联分舰队。北侧岬角伸向深水区，南边是开阔海面。',
    land:[{x:5800,z:17600,r:4500,q:1.5,a:51,h:648,w:1900,cl:24,n:480,s:13},{x:1000,z:13100,r:1400,q:1.2,h:160,w:620,n:120,s:17}],
  },
  c8:{n:'海湾护航线',i:10,y:1987,nat:['zf','zi'],ax:270,sp:.76,
    pos:['东面，护航航道','西面，巡逻区'],w:[320,9],s:[.49,40,320],T:17.5,wx:'mist',vis:16000,bio:'dry',base:52,
    tip:'假想推演。两伊战争期间法国曾派舰护航。假设法舰与伊拉克导弹艇在海湾相遇，双方误判后交火。航道北侧有一座沙岛。',
    land:[{x:2400,z:10800,r:2100,q:1.74,a:36,h:20,w:640,n:160,s:18}],
  },
  m0:{n:'阿卜杜拉水道口',i:6,y:2003,nat:['uf','uq'],ax:300,sp:.22,
    pos:['东侧，外海航道','西侧，河口巡逻区'],w:[304,6],s:[.34,41,307],T:3.5,wx:'mist',vis:4800,bio:'dry',base:26,
    tip:'假想推演。法国没有参加 2003 年的对伊战争。设想法国护卫舰在海湾北部夜航，遇上从港内驶出的伊拉克巡逻艇。浅滩分布在航道两侧。',
    land:[{x:2100,z:7300,r:2100,q:1.6,a:76,h:7,w:1100,n:170,s:16},{x:-2500,z:-7300,r:2100,q:1.42,a:65,h:6,w:1100,n:130,s:16}],
  },
};
function scenarios(era,{db,charts}){
  for(const k of Object.keys(forces[era])) if(k.endsWith('f')) db.NAT[k].cry=db.NAT.xf.cry;
  const m={...chartsByEra[era],drill:1};
  if(charts[era].length<m.i||charts[era][m.i]&&charts[era][m.i].n!==m.n) throw Error(era+' 海图键冲突');
  if(era==='m0'){
    const sameYear=charts.m0.find(q=>q.y===2003);
    const no=[...new Set([...sameYear.no[0],'uf_cdg'])];
    m.no=[no,[...no]];
  }
  charts[era][m.i]=m;
  for(const q of charts[era]){
    const k=era==='c6'&&q.y<1965?'vf_cle':era==='c8'&&q.y<1987?'zf_cle':null;
    if(k){q.no??=[[],[]]; for(const row of q.no) if(!row.includes(k)) row.push(k)}
  }
}
const dir=process.argv[2];
if(dir) fs.mkdirSync(dir,{recursive:true});
for(const [era,nations] of Object.entries(forces)){
  await generate({dir,era,nations,append:true,equipment:era==='c6'?equipment:()=>{},
    fleets:[ctx=>register(era,ctx)],maps:ctx=>scenarios(era,ctx)});
}
