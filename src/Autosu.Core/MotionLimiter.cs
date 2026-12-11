using System;
using System.Runtime.CompilerServices;

namespace Autosu.Core;

public sealed class MotionLimiter
{
	[CompilerGenerated]
	private HumanProfile _003Cprofile_003EP;

	private Vec acceleration;

	public Vec Position { get; private set; }

	public Vec Velocity { get; private set; }

	public MotionLimiter(Vec initial, HumanProfile profile)
	{
		_003Cprofile_003EP = profile;
		Position = initial;
	}

	private static Vec Cap(Vec v, double limit)
	{
		if (!(v.Length > limit))
		{
			return v;
		}
		return v * (limit / v.Length);
	}

	public Vec Step(Vec target, Vec targetVelocity, Vec targetAcceleration, double dt, bool spinner = false)
	{
		double speedLimit = ((spinner || _003Cprofile_003EP.TravelMaxSpeed <= 0.0) ? _003Cprofile_003EP.MaxSpeed : Math.Min(_003Cprofile_003EP.MaxSpeed, _003Cprofile_003EP.TravelMaxSpeed));
		double num = ((spinner || _003Cprofile_003EP.TravelMaxAcceleration <= 0.0) ? _003Cprofile_003EP.MaxAcceleration : Math.Min(_003Cprofile_003EP.MaxAcceleration, _003Cprofile_003EP.TravelMaxAcceleration));
		double jerkLimit = ((spinner || _003Cprofile_003EP.AdaptiveMotion) ? _003Cprofile_003EP.MaxJerk : Math.Min(_003Cprofile_003EP.MaxJerk, num * 40.0));
		if (_003Cprofile_003EP.AdaptiveMotion)
		{
			Vec vec = (target - Position) / dt;
			Vec vec2 = (vec - Velocity) / dt;
			Vec vec3 = (vec2 - acceleration) / dt;
			Vec vec4 = vec * (-1.0 / dt);
			if ((targetVelocity.Length > 1.0 || targetAcceleration.Length > 1.0 || (vec4.Length <= num && (vec4 - vec2).Length / dt <= jerkLimit && vec4.Length / dt <= jerkLimit)) && vec.Length + vec2.Length * vec2.Length / (2.0 * jerkLimit) <= speedLimit && vec2.Length <= num && vec3.Length <= jerkLimit)
			{
				Position = target;
				Velocity = vec;
				acceleration = vec2;
				return Position;
			}
		}
		double num2 = (_003Cprofile_003EP.AdaptiveMotion ? 32 : 24);
		Vec v = targetAcceleration + (target - Position) * (num2 * num2) + (targetVelocity - Velocity) * (2.0 * num2);
		v = Cap(v, num);
		if (_003Cprofile_003EP.AdaptiveMotion)
		{
			Vec vec5 = acceleration + Cap(v - acceleration, jerkLimit * dt);
			Vec a2 = Cap(acceleration, Math.Max(0.0, acceleration.Length - jerkLimit * dt));
			if (!Safe(vec5))
			{
				double num3 = 0.0;
				double num4 = 1.0;
				for (int i = 0; i < 32; i++)
				{
					double num5 = (num3 + num4) / 2.0;
					if (Safe(Vec.Lerp(a2, vec5, num5)))
					{
						num3 = num5;
					}
					else
					{
						num4 = num5;
					}
				}
				vec5 = Vec.Lerp(a2, vec5, num3);
			}
			acceleration = vec5;
			Velocity += acceleration * dt;
			Position += Velocity * dt;
			return Position;
		}
		acceleration += Cap(v - acceleration, jerkLimit * dt);
		acceleration = Cap(acceleration, num);
		Velocity = Cap(Velocity + acceleration * dt, Math.Max(speedLimit, Velocity.Length));
		Position += Velocity * dt;
		return Position;
		bool Safe(Vec a)
		{
			return (Velocity + a * dt).Length + a.Length * a.Length / (2.0 * jerkLimit) <= speedLimit + 1E-08;
		}
	}
}
