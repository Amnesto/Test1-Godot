namespace Era.Sim.Sea;

// 探测、水下两个系统在这里换掉替身
public sealed partial class SeaParts { static partial void UnderReg(SeaParts p) { p.Sense = new SeaWatch(); p.Under = new SeaBelow(); } }
