using Era.View;
using Godot;

namespace Era.Ui;

// 一场仗的界面，陆战（Play）和海战（Sea.SeaPlay）共同的那一面。Shell 里不分陆海的地方只认它
public interface IPlay
{
    bool Paused { get; } Quality Q { get; }
    void Frame(double dt); void After(double dt); void Input(InputEvent e);    // 画面走这一帧以前、以后；没被控件吃掉的输入
    void Pause(bool on); void SetSpeed(float v); void PaceReset();
    void Rebuild(); void Requality(); void Close();                            // 界面重搭（换了大小）；画质换档，仗接着打；收场
}
// 载入器。不要了就每帧叫 Drop 直到返回 true；关门时用 Kill 等到收完
public interface ILoad { bool Drop(); void Kill(); }

public sealed partial class Play : IPlay { bool IPlay.Paused => Paused; Quality IPlay.Q => S.Q; }
