using System;
using System.Numerics;

namespace Era.Sim;

public sealed partial class SquadBrain
{
    sealed class Team { }
    Team _team; bool Hitch() => false; void Unhitch() { _team = null; } bool Walking(int i, Sol s) => false;
    public void Wrecked(float kg) { var a = A; a.Broken = true; a.P.Dead = true; Tell($"{U.Name} 的{a.K.Label}被打坏了"); if (Armed) Abandon(); }
}
