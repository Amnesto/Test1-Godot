using Godot;
using Era.Sim;

namespace Era;

public partial class Main : Node3D
{
    int _n;

    public override void _Ready()
    {
        GD.Print(Probe.Hello(), " | ", RenderingServer.GetVideoAdapterName(), " | ", RenderingServer.GetVideoAdapterApiVersion());
        AddChild(new Camera3D { Position = new Vector3(0, 1.5f, 4) });
        AddChild(new DirectionalLight3D { RotationDegrees = new Vector3(-45, 40, 0), ShadowEnabled = true });
        AddChild(new MeshInstance3D { Mesh = new CapsuleMesh(), Position = new Vector3(0, 1, 0) });
    }

    public override void _Process(double dt)
    {
        if (++_n != 20) return;
        var a = OS.GetCmdlineUserArgs();
        if (a.Length > 0) { GetViewport().GetTexture().GetImage().SavePng(a[0]); GetTree().Quit(); }
    }
}
