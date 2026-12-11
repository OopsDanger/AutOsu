namespace Autosu.Core;

public sealed record NumericRange(double? Min = null, double? Max = null)
{
	public bool Active
	{
		get
		{
			if (!Min.HasValue)
			{
				return Max.HasValue;
			}
			return true;
		}
	}

	public bool Valid
	{
		get
		{
			if ((!Min.HasValue || double.IsFinite(Min.Value)) && (!Max.HasValue || double.IsFinite(Max.Value)))
			{
				return !(Min > Max);
			}
			return false;
		}
	}

	public bool Matches(double? low, double? high, bool includeUnknown)
	{
		if (Active)
		{
			if (low.HasValue && high.HasValue)
			{
				if (!Min.HasValue || high >= Min)
				{
					if (Max.HasValue)
					{
						return low <= Max;
					}
					return true;
				}
				return false;
			}
			return includeUnknown;
		}
		return true;
	}
}
