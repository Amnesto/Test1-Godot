using Godot;

namespace Era.View;

// 镜头在水里时雨丝、雪片收起来
public sealed partial class SkyPart { public void Falling(bool on) { if (_fallI.IsValid) RenderingServer.InstanceSetVisible(_fallI, on); } }
