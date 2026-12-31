namespace Era.View.Sea;

// 特效和声音接进海战画面。Bodies：飞机导弹那一格还空着时，由特效先拿方块和细筒顶一下，免得天上只有尾烟
public sealed partial class SeaViewParts { static partial void ViewFx(SeaViewParts p) { p.Fx = new SeaFx { Bodies = p.Planes == null }; p.Sound = new SeaSound(); } }
