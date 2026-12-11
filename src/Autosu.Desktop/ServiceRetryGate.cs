using System;
using System.IO;

namespace Autosu.Desktop;

internal sealed class ServiceRetryGate
{
	private int failures;

	private double retryAt;

	private bool missing;

	public bool CanAttempt(double now, bool executableExists)
	{
		if (missing && executableExists)
		{
			Reset();
			return true;
		}
		if (!missing)
		{
			return now >= retryAt;
		}
		return false;
	}

	public void Failed(Exception error, double now)
	{
		missing = error is FileNotFoundException;
		failures++;
		retryAt = now + (double)((failures == 1) ? 30000 : ((failures == 2) ? 120000 : 600000));
	}

	public void Reset()
	{
		failures = 0;
		retryAt = 0.0;
		missing = false;
	}
}
