'use strict';
const copy=structuredClone;
module.exports=function rosters(g,p,arm){
    function mapModels(nat,k,r) {
        const own=s=>nat+'_'+s;
        if(k.cls==='veh'){r.crew=own('tnk');return;}
        if(k.cls==='air'){r.pilot=own(k.hel?'plt':'jet');return;}
        if(k.cls==='art')r.model=own('crw');
        else if(k.cls==='gen')r.model=own('hq');
        else r.model=own('rif');
        k.model=r.model;
    }
    // 既有 2000、2020 年代指挥组、炮组、车组、飞行员改穿本军军服。保留已经独立制作的美军精锐。
    for(const nat of ['ua','ub','ur','uc','ya','yb','yr','yc','yk','yp']){
        for(const id of [...g.NAT[nat].kinds,nat+'_hq'])
            if(!['ua_ran','ua_mar','ya_ran','ya_mar'].includes(id)) mapModels(nat,g.KIND[id],g.resolved[id]);
    }
    for(const nat of ['xf','xi','xc'])for(const id of g.NAT[nat].kinds)
        if(g.KIND[id].cls==='air')g.resolved[id].pilot=nat+'_plt';
    function add(nat,source) {
        const old=g.NAT[source],cw=old.cw,fr=nat.endsWith('f'),cold=cw===6,late=cw===10;
        const short=fr?'法国':'伊拉克',name=fr?'法国陆军与空军':late?'伊拉克军（2003 年）':'伊拉克军（两伊战争）';
        const n=g.NAT[nat]={era:old.era,ww:1,w2:1,cw,kinds:[],mix:copy(old.mix),name,short,
            css:fr?'#3263a4':'#68773e',css2:fr?'#254770':'#47582e',rgb:fr?[.46,.69,.98]:[.71,.8,.43],
            gen:[nat+'_hq',short+'战斗群指挥官',short+'先遣队指挥官'],names:{}};
        if(!g.order.nat.includes(nat))g.order.nat.push(nat);
        g.NW[nat]=arm.NW[nat]=g.NW[source];
        function unit(key,base,cd,label,tip,cost,opts={}) {
            const id=nat+'_'+key;
            const k=g.KIND[id]={...copy(g.KIND[base]),nat,cw,cd,label,tip,...opts};
            const r=g.resolved[id]=copy(g.resolved[base]);
            for(const s of ['eras','vs','not','shop','fst','rg'])delete k[s];
            mapModels(nat,k,r);
            if(k.cls==='inf'||k.cls==='gen'){
                if(['grd','par'].includes(key))r.model=k.model=id;
                k.n=k.sq.length;r.arms=copy(k.sq);
                if(!late||!fr)delete k.nv;
            }
            if(k.cls==='art'&&p.guns.art[base])p.guns.art[id]=p.guns.art[base];
            if(k.cls==='air'&&k.an)k.an=g.AIR[k.ac].n;
            if(k.cls!=='gen'){
                n.kinds.push(id);k.cost=cost;
                const type=k.cls==='inf'&&k.n>4?'班':k.cls==='air'?'分队':k.cls==='veh'?'车':'组';
                n.names[id]=Array.from({length:24},(_,i)=>cd+' · 第 '+(i+1)+' '+type);
            }
            if(!g.order.kind.includes(id))g.order.kind.push(id);
        }
        const squad=(key,from,title,tip,cost,text,changes={})=>unit(key,from,title,title,tip,cost,{sq:text.split(' '),...changes});
        const cart=(key,from,vh,title,label,tip,cost,opts={})=>unit(key,from,title,label,tip,cost,{vh,range:Math.max(...g.VEH[vh].w.map(w=>w.r)),...opts});
        const air=(key,from,ac,title,tip,cost)=>unit(key,from,title,g.AIR[ac].n,tip,cost,{ac});
        if(fr) {
            if(cold){
                squad('rif','vb_rif','步枪班','MAS 49/56 半自动步枪配合 AA-52 机枪，班内有一具轻型火箭筒。',390,'aa52 apx73 mat49 mas49 mas49 mas49 mas49 mas49 mas49 mas49');
                squad('par','vb_par','伞兵班','伞兵携 MAT-49 冲锋枪与两挺机枪，适合在村落附近接战。',540,'aa52 aa52 mat49 mat49 mat49 mas49 mas49 mas49 mas49 mas49');
                squad('lrac','vb_cg','LRAC 73 火箭筒组','两具 73 毫米火箭筒，需靠近目标再开火。',285,'apx73 apx73 mas49');
                squad('snp','vb_snp','FR F1 狙击组','一名狙击手与一名观察员，携 7.5 毫米 FR F1 步枪。',215,'frf1 mas49');
            }else{
                squad('rif',source+'_rif','机械化步兵班',late?'FAMAS 步枪配米尼米轻机枪，乘步战车接近目标。':'FAMAS 步枪搭配通用机枪和 LRAC F1 火箭筒。',late?465:430,
                    late?'minimi apx89 famas famas famas famas famas famas':'anf1 apx89 famas famas famas famas famas famas');
                squad('par',source+'_par','伞兵突击班','两挺机枪分组掩护，能搭乘美洲豹直升机转移。',615,
                    late?'minimi minimi famas famas famas famas famas famas':'anf1 anf1 famas famas famas famas famas famas');
                squad('lrac','vb_cg','LRAC F1 小组','89 毫米火箭筒，主要对付轻装甲目标。',335,'apx89 famas famas');
                squad('apilas','vb_cg','APILAS 反坦克组','携带重型一次性火箭筒，发射后从备份筒补充。',415,'apilas famas famas');
                squad('snp',source+'_snp','FR F2 狙击组','7.62 毫米狙击步枪配瞄准镜，观察员兼顾近距离警戒。',235,'frf2 famas');
                if(late)squad('sam','ub_star','西北风防空组','近程红外制导导弹，守卫装甲部队上空。',460,'mistral famas famas');
            }
            unit('gpm','vb_gpm','AA-52 机枪组','AANF1 三脚架通用机枪','以 7.62 毫米北约弹提供持续的压制火力。',430,{gun:'vf_aa52'});
            unit('81','vb_81','81 毫米迫击炮','MO-81 迫击炮','班组可搬运的步兵支援炮，适合隔着矮墙射击。',455);
            if(cold){
                unit('106','va_106','106 毫米无后坐力炮','M40 106 毫米无后坐力炮','发射破甲弹，炮班需要开阔的后方空间。',500);
                unit('105','vb_l5','105 毫米榴弹炮','105 毫米 Mle 1950 榴弹炮','牵引式轻榴弹炮，在远处支援步兵。',750,{gun:'vf_105'});
                unit('40','vb_bof','博福斯高炮','博福斯 40 毫米高射炮','防备低空飞机，必要时也能对地射击。',520);
                cart('vci','vb_432','amxvci','AMX-13 VCI','AMX-13 VCI 装甲运兵车','装载一个步兵班，车顶机枪负责掩护。',410);
                cart('aml','vb_sal','aml90','AML-90','AML-90 轮式装甲车','轻型侦察车，薄装甲底盘搭配 90 毫米低压炮。',525);
                cart('13','vr_pt','amx13','AMX-13/90','AMX-13/90 轻型坦克','摇摆炮塔配自动装弹装置，轻型底盘防护有限。',680);
                cart('30','vb_cen','amx30','AMX-30B','AMX-30B 主战坦克','法国早期主战坦克，105 毫米炮以 G 型破甲弹对付装甲。',945,{mbt:1});
                air('puma','vb_wes','puma','美洲豹','运输直升机，可载 16 名步兵，舱门机枪提供掩护。',610);
                air('alou','vb_sco','alou3','云雀 III','轻型反坦克直升机，每架携带四枚 SS.11 导弹。',760);
                air('mir3','vb_hun','mir3','幻影 IIIE','两架对地挂载的幻影，携带两门 30 毫米航炮及火箭、炸弹。',1120);
                air('mir3b','vb_hun','mir3b','幻影 IIIE · 轰炸','双机编队，每架携四枚 250 千克常规炸弹。',1190);
            }else{
                unit('mil','zb_mil','米兰导弹组','米兰反坦克导弹组','射手持续瞄准目标，由导线传递修正指令。',575);
                unit('155','za_155','TRF1 榴弹炮','TRF1 155 毫米牵引榴弹炮','远距离炮火支援，阵前需要为弹道留出空间。',995,{gun:'zf_trf'});
                cart('vab','vr_btr','vab','VAB','VAB 轮式装甲运兵车','四轮底盘，乘员两人，后舱可再载十名步兵。',450);
                cart('10p','zr_bmp','amx10p','AMX-10P','AMX-10P 步兵战车','20 毫米机关炮，车后舱载八人。',675);
                cart('10rc','vb_sal','amx10rc','AMX-10 RC','AMX-10 RC 轮式侦察车','六轮侦察车配备 105 毫米炮，适合远距离支援。',765);
                if(late)cart('lec','ub_ch2','leclerc','勒克莱尔','勒克莱尔 S2 主战坦克','三人车组，120 毫米滑膛炮采用自动装填，配有热像仪。',2130,{mbt:1});
                else {
                    cart('30','zb_chf','amx30b2','AMX-30B2','AMX-30B2 主战坦克','改进火控，105 毫米主炮能用脱壳弹，另带一门 20 毫米同轴炮。',1130,{mbt:1});
                    cart('aa','zr_aa','amxdca','AMX-13 DCA','AMX-13 DCA 双联自行高炮','履带底盘载双联 30 毫米高射炮。',730);
                }
                air('puma','vb_wes','puma','美洲豹','运送十六名步兵，舱门机枪提供掩护。',620);
                air('gaz','zc_gz','gazhot','小羚羊 HOT','两架轻型反坦克直升机，每架挂四枚 HOT 导弹。',1080);
                if(late){
                    air('mir2k','ua_f16','mir2k','幻影 2000C','双机编队，各携两枚魔术 2 自卫弹和两枚常规炸弹。',1300);
                    air('mir2kd','ub_tor','mir2kd','幻影 2000D','双座攻击型，每架四枚 250 千克常规炸弹，无内置航炮。',1450);
                }else{
                    air('jag','zb_har','jag','美洲豹 A 攻击机','双发攻击机，携航炮、火箭弹和常规炸弹。',1210);
                    air('mirf1','za_f16','mirf1','幻影 F1C','双机编队，双联装 30 毫米航炮，另配两枚魔术导弹。',1250);
                }
            }
            squad('hq',source+'_hq','指挥组','负责各分队之间的通信和指挥。',0,cold?'pst pst mat49 mas49 mas49 mas49':'pst pst famas famas famas famas');
        }else{
            squad('rif','vr_rif','步兵班','以 AKM 步枪为主，配 RPK 轻机枪和一具 RPG-7。',330,'rpk rpg7 akm akm akm akm akm akm akm',{mor:late?76:82});
            squad('grd','vr_vdv','共和国卫队班','一挺 PKM、一挺 RPK 和一具 RPG-7，训练优于普通步兵。',490,'pkm rpk rpg7 akm akm akm akm akm akm',{mor:99});
            squad('rpg','vn_rpg','RPG-7 小组','两名火箭筒手由两名步枪手掩护。',300,'rpg7 rpg7 akm akm',{mor:86});
            squad('snp','vr_snp','SVD 射手组','半自动精确射手步枪，搭配一名观察员。',215,'svd akm');
            squad('sa7','vr_sa7','箭-2 防空组','早期红外导弹，对低空慢速目标较有效。',300,'sa7 sa7 akm');
            unit('dsk','vr_dsk','德什卡重机枪','DShK 12.7 毫米重机枪','大口径机枪，可拦截低空直升机。',465);
            unit('82','vr_82','82 毫米迫击炮','82 毫米步兵迫击炮','轻型曲射火力，跟随步兵占领村落。',435);
            unit('spg','zr_spg','SPG-9','SPG-9 无后坐力炮','三脚架炮发射破甲弹，对轻装甲威胁较大。',470);
            unit('sag','vr_sag','萨格尔导弹组','9M14 反坦克导弹组','早期手动控制导弹，近距离有较大盲区。',510);
            unit('d30','zr_d30','D-30 榴弹炮','D-30 122 毫米榴弹炮','牵引式野战炮，用间接火力支援步兵。',835);
            cart('btr','vr_btr','b60iq','BTR-60PB','BTR-60PB 轮式运兵车','薄装甲和大口径机枪，可运送一个步兵班。',430);
            cart('bmp','vr_bmp','bmp1iq','BMP-1','BMP-1 步兵战车','八名载员，73 毫米炮和手动制导反坦克导弹。',600);
            cart('bmp2','zr_bmp','bmp2iq','BMP-2','BMP-2 步兵战车','搭载七名步兵，配备 30 毫米机关炮和反坦克导弹。',785);
            cart('55','vr_55','t55iq','T-55','T-55 中型坦克','早期 100 毫米坦克炮，普通钢装甲。',765);
            cart('62','vr_62','t62iq','T-62','T-62 主战坦克','四人车组，配 115 毫米滑膛炮。',865);
            cart('69','zc_69','t69iq','69-II 式','69-II 式坦克','中国出口型坦克，100 毫米炮配激光测距仪。',835);
            cart('72','zr_72','t72m1','T-72M1','T-72M1 出口型主战坦克','三人车组，125 毫米炮配自动装弹机，使用较早出口型弹药。',1080,{mbt:1});
            // 八种车竞争同一预算。保留辅助车每军至多一辆的限制，同时让自行高炮有机会入选。
            cart('aa','zr_aa','z4iq','石勒喀','ZSU-23-4 自行高炮','四联 23 毫米机关炮，随装甲部队提供低空掩护。',715,{w:.39});
            const reserve=late?'库存装备，2003 年战例中不出动。':'';
            air('mi8','vr_mi8','mi8iq','米-8T','苏制运输直升机，可运送二十四人。'+reserve,710);
            air('mi25','zr_mi24','mi24iq','米-25','出口型武装直升机，带火箭与方阵反坦克导弹。'+reserve,1280);
            air('m21','vr_m21','m21iq','米格-21','轻型喷气式战斗机，兼带小型炸弹。'+reserve,925);
            air('f1','za_f16','mirf1iq','幻影 F1EQ','法制出口型战斗机，挂两枚魔术导弹和两枚常规炸弹。'+reserve,1210);
            if(!late)air('su25','zr_su25','su25iq','苏-25K','近距支援攻击机，挂火箭弹和四枚 250 千克炸弹。',1320);
            squad('hq','vr_hq','指挥组','联络所属装甲车组与步兵。',0,'pst pst akm akm akm akm');
        }
    }
    for(const pair of [['vf','vb'],['zf','zb'],['zi','zr'],['uf','ub'],['uq','ur']])add(...pair);
};
