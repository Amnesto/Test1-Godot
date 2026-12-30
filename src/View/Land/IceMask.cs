using Era.Sim;

namespace Era.View;

// 网页导出的 ICE 会被最后一个冰湖覆盖。地貌码 12 包含所有湖的实际轮廓，保留 ICE 已有的薄岸。
// 这里只合并两个图层，改的是各个画面部件自己打开的 .view 副本。
static class IceMask
{
    public static void Fill(LandData land, byte[] ice)
    {
        if (ice == null) return;
        foreach (var lake in land.Lakes)
            if (lake.Ice)
            {
                for (int i = 0; i < ice.Length; i++)
                    if (land.Code[i] == 12) ice[i] = 255;
                break;
            }
    }
}
