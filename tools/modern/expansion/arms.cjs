'use strict';
// 在现有武器、弹药和动作的基础上派生。单兵上限与射程沿用游戏战场尺度。
module.exports=function arms(g,p,arm) {
    function add(key,base,n,fields,ammo,mesh=key) {
        const w=g.ARM[key]={...g.ARM[base],n,key,...fields};
        delete w.jam;
        arm.ALIAS[key]='mx_'+mesh;
        p.weapons.arm[key]={...p.weapons.arm[base],a:ammo};
        delete p.weapons.arm[key].by;
    }
    add('mas49','slr','MAS 49/56 半自动步枪',{mag:10,c:1.85},'c75f');
    add('mat49','stl','MAT-49 冲锋枪',{mag:11,c:.85},'p9');
    add('aa52','l7','AA-52 通用机枪',{},'c75f');
    add('anf1','l7','AANF1 通用机枪',{},'m80','aa52');
    add('frf1','l96','FR F1 狙击步枪',{mag:10,c:6,r:650,L:480,p:.92},'c75f');
    add('frf2','l96','FR F2 狙击步枪',{mag:10,c:5.5,r:770},'m118');
    add('famas','l85','FAMAS F1 突击步枪',{mag:10,c:1.3,r:420},'m193');
    add('minimi','m249','米尼米轻机枪',{},'m855');
    arm.ALIAS.minimi='m249';
    function launcher(key,base,n,d,kg,v,heat,r) {
        add(key,base,n,{kg,v,heat,r},key);
        p.ammo.rows[key]={...p.ammo.rows.cg84,m:kg,n:n+'弹',d,dc:d,v,p0:heat};
    }
    launcher('apx73','rpg2','LRAC 73 毫米火箭筒',73,1.5,100,280,180);
    launcher('apx89','cg','LRAC F1 89 毫米火箭筒',89,2.2,295,400,360);
    launcher('apilas','cg','APILAS 112 毫米火箭筒',112,4.3,293,700,320);
    // 单兵防空武器沿用统一的肩射动作。发射架与瞄具的操作由整组人员代表。
    add('mistral','stn','西北风防空导弹',{aam:'mistral'});
    g.MSL.mistral={...g.MSL.stn,n:'西北风',r:[260,1600],v:690,pk:[.75,.5]};
    p.weapons.arm.mistral={msl:'mistral'};
    p.guns.msl.mistral=[18.7,90,'sam_m'];
    // 二十世纪末的钢盔和当代法军防护分组。伊拉克沿用旧式军服。
    for(const [n,protection] of [['vf,zf,zi,uq','hStl'],['uf','plate00']]) {
        const match='nat='+n+' cls=inf,gen,art';
        if(!p.kinds.rules.some(rule=>rule[0]===match))p.kinds.rules.push([match,'arm='+protection]);
    }
};
