using System;

namespace Autosu.Core;

public sealed record HumanProfile
{
	public bool NaturalSliders { get; set; }

	public bool AdaptiveMotion { get; set; }

	public bool SharedStyle { get; set; }

	public string Name { get; set; } = "通用人手预设";


	public double MaxSpeed { get; set; } = 2200.0;


	public double MaxAcceleration { get; set; } = 18000.0;


	public double TimingBiasMs { get; set; } = -13.0;


	public double TimingSdMs { get; set; } = 42.0;


	public double DwellMs { get; set; } = 48.0;


	public double ReactionDelayMs { get; set; } = 100.0;


	public double Alternation { get; set; } = 0.917;


	public double AimOffsetFraction { get; set; } = 0.3;


	public double Curvature { get; set; } = 0.035;


	public double TapHoldMs { get; set; } = 85.0;


	public int Seed { get; set; } = 271828;


	public int MotionVersion { get; set; } = 5;


	public double MaxJerk { get; set; } = 600000.0;


	public double TravelMaxSpeed { get; set; }

	public double TravelMaxAcceleration { get; set; }

	public SpinnerGesture[] SpinnerGestures { get; set; } = Array.Empty<SpinnerGesture>();


	public ReplaySource[] Sources { get; set; } = Array.Empty<ReplaySource>();


	public string Evidence { get; set; } = "Engineering preset; no personal replay samples; not client-validated";

}
