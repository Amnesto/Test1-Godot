namespace Era.View;

// 部件清单，画的顺序就是这个。每个部件一个文件，文件名同类名，放在 src/View/ 下
public static class PartList
{
    public static IPart[] All() => [new SkyPart(), new TerrainPart(), new WaterPart(), new PlantPart(), new HousePart(), new RigPart(), new TroopPart(), new FxPart(), new AudioPart(), new MarkPart()];
}
