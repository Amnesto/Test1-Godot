function Add-ModernScenarios {
    $db.FAME.m0=@()
    function Add-Exercise($year,$map,$title,$a,$b,$rule,$att,$wx,$brief,$no=@()) {
        $v=[ordered]@{n=$title;y=$year;nat=@($a,$b);field='';g=@($db.NAT[$a].gen[1],$db.NAT[$b].gen[1]);hyp=1;wx=$wx;mapId=$map;brief=$brief}
        if($rule -eq 'hold'){$v.rule=$rule;$v.att=$att}
        $v.no=@($no | Where-Object {$db.KIND.Contains($_)})
        $db.FAME.m0+=,$v
    }
    Add-Exercise 2001 '潘杰希尔谷地' '谷地交锋' ua ur hold me sun '美军沿谷底进攻，俄军守住河边村落。山脊遮挡视线，双方均无固定翼支援。' @('ua_a10','ua_a10j','ua_b52','ua_b52j','ua_f16','ua_f16j','ur_m29','ur_su24','ur_su25','ur_t22','ur_90','ua_m2b')
    Add-Exercise 2004 '珍宝岛' '封冻江面' uc ur meet '' dull '中俄两支地面部队从江岸相向接近。岛上的柳林遮挡视线，失去掩护的车辆很容易暴露。' @('ur_90','uc_99','uc_j10','uc_h6','ur_t22')
    Add-Exercise 2006 '汉诺威平原' '运河防线' ub ur hold foe clear '英国战斗群在村庄和运河一线防守，俄军需要跨越开阔的农田。双方不投入攻击机。' @('ub_har','ub_tor','ub_ah','ur_su25','ur_su24','ur_t22','ur_90')
    Add-Exercise 2008 '张北' '坝上风云' uc ua hold foe sun '美军向坝上村落进攻，中方在草地和沟渠间布防。本场由双方陆航与战术飞机提供支援。' @('ua_b52','ua_b52j','uc_h6')
    Add-Exercise 2009 '北德平原' '松林边缘' ub uc meet '' mist '英中战斗群在薄雾中相遇。林带和村庄交错，开阔地的视距也会受到天气限制。'
    Add-Exercise 2010 '富尔达缺口' '丘陵对峙' ua ur meet '' clear '美俄装甲部队在两道山脊之间争夺通道。双方均可调动本年代的完整兵力。'
}
