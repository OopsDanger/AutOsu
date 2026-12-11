using System;

namespace Autosu.Core;

[Flags]
public enum Mods
{
	None = 0,
	NF = 1,
	EZ = 2,
	HD = 8,
	HR = 0x10,
	SD = 0x20,
	DT = 0x40,
	RX = 0x80,
	HT = 0x100,
	NC = 0x200,
	FL = 0x400,
	AT = 0x800,
	SO = 0x1000,
	AP = 0x2000,
	PF = 0x4000,
	CM = 0x400000,
	ScoreV2 = 0x20000000
}
