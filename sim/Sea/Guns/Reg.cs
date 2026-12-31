namespace Era.Sim.Sea;

// 火炮、接舷、船上的人：换掉替身
public sealed partial class SeaParts { static partial void GunsReg(SeaParts p) => p.Guns = new Gunnery(); }
