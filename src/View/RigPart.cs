namespace Era.View;

// 火炮、车辆、飞机、马队
public sealed partial class RigPart : IPart
{
    public void Prepare(Stage s) { }
    public void Load(Stage s) { }
    public void Frame(Stage s) { }
    public void Unload(Stage s) { }
}
