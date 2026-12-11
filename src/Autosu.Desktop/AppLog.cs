using System;
using System.IO;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;

namespace Autosu.Desktop;

internal static class AppLog
{
	private sealed record FaultToken(SessionLog Log, string Id);

	private static readonly ConditionalWeakTable<Exception, FaultToken> incidents = new ConditionalWeakTable<Exception, FaultToken>();

	public static SessionLog? Current { get; set; }

	public static void Info(string stage, string text, object? data = null)
	{
		Current?.Event("Info", stage, text, data);
	}

	public static string Fault(Exception error, string stage, object? data = null)
	{
		SessionLog current = Current;
		if (current == null)
		{
			return "not-persisted";
		}
		lock (incidents)
		{
			if (incidents.TryGetValue(error, out FaultToken value) && value.Log == current)
			{
				return value.Id;
			}
			incidents.Remove(error);
			string text = current.Fault(error, stage, data);
			incidents.Add(error, new FaultToken(current, text));
			return text;
		}
	}

	public static async Task RequireReady()
	{
		SessionLog log = Current;
		bool flag = log != null;
		if (flag)
		{
			flag = !(await log.FlushAsync()) || !log.Available;
		}
		if (flag)
		{
			throw new IOException("日志目录及备用目录均无法写入，已阻止开始新一局；诊断暂存内存，请检查磁盘权限和空间。");
		}
	}
}
