'use strict';
// 车体、碰撞箱和舱室一起从旧模板派生。长度为游戏车体长，非炮管伸出后的全长。
const shape = require('../extra/vehicle-spec.json');
const copy = structuredClone;
const pt = (a,...scales) => a.map((n,i)=>scales[i]===undefined?n:Math.round(1e5*n*scales[i])/1e5);
module.exports = function machines(g,p) {
    const {guns,ammo}=p;
    function gun(id,base,n,fields,rounds) {
        g.GUN[id]={...copy(g.GUN[base]),n,...fields};
        guns.guns[id]={...copy(guns.guns[base]),...rounds};
    }
    // 破甲弹为主的早期型号采用游戏的 apIsHt 布置。弹道和防护值为同代同类弹药的近似。
    function heat(id,n,cal,v,m,pen,he,hm,burst) {
        gun(id,'grm',n,{cal,v,ht:pen,kg:hm,he:[hm,he,.68],R:he,kp:.68},
            {sm:.48,he:{m:hm,v:v*.9,b:burst},ht:{m,v,b:cal>90?'heat_l':'heat_m'}});
    }
    heat('cn90f1','90 毫米 CN 90 F1',90,750,3.65,320,9,5.3,'he76');
    heat('cn90f3','90 毫米 CN 90 F3',90,950,3.65,320,9,5.3,'he76');
    heat('cn105f1','105 毫米 CN 105 F1（G 型破甲弹）',105,1000,10.95,400,11.5,12,'he105');
    gun('cn105fl','m68b','105 毫米 CN 105 F1（尾翼稳定脱壳弹）',{v:1525,ap:[370,10000],ht:400},
        {ap:{m:3.8,v:1525,k:'Rod',dc:26},he:{m:12,v:700,b:'he105'},ht:{m:10.95,v:1000,b:'heat_l'}});
    heat('cn105f2','105 毫米 CN 105 F2',105,800,10,350,11,12,'he105');
    gun('cn120','m256','120 毫米 CN 120-26',{ap:[590,12000],v:1750},
        {ap:{m:3.8,v:1750,k:'Rod',dc:25}});
    gun('a46iq','a46','125 毫米 2A46（出口型早期弹）',{ap:[315,8000],v:1780},
        {ap:{m:3.9,v:1780,k:'Rod',dc:30,d:34,vc:1300}});
    for(const [name,shell] of [['ap','穿甲弹'],['he','榴弹']]) {
        ammo.rows['f20_'+name]={...ammo.rows['ac20m_'+name],n:'法国 20 毫米'+shell,m:.12,v:1050};
        ammo.rows['dca30_'+name]={...ammo.rows['a42_'+name],n:'法国 30 毫米高射炮'+shell,m:.36,v:1080};
    }
    function vehicle(id,base,n,fields={},fit=null,weapon=null) {
        const a=g.VEH[base],v=g.VEH[id]=Object.assign(copy(a),{n},fields);
        const b=g.BOX[id]=copy(g.BOX[base]),l=g.LAY[id]=copy(g.LAY[base]);
        l.k=id;
        guns.veh[id]=fit??copy(guns.veh[base]);
        if(weapon) {
            const [key,cycle,r]=weapon,t=g.GUN[key];
            Object.assign(v.w[0],{g:key,cal:t.cal,ap:t.ap,c:cycle,r}); l.cal=t.cal;
        }
        if(shape[id]) {
            const {len,wid,hgt,turZ}=shape[id],x=wid/a.wid,y=hgt/a.hgt,z=len/a.len;
            Object.assign(v,{len,wid,hgt});
            l.h=b.h=pt(b.h,x,y,y,z,z);
            if(b.t) b.t=pt(b.t,x,x,y,z,z);
            l.yt*=y; l.ti*=x;
            l.U=b.u=b.u.map(u=>pt(u,x,y,z,x,y,y,z,z));
            const dz=turZ===undefined?0:turZ-b.u[0][2];
            b.u[0][2]+=dz;
            if(l.bus) l.bus=pt(l.bus,x,x,y,y,z,z);
            for(const [k,r] of Object.entries(l.P)) {
                l.P[k]=pt(r,x,x,y,y,z,z);
                if(k==='ring'){l.P[k][4]+=dz;l.P[k][5]+=dz;}
            }
            // 炮塔乘员的坐标系以炮塔为原点，炮塔平移只应用在车体坐标上。
            for(const seat of l.S) { seat.x*=x;seat.y*=y;seat.z*=z; }
            for(const w of v.w) {w.p=pt(w.p,x,y,z);if(w.tur)w.p[2]+=dz;}
        }
        return {v,b,l};
    }
    let {v,l}=vehicle('amx13','pt76','AMX-13/90',{wt:15,arm:[40,20,15],hp:59,v:11.4,turn:.74,am:0,stab:0},{mg:'m80'},['cn90f3',4,1050]);
    // 摇摆炮塔和自动装填。发动机在前，后置炮塔，两名炮塔乘员。
    l.S[0].r='g'; l.S[0].n='炮手'; Object.assign(l.S[1],{k:4,r:'c',n:'车长'});l.cm=1;
    l.C={s:'gL cR dC',w:[0,0],en:'F'};l.en='F';l.P.eng=[.1,.91,.43,1.1,1,2.1];
    l.S[2].x=-.56; l.P.fuel=[-.77,.8,.48,.96,-1.93,-1.53];
    vehicle('amxvci','f432','AMX-13 VCI',{wt:15,cap:10,arm:[20,15,10],hp:55,v:11});
    ({v,l}=vehicle('aml90','sal','AML-90',{wt:5.5,arm:[12,10,8],v:15.5,hp:37,turn:.7},{mg:'m80'},['cn90f1',6,950]));
    v.w.length=l.C.w.length=2;
    vehicle('amx30','cen','AMX-30B',{wt:36,arm:[105,40,30],v:12.2,turn:.63,hp:98,stab:0,fc:1},{hmg:'m2ap',mg:'m80'},['cn105f1',7.2,1300]);
    Object.assign(g.VEH.amx30.w[1],{ap:21,r:760,sd:'m50'});
    ({v,l}=vehicle('vab','b60','VAB 4×4',{wt:13.8,crew:2,cap:10,arm:[13,10,8],v:16.1,am:1,rearRamp:1},{hmg:'m2ap'}));
    v.w.length=1; v.w[0].ap=21; l.S.length=2;l.C={s:'dL cR',w:[1],en:'F'};l.en='F';
    l.P.eng=[.15,.91,.57,1.43,.38,1.52];l.P.fuel=[-.94,.94,.51,.92,-2.52,-2.07];
    ({v,l}=vehicle('amx10p','bmp2','AMX-10P',{wt:14.2,cap:8,arm:[30,16,12],v:12.3,stab:0},{mg:'m80',ac:['f20_ap','f20_he']}));
    v.w.length=l.C.w.length=2;Object.assign(v.w[0],{cn:20,ap:30,iv:.085});v.w[1].sd='m60';
    ({v,l}=vehicle('amx10rc','sal','AMX-10 RC',{wt:15.8,crew:4,arm:[35,16,12],v:14.4,vr:6.6,nv:1,fc:.8,am:1,hp:63},{mg:'m80'},['cn105f2',7,1250]));
    l.S.push({...l.S[1],r:'l',n:'装填手',k:2,z:-.45});l.C.s='cR gL dC lL'; l.C.ld={0:3};
    vehicle('amx30b2','cen','AMX-30B2',{wt:37,arm:[105,40,30],v:12.5,turn:.68,hp:99,stab:0,nv:1,fc:.68},{mg:'m80',ac:['f20_ap','f20_he']},['cn105fl',6.6,1450]);
    Object.assign(g.VEH.amx30b2.w[1],{cn:20,ap:30,r:900,nb:4,iv:.085});
    ({v,l}=vehicle('amxdca','z4','AMX-13 DCA 30',{wt:17.2,crew:3,arm:[30,16,12],v:10.6,nv:0},{ac:['dca30_ap','dca30_he']}));
    v.aa={...v.aa,g:'双联 30 毫米高射炮',b:2,ca:30,n:8}; Object.assign(v.w[0],{ap:40,cn:30,nb:8,iv:.05});
    l.S.length=3;l.C={s:'dL cL gR',w:[2],en:'F'};l.en='F';l.P.eng=copy(g.LAY.amx13.P.eng);l.P.fuel=copy(g.LAY.amx13.P.fuel);l.S[0].x=-.56;
    ({v,l}=vehicle('leclerc','ch2','勒克莱尔 S2',{crew:3,wt:56,arm:[600,88,45],ah:[900,230,50],hp:147,v:13.8,vr:7.5,turn:.8,fc:.39},{mg:'m80',hmg:'m2ap'},['cn120',5.5,1500]));
    Object.assign(v.w[1],{sd:'m50',ap:21,r:760});
    l.S.splice(2,1);l.dr=2;l.C={s:'cR gL dC',w:[1,1,0]};l.S[1].x=Math.abs(l.S[1].x);l.S[1].s=1;
    vehicle('t72m1','t72','T-72M1',{arm:[335,80,45],ah:[440,115,45],wt:41.5,nv:1,fc:.94},null,['a46iq',8.6,1350]);
    for(const [src,name] of Object.entries({t55:'T-55',t62:'T-62',t69:'69-II 式',b60:'BTR-60PB',bmp1:'BMP-1',bmp2:'BMP-2',z4:'ZSU-23-4'}))
        vehicle(src+'iq',src,name+'（伊拉克）');
    for(const key of ['amx10p','amxvci','bmp1iq','bmp2iq'])if(!g.SPF3.split(' ').includes(key))g.SPF3+=' '+key;
};
