using System.Collections.Generic;
using System.Linq;
using Era.Sim;
using Era.View;
using Godot;

namespace Era.Dev;

public partial class UiTest
{
    // 部署暂停时，只改画面快照。让全表导弹同时出现在镜头前，逐帧检查标记的增加和清除。
    IEnumerable<float> Missiles()
    {
        Sh.Begin(Mk(M.Arg("map2", "m095"), Rule.Meet, 0, ("zr", "c8", -1), ("za", "c8", -1)));
        foreach (var x in Loaded()) yield return x;
        var p = Sh.Play; var s = p.S; s.SeeAll = false;
        int mine = First(_ => true), foe = First(_ => true, false);
        var q = s.B.U[mine];
        Sh.Rig.Jump(q.X, q.Z, 125, .4f, .7f);
        yield return .6f;
        var b = s.B; var cam = s.Cam.GlobalTransform;
        var db = PhysDb.Get; var ms = s.Db.Msl.Keys.Select(db.Missile).ToArray();
        int n = ms.Length;
        b.Fly = new Flying[n + 4]; b.NFly = b.Fly.Length;
        void Put(int i, AmmoDef ammo, int u, float dist = 70)
        {
            var pos = Stage.N(cam * new Vector3((i % 8 - 3.5f) * 6, (1.5f - i / 8) * 5, -dist));
            b.Fly[i] = new Flying { Id = 500 + i, P = pos, Pp = pos, V = Stage.N(cam.Basis.X * 200), T0 = s.T - 1,
                Ammo = (short)ammo.Id, State = 1, Man = -1, Un = u, Fac = p.U[u].Fac };
        }
        for (int i = 0; i < n; i++) Put(i, ms[i], mine);
        Put(n, ms[0], foe); b.U[foe].SeenBy = 0;
        Put(n + 1, db.Ammo.First(a => a.Guide == Guide.None && a.Thrust > 0), mine);
        Put(n + 2, ms[0], mine); b.Fly[n + 2].State = 0;
        Put(n + 3, ms[0], mine, -70);
        var tags = p.Hud.Flags;
        yield return .5f;
        Ok(tags.MissileCount == n, $"全表 {n} 种导弹应各标一个，实标 {tags.MissileCount}，不标未发现敌弹、无制导火箭、已消失弹或身后弹");
        b.U[foe].SeenBy = 1u << s.Me;
        yield return .3f;
        Ok(tags.MissileCount == n + 1, "发现敌方发射单位后增加一个敌弹标记");
        Shot("u_missiles");
        b.NFly = 0;
        yield return .3f;
        Ok(tags.MissileCount == 0, "导弹飞行结束后标记一并清除");
    }
}
