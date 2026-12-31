namespace Era.View.Sea;

// 船、残骸、船员、飞机这一组的部件
public sealed partial class SeaViewParts { static partial void ViewShip(SeaViewParts p) { p.Ships = new SeaFleetView(); p.Wreck = new SeaWreck(); p.Crew = new SeaCrew(); p.Planes = new SeaPlanes(); } }
