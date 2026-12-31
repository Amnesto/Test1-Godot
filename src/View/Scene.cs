using System.Text.Json;
using Era.Sim;
using Godot;

namespace Era.View;

// 天空、粒子、灯这些陆战海战共用的部件只认识它，不认识地图、部队和船。Stage（陆战）和 SeaStage（海战）都实现它
public interface IScene
{
    Node3D Root { get; } Rid Scenario { get; } Camera3D Cam { get; } Quality Q { get; } bool Shot { get; } bool Paused { get; }
    Vector3 Eye { get; } float Fovk { get; } float Dt { get; } double Real { get; }
    float Clock { get; }                                             // 特效走的钟，秒。陆战就是战场时间；海战倍速高，烟和水柱按慢一些的画面时间走，不然一闪就没了
    Sim.Sky Sky { get; } float Hour { get; } JsonElement Desc { get; }    // Desc：地图说明里的 gp、so 决定配色；没有就用欧洲的
    Mood Light(JsonElement pal); float Floor(float x, float z); float ShadowFar { get; }   // 天光；地面或水面有多高；影子画多远
    Vector3 Wind { get; } Vector3 Sun { get; set; } float Night { get; set; } float Rain { get; set; } float Snow { get; set; } float Haze { get; set; } Color SunCol { get; set; } // 除了风都由天空部件填
    bool Sees(Vector3 c, float r);                                   // 球在不在镜头里
}
