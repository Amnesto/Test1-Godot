using System.Runtime.InteropServices;

namespace Era.Sim.Sea;

// 给画面和界面多带的几样：每条船还剩几颗水雷、还能放几秒烟、哪条鱼雷正冲着它来、潜艇的空气和通气管、自己有多吵、主动声呐开没开。深度和电池在 ShipSnap 里已经有了
[StructLayout(LayoutKind.Auto)] public struct UnderSnap { public int Mines, Smoke, WarnId; public float WarnDir, WarnT, WarnMiss, Air, Loud; public bool Snort, Ping; }
public sealed partial class SeaSnap
{
    public UnderSnap[] Unders = [];
    partial void TakeUnder(SeaBattle b)
    {
        int n = b.Ships.Length; if (Unders.Length != n) Unders = new UnderSnap[n]; for (int i = 0; i < n; i++) { var s = b.Ships[i]; Unders[i] = new UnderSnap { Mines = s.MinesLeft, Smoke = s.CanSmoke ? s.Eye.SmokeLeft : 0, WarnId = s.WarnId, WarnDir = s.WarnDir, WarnT = s.WarnT, WarnMiss = s.WarnMiss, Air = s.Sub.Air, Loud = s.Loud, Snort = s.Sub.Snort, Ping = s.Eye.SonarOn }; }
    }
}
