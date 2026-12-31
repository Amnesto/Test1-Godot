function Add-Exercise($year,$map,$title,$a,$b,$rule,$att,$wx,$brief,$no=@()) {
        $v=[ordered]@{n=$title;y=$year;nat=@($a,$b);field='';g=@($db.NAT[$a].gen[1],$db.NAT[$b].gen[1]);hyp=1;wx=$wx;mapId=$map;brief=$brief}
        if($rule -eq 'hold'){$v.rule=$rule;$v.att=$att}
        $v.no=@($no | Where-Object {$db.KIND.Contains($_)})
        $db.FAME[$db.NAT[$a].era]+=,$v
    }
function Add-ModernScenarios {
    $db.FAME.m0=@()
    Add-Exercise 2001 '潘杰希尔谷地' '谷地交锋' ua ur hold me sun '美军沿谷底进攻，俄军守住河边村落。山脊遮挡视线，双方均无固定翼支援。' @('ua_a10','ua_a10j','ua_b52','ua_b52j','ua_b2','ua_f16','ua_f16j','ur_m29','ur_su24','ur_su25','ur_t22','ur_90','ua_m2b','ua_113')
    Add-Exercise 2004 '珍宝岛' '封冻江面' uc ur meet '' dull '中俄两支地面部队从江岸相向接近。岛上的柳林遮挡视线，失去掩护的车辆很容易暴露。' @('ur_90','uc_99','uc_j10','uc_h6','ur_t22')
    Add-Exercise 2006 '汉诺威平原' '运河防线' ub ur hold foe clear '英国战斗群在村庄和运河一线防守，俄军需要跨越开阔的农田。双方不投入攻击机。' @('ub_har','ub_tor','ub_ah','ur_su25','ur_su24','ur_t22','ur_90')
    Add-Exercise 2008 '张北' '坝上风云' uc ua hold foe sun '美军向坝上村落进攻，中方在草地和沟渠间布防。本场由双方陆航与战术飞机提供支援。' @('ua_b52','ua_b52j','ua_b2','uc_h6')
    Add-Exercise 2009 '北德平原' '松林边缘' ub uc meet '' mist '英中战斗群在薄雾中相遇。林带和村庄交错，开阔地的视距也会受到天气限制。'
    Add-Exercise 2010 '富尔达缺口' '丘陵对峙' ua ur meet '' clear '美俄装甲部队在两道山脊之间争夺通道。双方均可调动本年代的完整兵力。'
}

function Add-Exercises20 {
    $db.FAME.m2=@()
    Add-Exercise 2020 '北德平原' '林间公路' ya yr meet '' clear '美俄机械化先遣队在林带之间接近。两翼可以绕过沿路的村镇。美军以较早的装甲车组参战。' @('ya_ng','ya_m1','ya_m2b','ya_b2','ya_b2m','ya_b52j','yr_t22')
    Add-Exercise 2021 '珍宝岛' '冰河哨所' yc yr hold foe dull '俄军横越封冻的河道。中方利用岛上林木和两岸地势组织防御。双方没有固定翼支援。' @('yc_j10','yc_j16','yc_h6','yr_m29','yr_su25','yr_su34','yr_t22')
    Add-Exercise 2022 '富尔达缺口' '山口防御' yb yr hold foe sun '英国守军控制丘陵间的通路，俄军沿山脊推进。本场仅允许战术飞机支援。' @('yr_t22')
    Add-Exercise 2023 '西柏林' '街区争夺' yb yc meet '' mist '薄雾遮住街道尽头的路口。英中双方都可投入步兵和战车，本场不投入重型轰炸机。' @('yc_h6')
    Add-Exercise 2024 '巴斯托涅' '林缘据守' yk yr hold foe clear '乌克兰守军在林缘的村庄布防。俄军从村外的坡地展开，林中道路连接两翼。'
    Add-Exercise 2024 '阿拉曼' '沙地走廊' yp yb meet '' sun '伊朗与英国的机械化部队在沙地上相遇。起伏的地形为车辆提供掩护，两翼地势较为开阔。'
    Add-Exercise 2025 '张北' '旷野突击' ya yc hold me clear '美军从开阔地向村庄进攻。中方战斗群可从两翼反击。双方具备完整航空支援。'
    Add-Exercise 2026 '汉诺威平原' '平原交锋' ya yr meet '' sun '美俄两支合成部队争夺平原的交通线。可自由选用本年代装备，调整部署与空中支援。'
}
