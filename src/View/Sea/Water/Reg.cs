namespace Era.View.Sea;

// 海、天、海岸、水下、尾迹这一组的部件
public sealed partial class SeaViewParts { static partial void ViewSea(SeaViewParts p) { p.Water = new SeaWater(); p.Wake = new SeaWake(); p.Coast = new SeaCoast(); p.Deep = new SeaDeep(); } }
