using System.Collections.Generic;
using Godot;

namespace Era.View.Sea;

// 自检用：把这一帧真送给显卡的每一件东西的位置和名目交出来。看不看得见由自检自己拿快照去对，不信画面自己记的“画没画”
public delegate void SeaSent(string what, Vector3 p);
static class SeaAudit
{
    public static void Rows(Row16<ShipInst> r, string what, SeaSent o) { if (r != null) for (int i = 0; i < r.N; i++) { ref var d = ref r.D[i]; o(what, new(d.A.W, d.B.W, d.C.W)); } }
    public static void Rows(Batch b, string what, SeaSent o) { if (b != null) for (int i = 0; i < b.N; i++) { ref var d = ref b.D[i]; o(what, new(d.Ox, d.Oy, d.Oz)); } }
}
public sealed partial class SeaFleetView
{
    public void Sent(SeaSent o) { foreach (var q in _sets.Values) foreach (var r in q.All()) SeaAudit.Rows(r, "船", o); foreach (var f in _fl.Values) SeaAudit.Rows(f.B, "旗", o); SeaAudit.Rows(_lamp, "灯", o); }
}
public sealed partial class SeaCrew
{
    public void Sent(SeaSent o) { foreach (var l in new[] { _kv, _alt }) foreach (var k in l) if (k != null) { foreach (var b in k.View) SeaAudit.Rows(b, "人", o); foreach (var b in k.Shade) SeaAudit.Rows(b, "人的影子", o); } SeaAudit.Rows(_rope, "绳", o); }
}
public sealed partial class SeaPlanes
{
    public void Sent(SeaSent o) { foreach (var a in _sets.Values) foreach (var r in a.All()) SeaAudit.Rows(r, "飞机鱼雷导弹", o); SeaAudit.Rows(_mines, "水雷", o); SeaAudit.Rows(_drums, "深弹", o); }
}
public sealed partial class SeaWreck
{
    public void Sent(SeaSent o) { foreach (var r in _b) SeaAudit.Rows(r, "残骸", o); }
}
