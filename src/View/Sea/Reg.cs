namespace Era.View.Sea;

// 海战画面分三组做，各自在自己目录里实现对应的一格：
//   ViewSea  海、天、海岸、水下、尾迹（src/View/Sea/Water/，还有 SeaStage、SeaCam、SeaSky）
//   ViewShip 船、残骸、船员、飞机（src/View/Sea/Ships/）
//   ViewFx   火光、烟、水柱、大火、声音（src/View/Sea/Fx/ 和 src/View/Audio/）
public sealed partial class SeaViewParts
{
    static partial void ViewReg(SeaViewParts p) { ViewSea(p); ViewShip(p); ViewFx(p); }
    static partial void ViewSea(SeaViewParts p); static partial void ViewShip(SeaViewParts p); static partial void ViewFx(SeaViewParts p);
}