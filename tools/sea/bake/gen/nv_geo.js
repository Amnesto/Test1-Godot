// 按船型表把整条船拼出来：近、远两档细节
import * as T from 'three';
import {shipGeo} from './nv_ship.js';
import {loft,Yard} from './nv_yard.js';
import {rigB,sailB,ropeB} from './nv_rig.js';
import {woodShip,galley,yamato,canoe,junk} from './nv_wood.js';
import {steamShip,fullRig} from './nv_iron.js';
import {poly,longship,cog,louchuan,raft2,reed} from './nv_old.js';
import {balsa} from './nv_raft.js';
import './nv_iron8.js';import './nv_iron9.js';import './nv_iron10.js';import './nv_ptus.js';import './nv_ptgb.js';import './nv_ptsu.js';import './nv_ptcn.js';
import {keel} from './nv_keel.js';
import {dress} from './nv_fine.js';
import {wfit,seat} from './nv_sfit.js';
import {SQ} from './nv_ship.js';
import {GUN} from './nv_guns.js';
const {min,max}=Math,FAM={wood:woodShip,oar:galley,jp:yamato,can:canoe,jk:junk,iron:steamShip,pol:poly,clk:longship,cog,lou:louchuan,fan:raft2,reed,raft:balsa};
const join=(a,b)=>{const g=new T.BufferGeometry,n=a.attributes.position.count;for(const k in a.attributes){const p=a.attributes[k],q=b.attributes[k],o=new p.array.constructor(p.array.length+q.array.length);o.set(p.array);o.set(q.array,p.array.length);g.setAttribute(k,new T.BufferAttribute(o,p.itemSize,p.normalized))}const i=a.index.array,j=b.index.array,I=new Uint32Array(i.length+j.length);I.set(i);for(let k=0;k<j.length;k++)I[i.length+k]=j[k]+n;g.setIndex(new T.BufferAttribute(I,1));g.boundingSphere=a.boundingSphere;return g};
export function geoFor(c){if(!c.fam)return shipGeo(c);const o={c,lod:[]};c.tg=null;for(const l of[0,1]){const F=loft(c),y=new Yard(c,F,l);y.m.cf=c;c.en=c.en0;for(const g of c.mg)g.mu=null;FAM[c.fam](y,GUN);if(SQ.k&&c.fam==='iron')dress(y);keel(y);let R;if(c.rig==='ship'){const r=fullRig(y);wfit(y,r);y.fix();const e=ropeB(y,{Q:[],X:{}},l);R={hull:y.m.geo(),sail:r.sail(l),rig:join(r.rope(l),e)};if(!l){o.M=r.M;o.X=r.X;o.Q=r.Q||r.M}}else{const r=rigB(y);seat(y,r,l);wfit(y,r);y.fix();R={hull:y.m.geo(),sail:sailB(y,r,l),rig:ropeB(y,r,l)};if(!l){o.M=r.M;o.X=r.X;o.Q=r.Q||r.M}}o.lod.push(R);if(!l){o.mm=y.mm;o.F=F;o.guns=y.guns;o.spots=y.spots;o.fn=y.fn;o.X.en=c.en}}
 const F=o.F,W=[];for(let i=0;i<=20;i++){const s=i/20*2-1;W.push([F.half(s,0),F.at(s,0,1)[2]])}/* 木筏前头是中间长两边短 */if(o.c.fam==='raft')for(const p of W){const t=p[1]/F.L2;if(t>.7)p[0]=F.B2*max(.08,(max(0,1-t)/.3)**.77)}o.wl=W;return o}
