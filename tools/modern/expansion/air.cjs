'use strict';
const dims = require('../extra/vehicle-spec.json');
const copy = structuredClone;
module.exports=function aircraft(g,p) {
    g.MSL.magic1={...g.MSL.aim9,n:'R.550 魔术 1',pk:[.46,.33],v:455};
    g.MSL.magic2={...g.MSL.aim9l,n:'R.550 魔术 2',pk:[.72,.62],v:475};
    p.guns.msl.magic1=p.guns.msl.magic2=[89,157,'aam'];
    function frame(id,base,n,fields={},weapons=null) {
        const a=g.AIR[base], b=g.AIR[id]={...copy(a),n,...fields};
        delete b.model;
        if(b.hel) b.doorModel=a.doorModel||base;
        else b.rackModel=a.rackModel||base;
        const q=g.AB[id]=copy(g.AB[base]),l=g.LAYA[id]=copy(g.LAYA[base]);
        l.q=q;
        p.guns.air[id]=weapons??copy(p.guns.air[base]);
        if(!dims[id])return b;
        const {len,span}=dims[id],z=len/a.len,x=span/a.span;
        Object.assign(b,{len,span});
        if(b.hel)b.rr=span/2;
        q.h[0]*=x; q.z=q.z.map(v=>v*z);q.c[0]*=x;q.c[1]*=z;
        if(q.w){q.w[0]*=x;q.w[1]*=z;q.w[2]*=z;}
        for(const pt of [...q.e,...q.s,...l.T]) {pt[0]*=x;pt[2]*=z;}
        for(const r of l.S) {r.x*=x;r.z*=z;}
        l.e=q.e;
        return b;
    }
    frame('alou3','sco','SA 316B 云雀 III',{cap:0,msl:['ss11',4]});
    frame('puma','wes','SA 330 美洲豹',{cap:16,v:42,hp:40,turn:.91});
    frame('gazhot','gz','SA 342M 小羚羊',{msl:['hot',4]});
    const cannon={guns:[['aden_ap',2]]};
    frame('mir3','hun','幻影 IIIE',{v:121,gun:3,am:5,rk:[6,12],bomb:[250,2]}, {...cannon,rk:'rk_68'});
    frame('jag','har','美洲豹 A',{v:110,hp:54,bomb:[250,4],aam:['magic1',2]}, {...cannon,rk:'rk_68'});
    for(const [id,n,missile] of [['mirf1','幻影 F1C','magic1'],['mir2k','幻影 2000C','magic2']]) {
        const a=frame(id,'f16cas',n,{gun:3,am:5,sap:34,bomb:[250,2],aam:[missile,2]},cannon);
        delete a.agm;
    }
    // 旧式 2000D 没有内置航炮。这里选常规投弹任务，不模拟机外激光照射。
    frame('mir2kd','tor4','幻影 2000D',{gun:0,am:0,bomb:[250,4],aam:['magic2',2]},{});
    g.AB.mir2kd.e=g.LAYA.mir2kd.e=[[0,0,-4.2]];
    g.AB.puma.h=[1.08,.62,3.33];
    g.AB.puma.e=g.LAYA.puma.e=[[.438,3,-.67],[-.438,3,-.67]];
    for(const i of [0,1]){
        const s=g.AB.puma.s[i], r=g.LAYA.puma.S[i];
        s[1]=1;s[2]=2.91;r.y=1.98;r.z=2.91;
    }
    g.AB.jag.e=g.LAYA.jag.e=[[.52,0,-4.29],[-.52,0,-4.29]];
    for(const id of ['mir2kd','mir2k','mir3'])g.AB[id].w=[g.AIR[id].span/2,-4.97,2.15,-.24,.05];
    g.AB.mirf1.w=[g.AIR.mirf1.span/2,-3.3,1.1,.24,.45];
    const strike=frame('mir3b','mir3','幻影 IIIE（轰炸挂载）',{bomb:[250,4],bm:1,alt:75,stk:125,low:1},cannon);
    strike.model='mir3';delete strike.rk;delete strike.atk;
    for(const [base,n] of Object.entries({mi8:'米-8T',mi24:'米-25',m21:'米格-21',su25:'苏-25K',mirf1:'幻影 F1EQ'}))
        frame(base+'iq',base,n+'（伊拉克）');
    // 出口型米-25使用 9M17 而非米-24V 的 9M114。近似同类无线电指令制导。
    g.MSL.falanga={...g.MSL.att,n:'9M17P 方阵',r:[280,1500],v:170,ca:142,pen:460};
    p.guns.msl.falanga=[31.5,142,'msl_m'];
    g.AIR.mi24iq.msl=['falanga',4];
};
