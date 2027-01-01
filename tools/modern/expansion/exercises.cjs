'use strict';
// 推演只复用地貌，日期约束作用于历史编成。自由模式允许手选同时代所有兵种。
module.exports=function exercises(g) {
    g.ERA.m0.tip='以十年后期的编制为主，伊拉克采用 2003 年旧军装备。战例均为假想，可自由选用本年代装备。';
    function play(era,n,y,nat,mapId,brief,no=[],wx='sun'){
        const a=g.FAME[era], i=a.findIndex(f=>f.n===n);
        const f={n,y,nat,field:'',g:nat.map(k=>g.NAT[k].gen[1]),hyp:1,wx,mapId,brief,no};
        if(i<0)a.push(f);else a[i]=f;
    }
    play('c6','运河西岸',1972,['vf','vr'],'汉诺威平原','法军机械化分队与苏军争夺运河沿岸的道路。林带遮住了轻型侦察车的行迹。');
    play('c8','装甲走廊',1989,['zf','zr'],'富尔达缺口','法军快速部队向丘陵之间推进，苏军由另一侧山脚进入谷地。直升机在两翼活动。',[],'dull');
    play('c8','沙丘遭遇',1988,['zi','za'],'卡莱','借用沙漠地形推演伊拉克装甲部队与美军地面部队的假想遭遇。两翼开阔，双方均有空中支援。');
    play('m0','北方林道',2008,['uf','ur'],'北德平原','法国与俄罗斯的装甲部队在林地间相遇。林间公路方便快速机动，林缘便于步兵隐蔽。',[],'dull');
    const grounded=g.NAT.uq.kinds.filter(id=>g.KIND[id].cls==='air');
    play('m0','沙漠公路',2003,['ua','uq'],'阿拉曼','借用阿拉曼地形推演美军与伊拉克旧军的地面遭遇。伊军飞机留在地面，装甲部队分路接近公路。',
        [...grounded,'ua_113','ua_a10','ua_a10j','ua_f16j','ua_b52j','ua_b2']);
    play('m0','城郊交火',2003,['ub','uq'],'西柏林','英军与伊拉克旧军在城郊接战，借用街区地形推演。双方地面部队沿街道推进，伊军航空兵不出动。',
        [...grounded,'ub_jav','ub_ah','ub_har']);
};
