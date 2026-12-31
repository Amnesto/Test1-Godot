# 六国使用同一种游戏飞行物，差异放在每组的出动架数和准备时间。
function Add-FpvTeams {
    $db.MSL.fpv=[ordered]@{n='FPV 无人机';ca=85;r=@(30,1200);v=32;pen=290;kg=0.60;g='fpv';sg=0.65;f=0.04;s='fpv'}
    $tables.guns.msl.fpv=@(3.5,85,'heat_m')
    $i=0
    foreach($nat in 'ya','yk','yb','yc','yr','yp'){
        $id=$nat+'_fpv'
        $n=8-$i
        $t=5+$i
        $tip="三人组，携带 $n 架 FPV。停稳后可从掩体后方或窗口起飞。自动攻击已发现的地面部队，也可右键指定敌军。每次出动一架，换机需 $t 秒。"
        $k=Add-ModernKind $id ($nat+'_rif') 'FPV 无人机操作组' 'FPV 小组' $tip 480
        $k.shop='FPV 无人机组'
        $k.fpv=$n
        $k.reload=$t
        $k.range=$db.MSL.fpv.r[1]
        $k.near=$db.MSL.fpv.r[0]
        $rifle=$k.sq[0]
        $k.sq=$db.resolved[$id].arms=@($rifle,$rifle,$rifle)
        $k.n=3
        foreach($f in 'gr','fst','rg','foeV','sto','snp','mg','bl'){$k.Remove($f)}
        $k.mor=90
        $k.w=0.16
        $k.atk=1
        $k.acc=1
        $i++
    }
}
